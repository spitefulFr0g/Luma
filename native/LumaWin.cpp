// Windows ABI adapters. Blood owns the application state and dispatches events.
// WebView2 and the shell live on the STA. WinHTTP uses the Windows thread pool.
#define UNICODE
#define _UNICODE
#define NOMINMAX
#include <windows.h>
#include <shellapi.h>
#include <shlobj.h>
#include <shlwapi.h>
#include <dwmapi.h>
#include <winhttp.h>
#include <gdiplus.h>
#include <wrl.h>
#include <WebView2.h>
#include <algorithm>
#include <cstdint>
#include <deque>
#include <memory>
#include <string>
#include <vector>
using namespace Microsoft::WRL;
using namespace std;
using Bytes = vector<unsigned char>;
#define API extern "C" __declspec(dllexport)
#define TEXT_ARG(x) const char* x, size_t x##Len
#define W(x) wide(x, x##Len)

namespace {
constexpr UINT trayEvent = WM_APP+1, resultEvent = WM_APP+2;
struct Event { string text; Bytes bytes; DWORD status = 0; };
struct Request { uint64_t id; wstring url; size_t limit; int timeout; };
deque<Event> events;
// Post only a wake-up signal. Window messages never carry trusted pointers.
SRWLOCK resultLock = SRWLOCK_INIT;
auto results = new deque<Event>();
Event current;
HWND window;
NOTIFYICONDATA tray{sizeof(tray)};
ULONG_PTR imaging;
UINT taskbarCreated;
ComPtr<ICoreWebView2Controller> controller;
ComPtr<ICoreWebView2> web;
bool loading = false, visible = false;
unique_ptr<Gdiplus::Bitmap> placeholder;
wstring root;
HMENU menu, subgroup;
wstring lastGroup;
vector<string> commands;
constexpr auto runKey = L"Software\\Microsoft\\Windows\\CurrentVersion\\Run";

// Emit only operation names and lengths, never wallpaper data or local paths.
void trace(const string& text) {
    if (!GetEnvironmentVariableW(L"LUMA_TRACE",nullptr,0)) return;
    auto line = text+"\r\n";
    DWORD n = 0;
    WriteFile(GetStdHandle(STD_ERROR_HANDLE),line.data(),DWORD(line.size()),&n,nullptr);
}
wstring wide(TEXT_ARG(s)) {
    int n = MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, s, int(sLen), nullptr, 0);
    wstring w(n, 0);
    if (n) MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, s, int(sLen), w.data(), n);
    return w;
}
string utf8(const wstring& s) {
    int n = WideCharToMultiByte(CP_UTF8, 0, s.data(), int(s.size()), nullptr, 0, nullptr, nullptr);
    string a(n, 0);
    if (n) WideCharToMultiByte(CP_UTF8, 0, s.data(), int(s.size()), a.data(), n, nullptr, nullptr);
    return a;
}
size_t copyOut(const string& s, char* out, size_t cap) {
    if (s.size() > cap) return 0;
    if (!s.empty()) memcpy(out, s.data(), s.size());
    return s.size();
}
wstring known(REFKNOWNFOLDERID folder) {
    PWSTR s = nullptr;
    if (FAILED(SHGetKnownFolderPath(folder, KF_FLAG_CREATE, nullptr, &s))) return {};
    wstring path(s);
    CoTaskMemFree(s);
    return path;
}
wstring startupEntry() {
    wchar_t exe[32768]{};
    GetModuleFileName(nullptr, exe, ARRAYSIZE(exe));
    return L"\"" + wstring(exe) + L"\" --tray";
}
bool startupEnabled() {
    wchar_t value[32768]{};
    DWORD n = sizeof(value);
    return RegGetValue(HKEY_CURRENT_USER,runKey,L"Luma",RRF_RT_REG_SZ,nullptr,value,&n) == ERROR_SUCCESS
        && startupEntry() == value;
}
wstring browse() {
    ComPtr<IFileOpenDialog> dialog;
    if (FAILED(CoCreateInstance(CLSID_FileOpenDialog,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&dialog)))) return {};
    dialog->SetOptions(FOS_PICKFOLDERS | FOS_FORCEFILESYSTEM | FOS_PATHMUSTEXIST);
    dialog->SetTitle(L"Choose where Luma saves wallpapers");
    ComPtr<IShellItem> item;
    PWSTR s = nullptr;
    if (FAILED(dialog->Show(window)) || FAILED(dialog->GetResult(&item)) ||
        FAILED(item->GetDisplayName(SIGDN_FILESYSPATH,&s))) return {};
    wstring result(s);
    CoTaskMemFree(s);
    return result;
}
void showError(const wchar_t* s) { trace(utf8(s)); MessageBox(window,s,L"Luma",MB_OK|MB_ICONERROR); }
void webError() {
    loading = false;
    visible = false;
    placeholder.reset();
    ShowWindow(window,SW_HIDE);
    showError(L"Could not open the preview. Install or repair Microsoft Edge WebView2 Runtime.");
}
void resize() {
    RECT r{};
    GetClientRect(window,&r);
    if (controller) controller->put_Bounds(r);
}
// Show a saved thumbnail while WebView2 starts, laid out like the page's photo.
void drawPlaceholder(const wstring& path, int w, int h) {
    using namespace Gdiplus;
    placeholder = make_unique<Bitmap>(w,h,PixelFormat32bppRGB);
    Graphics g(placeholder.get());
    g.Clear(Color(32,58,82));
    if (path.empty()) return;
    Bitmap image(path.c_str());
    if (image.GetLastStatus() != Ok || !image.GetWidth() || !image.GetHeight()) return;
    g.SetInterpolationMode(InterpolationModeHighQualityBicubic);
    g.SetPixelOffsetMode(PixelOffsetModeHalf);
    ImageAttributes edges;
    edges.SetWrapMode(WrapModeTileFlipXY);
    // Enlarging a tiny copy gives the soft backdrop behind the dock.
    Bitmap tiny(12,8,PixelFormat24bppRGB);
    { Graphics t(&tiny); t.DrawImage(&image,0,0,12,8); }
    g.DrawImage(&tiny,Rect(0,0,w,h),0,0,12,8,UnitPixel,&edges);
    int top = h*432/550;
    REAL iw = REAL(image.GetWidth()), ih = REAL(image.GetHeight());
    REAL scale = max(w/iw,top/ih), sw = w/scale, sh = top/scale;
    g.DrawImage(&image,RectF(0,0,REAL(w),REAL(top)),(iw-sw)/2,(ih-sh)/2,sw,sh,UnitPixel,&edges);
    LinearGradientBrush shade(Rect(0,h/3,w,h-h/3),Color(0,5,10,18),Color(170,5,10,18),LinearGradientModeVertical);
    g.FillRectangle(&shade,0,h/3+1,w,h-h/3-1);
}
void createWebView() {
    if (loading || web) return;
    loading = true;
    auto ready = Callback<ICoreWebView2CreateCoreWebView2ControllerCompletedHandler>(
        [](HRESULT hr, ICoreWebView2Controller* view) -> HRESULT {
            loading = false;
            // Closed while loading, so do not leave WebView2 running unseen.
            if (!visible) { if (view) view->Close(); return S_OK; }
            if (FAILED(hr) || !view) { webError(); return S_OK; }
            controller = view;
            trace("WebView controller initialized");
            if (FAILED(view->get_CoreWebView2(&web))) { webError(); return S_OK; }
            ComPtr<ICoreWebView2Settings> settings;
            web->get_Settings(&settings);
            settings->put_AreDefaultContextMenusEnabled(FALSE);
            settings->put_AreDevToolsEnabled(FALSE);
            settings->put_IsZoomControlEnabled(FALSE);
            settings->put_IsStatusBarEnabled(FALSE);
            ComPtr<ICoreWebView2Settings9> nine;
            if (SUCCEEDED(settings.As(&nine))) nine->put_IsNonClientRegionSupportEnabled(TRUE);
            EventRegistrationToken token{};
            web->add_WebMessageReceived(Callback<ICoreWebView2WebMessageReceivedEventHandler>(
                [](ICoreWebView2*, ICoreWebView2WebMessageReceivedEventArgs* args) -> HRESULT {
                    PWSTR s = nullptr;
                    if (SUCCEEDED(args->TryGetWebMessageAsString(&s))) {
                        auto text = utf8(s);
                        CoTaskMemFree(s);
                        if (text == "painted") { trace(text); placeholder.reset(); }
                        else events.push_back({text});
                    }
                    return S_OK;
                }).Get(), &token);
            web->add_DocumentTitleChanged(Callback<ICoreWebView2DocumentTitleChangedEventHandler>(
                [](ICoreWebView2* view, IUnknown*) -> HRESULT {
                    PWSTR title = nullptr;
                    if (SUCCEEDED(view->get_DocumentTitle(&title))) {
                        SetWindowText(window,title);
                        CoTaskMemFree(title);
                    }
                    return S_OK;
                }).Get(), &token);
            web->add_NewWindowRequested(Callback<ICoreWebView2NewWindowRequestedEventHandler>(
                [](ICoreWebView2*, ICoreWebView2NewWindowRequestedEventArgs* a) -> HRESULT {
                    return a->put_Handled(TRUE);
                }).Get(), &token);
            // NavigateToString is the only permitted top-level navigation. WebView2
            // may describe its initial document as a data URI or as about:blank.
            web->add_NavigationStarting(Callback<ICoreWebView2NavigationStartingEventHandler>(
                [first = true](ICoreWebView2*, ICoreWebView2NavigationStartingEventArgs* a) mutable -> HRESULT {
                    if (!first) return a->put_Cancel(TRUE);
                    first = false;
                    return S_OK;
                }).Get(), &token);
            web->add_NavigationCompleted(Callback<ICoreWebView2NavigationCompletedEventHandler>(
                [](ICoreWebView2*, ICoreWebView2NavigationCompletedEventArgs* a) -> HRESULT {
                    BOOL ok = FALSE;
                    a->get_IsSuccess(&ok);
                    trace(ok ? "Panel navigation complete" : "Panel navigation failed");
                    return S_OK;
                }).Get(), &token);
            // Let the placeholder show through until the page has a photo to draw.
            ComPtr<ICoreWebView2Controller2> two;
            if (SUCCEEDED(controller.As(&two))) two->put_DefaultBackgroundColor({0,0,0,0});
            resize();
            view->put_IsVisible(visible);
            HMODULE module = nullptr;
            GetModuleHandleEx(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS |
                GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT, reinterpret_cast<LPCWSTR>(&window), &module);
            auto resource = FindResource(module, MAKEINTRESOURCE(101), RT_RCDATA);
            auto bytes = static_cast<const char*>(LockResource(LoadResource(module,resource)));
            if (!bytes || FAILED(web->NavigateToString(wide(bytes, SizeofResource(module,resource)).c_str()))) webError();
            return S_OK;
        });
    auto env = Callback<ICoreWebView2CreateCoreWebView2EnvironmentCompletedHandler>(
        [ready](HRESULT hr, ICoreWebView2Environment* e) -> HRESULT {
            if (FAILED(hr) || !e || FAILED(e->CreateCoreWebView2Controller(window,ready.Get()))) webError();
            return S_OK;
        });
    if (FAILED(CreateCoreWebView2EnvironmentWithOptions(nullptr,(root+L"\\WebView").c_str(),nullptr,env.Get()))) webError();
}
void show(const wstring& thumbnail) {
    POINT p{};
    GetCursorPos(&p);
    MONITORINFO screen{sizeof(screen)};
    GetMonitorInfo(MonitorFromPoint(p,MONITOR_DEFAULTTONEAREST),&screen);
    auto r = screen.rcWork;
    double scale = min({GetDpiForWindow(window)/96.0,(r.right-r.left-24)/584.0,(r.bottom-r.top-24)/550.0});
    int w = int(584*scale), h = int(550*scale);
    visible = true;
    if (!web) drawPlaceholder(thumbnail,w,h);
    SetWindowPos(window,HWND_TOP,r.right-w-12,r.bottom-h-12,w,h,SWP_SHOWWINDOW);
    SetForegroundWindow(window);
    UpdateWindow(window);
    trace("Panel window drawn");
    if (controller) controller->put_IsVisible(TRUE);
    createWebView();
}
LRESULT CALLBACK handle(HWND hwnd, UINT msg, WPARAM w, LPARAM l) {
    if (taskbarCreated && msg == taskbarCreated) Shell_NotifyIcon(NIM_ADD,&tray);
    switch (msg) {
    case trayEvent:
        if (l == WM_LBUTTONUP) events.push_back({"open"});
        if (l == WM_RBUTTONUP) events.push_back({"menu"});
        return 0;
    case resultEvent: {
        AcquireSRWLockExclusive(&resultLock);
        while (!results->empty()) {
            events.push_back(std::move(results->front()));
            results->pop_front();
        }
        ReleaseSRWLockExclusive(&resultLock);
        return 0;
    }
    case WM_TIMER: events.push_back({"tick"}); return 0;
    case WM_SIZE: resize(); return 0;
    case WM_ERASEBKGND: if (placeholder) return 1; break;
    case WM_PAINT:
        if (placeholder) {
            PAINTSTRUCT ps;
            auto dc = BeginPaint(hwnd,&ps);
            Gdiplus::Graphics(dc).DrawImage(placeholder.get(),0,0,
                int(placeholder->GetWidth()),int(placeholder->GetHeight()));
            EndPaint(hwnd,&ps);
            return 0;
        }
        break;
    case WM_CLOSE: events.push_back({"close"}); return 0;
    case WM_COPYDATA: return FALSE;
    case WM_ENDSESSION: if (w) events.push_back({"quit"}); return 0;
    }
    return DefWindowProc(hwnd,msg,w,l);
}
struct Http {
    HINTERNET h;
    ~Http() { if (h) WinHttpCloseHandle(h); }
};
void download(const Request& req, Event& out) {
    URL_COMPONENTS url{sizeof(url)};
    url.dwHostNameLength = url.dwUrlPathLength = DWORD(-1);
    if (!WinHttpCrackUrl(req.url.c_str(),0,0,&url) || url.nScheme != INTERNET_SCHEME_HTTPS) return;
    wstring host(url.lpszHostName,url.dwHostNameLength), path(url.lpszUrlPath,url.dwUrlPathLength);
    Http session{WinHttpOpen(L"Luma/0.1.2",WINHTTP_ACCESS_TYPE_AUTOMATIC_PROXY,nullptr,nullptr,0)};
    if (!session.h) return;
    WinHttpSetTimeouts(session.h,req.timeout,req.timeout,req.timeout,req.timeout);
    Http connection{WinHttpConnect(session.h,host.c_str(),url.nPort,0)};
    if (!connection.h) return;
    Http request{WinHttpOpenRequest(connection.h,L"GET",path.c_str(),nullptr,nullptr,nullptr,WINHTTP_FLAG_SECURE)};
    if (!request.h || !WinHttpSendRequest(request.h,nullptr,0,nullptr,0,0,0) ||
        !WinHttpReceiveResponse(request.h,nullptr)) return;
    DWORD len = sizeof(out.status);
    WinHttpQueryHeaders(request.h,WINHTTP_QUERY_STATUS_CODE | WINHTTP_QUERY_FLAG_NUMBER,
                        nullptr,&out.status,&len,nullptr);
    if (out.status != 200) return;
    Bytes content;
    unsigned char buffer[32768];
    DWORD n;
    while (WinHttpReadData(request.h,buffer,sizeof(buffer),&n)) {
        if (!n) { out.bytes.swap(content); return; }
        if (content.size()+n > req.limit) return;
        content.insert(content.end(),buffer,buffer+n);
    }
}
DWORD WINAPI worker(void* p) {
    unique_ptr<Request> req(static_cast<Request*>(p));
    auto result = make_unique<Event>();
    result->text = "http:" + to_string(req->id);
    download(*req,*result);
    AcquireSRWLockExclusive(&resultLock);
    results->push_back(std::move(*result));
    ReleaseSRWLockExclusive(&resultLock);
    PostMessage(window,resultEvent,0,0);
    return 0;
}
} // namespace

