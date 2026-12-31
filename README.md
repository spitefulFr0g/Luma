<p align="center"><img src="artwork/luma.png" width="98" alt="Luma's smiling crescent moon and gold star"></p>
<h1 align="center">Luma</h1>
<p align="center">A Windows tray app that sets Bing’s daily photo as your wallpaper.</p>
<p align="center"><a href="https://github.com/spitefulFr0g/Luma/releases/download/v0.1.2/Luma-v0.1.2-Setup-x64.exe"><strong>Install Luma v0.1.2 for Windows x64</strong></a> · <a href="https://github.com/spitefulFr0g/Luma/releases/tag/v0.1.2">Release notes and checksums</a></p>

## Luma v0.1.2

Luma now runs on [Blood 0.0.28](https://github.com/anomalyco/blood/releases/tag/v0.0.28). Blood owns the event loop, feed selection, settings, scheduling, retention, tray commands and preview requests. A C++ library provides Windows interfaces for WebView2, tray menus, WinHTTP, JPEG processing, the registry and wallpaper changes. The glass panel uses the existing HTML, CSS and JavaScript. The app no longer needs .NET.

Blood’s Windows target is experimental. This release shares the Windows app registration, settings and photo library with v0.1.1. Quit the old copy first. Back up `%LOCALAPPDATA%\Luma\settings.json` before upgrading if you plan to switch back.

**Luma changes your desktop on first launch.** With automatic updates enabled, it checks the US edition of Bing at launch, on each local date change and on your chosen schedule (hourly by default). When a new daily image appears, Luma downloads and applies it automatically. Pick an older photo and it stays until the next daily image arrives.

<p align="center"><img src="docs/today.png" alt="Luma showing the current wallpaper, a row of eight previews and the daily wallpaper toggle" width="584"></p>

## Install on Windows

### Recommended installer

1. Download [Luma-v0.1.2-Setup-x64.exe](https://github.com/spitefulFr0g/Luma/releases/download/v0.1.2/Luma-v0.1.2-Setup-x64.exe). If Luma is running, right-click the moon in the tray and choose **Quit Luma**.
2. Run Setup. It installs for your Windows account without administrator access. The default folder is `%LOCALAPPDATA%\Programs\Luma`. Setup adds a Start menu shortcut and offers an optional desktop shortcut.
3. Choose **Open Luma and apply the daily wallpaper** on the last page or open **Luma** from Start later.
4. Look for the gold moon in the notification area. If it’s hidden, open the **^** menu beside the clock. Left-click for the preview or right-click for quick actions.
5. To start Luma in the tray at sign-in, turn on **Settings → Start with Windows**.

**Moving from the v0.1.0 ZIP?** Turn off **Start with Windows** in the old copy, quit it, then run Setup. The installed app uses your existing settings and wallpapers. You can remove the old extracted program files once the installed copy works. Keep any photos you saved in the old folder.

### Portable ZIP

Download [Luma-v0.1.2-win-x64.zip](https://github.com/spitefulFr0g/Luma/releases/download/v0.1.2/Luma-v0.1.2-win-x64.zip), select **Extract All** and run **Luma.exe**. Keep **LumaWin.dll** next to the executable. This option skips installation and Windows app registration.

### Requirements and verification

Use 64-bit Windows 10 version 2004 or later, including Windows 11. If Windows reports a missing `VCRUNTIME140.dll`, install the [Microsoft Visual C++ x64 Redistributable](https://aka.ms/vs/17/release/vc_redist.x64.exe). The wallpaper preview uses [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/#download), normally included with Windows 11.

These builds are unsigned, so SmartScreen may show an unknown publisher warning. Run the command for your download and compare the hash with [SHA256SUMS.txt](https://github.com/spitefulFr0g/Luma/releases/download/v0.1.2/SHA256SUMS.txt).

```powershell
Get-FileHash .\Luma-v0.1.2-Setup-x64.exe -Algorithm SHA256
Get-FileHash .\Luma-v0.1.2-win-x64.zip -Algorithm SHA256
```

## Browse and switch

| Preview a recent day | Choose a schedule and folder |
| --- | --- |
| ![An older wallpaper selected in the switcher](docs/switcher.png) | ![Settings with an 8 AM local check, folder picker and 30-day retention](docs/settings.png) |

Screenshots show the embedded panel rendered in Chromium with real Bing images and example settings. The Windows tray and native folder dialog are outside these captures.

- Use the arrows, thumbnails or keyboard left and right keys to preview up to eight days. Choose **Set wallpaper** to apply the selection. The expand icon shows the whole photo without cropping.
- **Refresh** reloads the gallery. Right-click the tray icon and choose **Set latest wallpaper** to fetch and apply the latest image immediately. **Previous wallpaper** and **Next wallpaper** apply their selections directly.
- **Esc** or **×** closes the current view. Closing the panel leaves Luma running. Use **Quit Luma** in the tray to stop it.

## Schedule and storage

Right-click the tray icon and open **Schedule**. Choose **Every hour**, **Every 6 hours**, **Daily at…** with a local time, or **Manual only**. The **Daily wallpaper** switch pauses and resumes automatic checks. Luma notices a new day at midnight or when it resumes from sleep. If you choose 8 AM, an earlier launch or midnight check still leaves the 8 AM check in place. If you wake up your PC at 9 AM instead, Luma checks immediately and counts it as the missed 8 AM run. If two checks are due together, Luma makes one request. Manual mode skips launch, date and scheduled updates. If an automatic request fails, Luma retries after 15 minutes.

**Choose download folder…** changes where future wallpapers are saved. The default is **Pictures → Luma**. Existing downloads stay in the previous folder. **Keep wallpapers** offers 1, 7, 14, 30 or 90 days, or forever. The default is 30 days from download. Shortening retention can immediately remove expired downloads. Cleanup runs only in the selected folder and skips the current wallpaper, changed files and files outside Luma’s download records.

## Sources and connection issues

Luma asks Bing for the US daily archive and requests UHD images. If Bing’s feed is blocked, it reads the [Bing Wallpaper Archive](https://github.com/npanuhin/Bing-Wallpaper-Archive) US index on GitHub. If Bing blocks an image, Luma can retrieve the dated JPEG from the archive’s storage at `bing.npanuhin.me`. The **Archive** label marks fallback photos. The archive can lag Bing. Luma keeps the last successful desktop when both sources fail.

Images belong to their respective rights holders. Credits appear in the preview. Luma is independent of Microsoft and the archive maintainers.

## Update or uninstall

**Update an installed copy.** Right-click the moon and choose **Quit Luma**, then run the newer installer in the same folder.

**Uninstall an installed copy.**

1. Right-click the moon in the tray and choose **Quit Luma**. Closing the preview alone leaves the app running.
2. Open **Settings → Apps → Installed apps** on Windows 11 or **Settings → Apps → Apps & features** on Windows 10.
3. Find **Luma**, choose **Uninstall** and confirm. You can also run `unins000.exe` in Luma’s installation folder.

The uninstaller removes Luma’s program files, shortcuts and the sign-in entry for this installation. It preserves your current wallpaper, downloaded photos, settings and WebView data.

**Remove a portable copy.** Turn off **Start with Windows**, quit Luma and remove its extracted program files. Keep any downloads you saved there.

**Optional reset.** Settings, reduced copies of the listed photos and WebView data are stored separately in `%LOCALAPPDATA%\Luma`. Back up any files you want to keep before removing that directory. Wallpapers normally live in **Pictures → Luma** or the download folder you selected.

## Build and test

Install Blood 0.0.28 and Clang 16 or later to check and test the portable logic on Linux. Run these commands from the repository root.

```sh
blood check
blood test
```

For the Windows application, use an x64 Visual Studio developer shell with the Desktop development with C++ workload, a Windows SDK, LLVM with Clang and lld-link, PowerShell 7 and [Inno Setup 6.3+](https://jrsoftware.org/isdl.php). Start with a clean `publish/Luma` output directory.

```powershell
./Installer/Build.ps1
```

The script verifies pinned downloads of the Blood compiler and Microsoft WebView2 SDK, compiles the Windows bindings, tests and builds Blood, then creates Setup, the portable ZIP and checksums in `dist`. The WebView2 Runtime is separate from the SDK.

The [Windows workflow](.github/workflows/release.yml) uses a clean runner to test the installed executable, live wallpaper application, WebView preview, restart and uninstallation. These tests change the desktop and registry and require a disposable account with internet access.

The icon is a still render of the [Three.js scene](artwork/index.html). Run `npm ci` in `artwork`, serve that directory with a static HTTP server and capture its transparent canvas. Append `?tray` to render the simplified face for small icon sizes. Three.js is only used to produce the artwork.
