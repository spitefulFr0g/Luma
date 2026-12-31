<p align="center"><img src="artwork/luma.png" width="98" alt="Luma's smiling crescent moon and gold star"></p>
<h1 align="center">Luma</h1>
<p align="center">A Windows tray app that sets Bing’s daily photo as your wallpaper.</p>
<p align="center"><a href="https://github.com/spitefulFr0g/Luma/releases/download/v0.1.0/Luma-v0.1.0-win-x64.zip"><strong>Download for Windows x64</strong></a> · <a href="https://github.com/spitefulFr0g/Luma/releases/tag/v0.1.0">Release notes and checksum</a></p>

**Luma changes your desktop on first launch.** With automatic updates enabled, it checks the US edition of Bing at launch, on each local date change and on your chosen schedule (hourly by default). When a new daily image appears, Luma downloads and applies it automatically. Pick an older photo and it stays until the next daily image arrives.

<p align="center"><img src="docs/today.png" alt="Luma showing the current wallpaper, a row of eight previews and the daily wallpaper toggle" width="584"></p>

## Install on Windows

1. Download [Luma-v0.1.0-win-x64.zip](https://github.com/spitefulFr0g/Luma/releases/download/v0.1.0/Luma-v0.1.0-win-x64.zip) from the release. The GitHub source archives contain the development project.
2. Right-click the ZIP and select **Extract All**. Choose a permanent location in your user folder. Keep the extracted files together.
3. Open the extracted **Luma** folder and run **Luma.exe**. The included .NET runtime works on 64-bit Intel and AMD Windows PCs. The preview needs [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/#download), normally included with Windows 11.
4. Look for the gold moon in the notification area. If it’s hidden, open the **^** menu beside the clock. Left-click for the preview or right-click for quick actions.
5. For automatic updates after restarting, turn on **Settings → Start with Windows**. This optional setting starts Luma in the tray at sign-in.

The executable is unsigned. Windows SmartScreen may show an unknown publisher warning. To check the download, run the following in PowerShell from the download folder and compare the result with the release’s **SHA256SUMS.txt**.

```powershell
Get-FileHash .\Luma-v0.1.0-win-x64.zip -Algorithm SHA256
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

## Update or remove

Quit Luma before replacing its application folder. To uninstall, turn off **Start with Windows**, quit from the tray and delete the extracted folder. Settings and local WebView data live in `%LOCALAPPDATA%\Luma`. Remove that directory separately to reset them. Saved photos remain in your chosen folder. Choose another Windows background before deleting the active photo.

## Build and test

The Windows application uses C#, .NET 10, Windows Forms, WebView2 and the Windows wallpaper API. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and run these commands in the repository root.

```sh
dotnet build Luma.slnx -c Release
dotnet run --project Tests -c Release
dotnet run --project Tests -c Release -- --live
dotnet publish Desktop/Luma.csproj -c Release -r win-x64 --self-contained true -o publish
```

The optional live tests contact Bing and the archive, including a run with Bing deliberately blocked. Core tests and cross-compilation work on Linux. The tray app requires Windows. The release was [built on Windows](https://github.com/spitefulFr0g/Luma/actions/runs/53004520330). A [Windows smoke test](https://github.com/spitefulFr0g/Luma/actions/runs/53004720341) checks startup, the downloaded file and the active wallpaper path recorded by Windows. The native tray menu and sign-in experience still need hands-on testing.

The icon is a still render of the [Three.js scene](artwork/index.html). Run `npm ci` in `artwork`, serve that directory with a static HTTP server and capture its transparent canvas. Append `?tray` to render the simplified face for small icon sizes. Three.js is only used to produce the artwork.