API bool luma_start() {
    auto mutex = CreateMutex(nullptr,FALSE,L"Local\\Luma.Bing.Wallpapers");
    if (!mutex || GetLastError() == ERROR_ALREADY_EXISTS) {
        if (auto old = FindWindow(L"Luma.Tray.Window",nullptr)) PostMessage(old,trayEvent,0,WM_LBUTTONUP);
        return false;
    }
    SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    if (FAILED(CoInitializeEx(nullptr,COINIT_APARTMENTTHREADED))) return false;
    Gdiplus::GdiplusStartupInput init;
    if (Gdiplus::GdiplusStartup(&imaging,&init,nullptr) != Gdiplus::Ok) return false;
    root = known(FOLDERID_LocalAppData) + L"\\Luma";
    CreateDirectory(root.c_str(),nullptr);
    WNDCLASS cls{};
    cls.lpfnWndProc = handle;
    cls.hInstance = GetModuleHandle(nullptr);
    cls.lpszClassName = L"Luma.Tray.Window";
    cls.hIcon = LoadIcon(cls.hInstance,MAKEINTRESOURCE(1));
    cls.hCursor = LoadCursor(nullptr,IDC_ARROW);
    cls.hbrBackground = static_cast<HBRUSH>(GetStockObject(BLACK_BRUSH));
    if (!RegisterClass(&cls)) return false;
    window = CreateWindowEx(WS_EX_TOOLWINDOW,cls.lpszClassName,L"Luma",WS_POPUP,0,0,584,550,
                            nullptr,nullptr,cls.hInstance,nullptr);
    if (!window) return false;
    int round = 2;
    DwmSetWindowAttribute(window,33,&round,sizeof(round));
    tray.hWnd = window;
    tray.uID = 1;
    tray.uFlags = NIF_ICON|NIF_TIP|NIF_MESSAGE;
    tray.hIcon = static_cast<HICON>(LoadImage(cls.hInstance,MAKEINTRESOURCE(1),IMAGE_ICON,
        GetSystemMetrics(SM_CXSMICON), GetSystemMetrics(SM_CYSMICON),LR_SHARED));
    tray.uCallbackMessage = trayEvent;
    wcscpy_s(tray.szTip,L"Luma • Bing daily wallpaper");
    taskbarCreated = RegisterWindowMessage(L"TaskbarCreated");
    Shell_NotifyIcon(NIM_ADD,&tray);
    SetTimer(window,1,1000,nullptr);
    return true;
}

API size_t luma_next(char* out, size_t cap) {
    while (events.empty()) {
        MSG msg{};
        if (GetMessage(&msg,nullptr,0,0) <= 0) return copyOut("quit",out,cap);
        TranslateMessage(&msg);
        DispatchMessage(&msg);
    }
    current = std::move(events.front());
    events.pop_front();
    if (current.text != "tick")
        trace(current.text.substr(0,current.text.find(':'))+" status "+to_string(current.status)+
              " bytes "+to_string(current.bytes.size()));
    return copyOut(current.text,out,cap);
}

API void luma_fetch(uint64_t id, TEXT_ARG(url), size_t limit, uint32_t timeout) {
    auto r = new Request{id,W(url),limit,int(timeout)};
    if (!QueueUserWorkItem(worker,r,WT_EXECUTEDEFAULT)) {
        delete r;
        events.push_back({"http:"+to_string(id)});
    }
}

API size_t luma_size() { return current.bytes.size(); }
API void luma_read(unsigned char* dst,size_t n) {
    if (n && n == current.bytes.size()) memcpy(dst,current.bytes.data(),n);
    Bytes().swap(current.bytes);
}

API bool luma_image(const unsigned char* data, size_t n, uint32_t width) {
    using namespace Gdiplus;
    ComPtr<IStream> input;
    input.Attach(SHCreateMemStream(data,UINT(n)));
    trace("JPEG width request "+to_string(width));
    if (!input) return false;
    Bitmap image(input.Get(),FALSE);
    UINT w = image.GetWidth(), h = image.GetHeight();
    if (image.GetLastStatus() != Ok || w < 100 || !h || w > 8192 || h > 8192) return false;
    if (!width) return true;
    UINT height = max<UINT>(1,width*h/w);
    if (height > 8192) return false;
    Bitmap scaled(width,height,PixelFormat24bppRGB);
    {
        Graphics g(&scaled);
        g.SetInterpolationMode(InterpolationModeHighQualityBicubic);
        if (g.DrawImage(&image,0,0,int(width),int(height)) != Ok) return false;
    }
    ComPtr<IStream> output;
    if (FAILED(CreateStreamOnHGlobal(nullptr,TRUE,&output))) return false;
    const CLSID jpeg = {0x557cf401,0x1a04,0x11d3,{0x9a,0x73,0,0,0xf8,0x1e,0xf3,0x2e}};
    if (scaled.Save(output.Get(),&jpeg) != Ok) return false;
    STATSTG stat{};
    if (FAILED(output->Stat(&stat,STATFLAG_NONAME))) return false;
    current.bytes.resize(stat.cbSize.LowPart);
    ULONG got = 0;
    return SUCCEEDED(output->Seek({},STREAM_SEEK_SET,nullptr)) &&
           SUCCEEDED(output->Read(current.bytes.data(),stat.cbSize.LowPart,&got)) && got == stat.cbSize.LowPart;
}

API size_t luma_query(TEXT_ARG(key), char* out, size_t cap) {
    auto op = W(key);
    wstring value;
    if (op == L"status") value = to_wstring(current.status);
    if (op == L"pictures") value = known(FOLDERID_Pictures) + L"\\Luma";
    if (op == L"thumbnails") value = root + L"\\Thumbnails";
    if (op == L"config") value = root + L"\\settings.json";
    if (op == L"startup" && startupEnabled()) value = L"yes";
    if (op == L"browse") value = browse();
    if (op == L"current") {
        wchar_t path[32768]{};
        if (SystemParametersInfo(SPI_GETDESKWALLPAPER,ARRAYSIZE(path),path,0)) value = path;
    }
    return copyOut(utf8(value),out,cap);
}

API void luma_item(TEXT_ARG(group), TEXT_ARG(title), TEXT_ARG(cmd), bool checked, bool enabled) {
    if (!menu) menu = CreatePopupMenu();
    auto name = W(group);
    if (name != lastGroup && !name.empty()) {
        subgroup = CreatePopupMenu();
        AppendMenu(menu,MF_POPUP,reinterpret_cast<UINT_PTR>(subgroup),name.c_str());
    }
    lastGroup = name;
    HMENU target = name.empty() ? menu : subgroup;
    if (!titleLen) { AppendMenu(target,MF_SEPARATOR,0,nullptr); return; }
    commands.emplace_back(cmd,cmdLen);
    UINT flags = MF_STRING | (checked ? MF_CHECKED : 0) | (enabled ? 0 : MF_GRAYED);
    AppendMenu(target,flags,commands.size(),W(title).c_str());
}

API bool luma_action(TEXT_ARG(key), TEXT_ARG(value)) {
    auto op = W(key), v = W(value);
    trace(utf8(op)+" bytes "+to_string(valueLen));
    if (op == L"menu") {
        POINT pt{};
        GetCursorPos(&pt);
        SetForegroundWindow(window);
        UINT id = TrackPopupMenu(menu,TPM_RETURNCMD|TPM_RIGHTBUTTON,pt.x,pt.y,0,window,nullptr);
        PostMessage(window,WM_NULL,0,0);
        if (id && id <= commands.size()) events.push_back({commands[id-1]});
        DestroyMenu(menu);
        commands.clear();
        lastGroup.clear();
        menu = subgroup = nullptr;
    } else if (op == L"show") show(v);
    else if (op == L"send" && web) return SUCCEEDED(web->PostWebMessageAsJson(v.c_str()));
    else if (op == L"hide") {
        visible = false;
        ShowWindow(window,SW_HIDE);
        placeholder.reset();
        if (controller) controller->Close();
        web.Reset();
        controller.Reset();
    } else if (op == L"exit") {
        Shell_NotifyIcon(NIM_DELETE,&tray);
        if (controller) controller->Close();
        web.Reset();
        controller.Reset();
        DestroyWindow(window);
        placeholder.reset();
        Gdiplus::GdiplusShutdown(imaging);
        CoUninitialize();
    } else if (op == L"apply") {
        return SystemParametersInfo(SPI_SETDESKWALLPAPER,0,v.data(),SPIF_UPDATEINIFILE|SPIF_SENDCHANGE);
    } else if (op == L"startup") {
        if (startupEnabled()) return RegDeleteKeyValue(HKEY_CURRENT_USER,runKey,L"Luma") == ERROR_SUCCESS;
        auto command = startupEntry();
        return RegSetKeyValue(HKEY_CURRENT_USER,runKey,L"Luma",REG_SZ,command.c_str(),
                              DWORD((command.size()+1)*sizeof(wchar_t))) == ERROR_SUCCESS;
    } else if (op == L"folder" && PathIsDirectory(v.c_str())) {
        ShellExecute(window,L"open",v.c_str(),nullptr,nullptr,SW_SHOWNORMAL);
    } else if (op == L"fatal") showError(v.c_str());
    else if (op == L"notify") {
        auto note = tray;
        note.uFlags = NIF_INFO;
        note.dwInfoFlags = NIIF_WARNING;
        wcscpy_s(note.szInfoTitle,L"Luma");
        wcsncpy_s(note.szInfo,v.c_str(),_TRUNCATE);
        Shell_NotifyIcon(NIM_MODIFY,&note);
    }
    return true;
}
