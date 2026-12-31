<p align="center"><img src="artwork/luma.png" width="98" alt="Luma's smiling crescent moon and gold star"></p>
<h1 align="center">Luma</h1>
<p align="center">A Windows tray app that sets Bing’s daily photo as your wallpaper.</p>
<p align="center"><a href="https://github.com/spitefulFr0g/Luma/releases/download/v0.2.2/Luma-v0.2.2-Setup-x64.exe"><strong>Install Luma v0.2.2 for Windows x64</strong></a> · <a href="https://github.com/spitefulFr0g/Luma/releases/tag/v0.2.2">Release notes and checksums</a></p>

## Luma v0.2.2

- **Clear up storage.** Settings shows how much space your downloads take and lets you choose which to remove, or select them all.
- **Every wallpaper since 2010.** The calendar button opens the whole US archive, more than 6,000 photos, one month at a time.
- **Updates from inside Luma.** A button appears when a new version is out and goes away once it is installed.

Luma is written entirely in [Blood 0.0.28](https://github.com/anomalyco/blood/releases/tag/v0.0.28), including the panel. It no longer uses C++, HTML or Microsoft Edge WebView2, and installs as one program file. Blood calls Windows directly for the tray icon, menu, downloads, registry and wallpaper changes, and draws the panel with its own UI package.

The panel runs as a second, short-lived Luma process. Closing it ends that process, so only the small tray process stays in memory.

Blood’s Windows target is experimental. This release shares the Windows app registration, settings and photo library with earlier versions. Quit the old copy first. Back up `%LOCALAPPDATA%\Luma\settings.json` before upgrading if you plan to switch back.

**Luma changes your desktop on first launch.** With automatic updates enabled, it checks the US edition of Bing at launch, on each local date change and on your chosen schedule (hourly by default). When a new daily image appears, Luma downloads and applies it automatically. Pick an older photo and it stays until the next daily image arrives.

<p align="center"><img src="docs/today.png" alt="Luma showing the current wallpaper, a row of eight previews and the daily wallpaper toggle" width="584"></p>

## Install on Windows

### Recommended installer

1. Download [Luma-v0.2.2-Setup-x64.exe](https://github.com/spitefulFr0g/Luma/releases/download/v0.2.2/Luma-v0.2.2-Setup-x64.exe). If Luma is running, right-click the moon in the tray and choose **Quit Luma**.
2. Run Setup. It installs for your Windows account without administrator access. The default folder is `%LOCALAPPDATA%\Programs\Luma`. Setup adds a Start menu shortcut and offers an optional desktop shortcut.
3. Choose **Open Luma and apply the daily wallpaper** on the last page or open **Luma** from Start later.
4. Look for the gold moon in the notification area. If it’s hidden, open the **^** menu beside the clock. Left-click for the preview or right-click for quick actions.
5. To start Luma in the tray at sign-in, turn on **Settings → Start with Windows**.

**Moving from the v0.1.0 ZIP?** Turn off **Start with Windows** in the old copy, quit it, then run Setup. The installed app uses your existing settings and wallpapers. You can remove the old extracted program files once the installed copy works. Keep any photos you saved in the old folder.

### Portable ZIP

Download [Luma-v0.2.2-win-x64.zip](https://github.com/spitefulFr0g/Luma/releases/download/v0.2.2/Luma-v0.2.2-win-x64.zip), select **Extract All** and run **Luma.exe**. This option skips installation and Windows app registration.

### Requirements and verification

Use 64-bit Windows 10 version 2004 or later, including Windows 11. If Windows reports a missing `VCRUNTIME140.dll`, install the [Microsoft Visual C++ x64 Redistributable](https://aka.ms/vs/17/release/vc_redist.x64.exe).

These builds are unsigned, so SmartScreen may show an unknown publisher warning. Run the command for your download and compare the hash with [SHA256SUMS.txt](https://github.com/spitefulFr0g/Luma/releases/download/v0.2.2/SHA256SUMS.txt).

```powershell
Get-FileHash .\Luma-v0.2.2-Setup-x64.exe -Algorithm SHA256
Get-FileHash .\Luma-v0.2.2-win-x64.zip -Algorithm SHA256
```

## Browse and switch

| Preview a recent day | Choose a schedule and folder |
| --- | --- |
| ![An older wallpaper selected in the switcher](docs/switcher.png) | ![Settings with an 8 AM daily check, the download folder and 30-day retention](docs/settings.png) |

<p align="center"><img src="docs/backlog.png" alt="All wallpapers, showing the photos of July 2024 with downloaded ones marked" width="584"></p>

Screenshots show the Windows app with real Bing images and example settings.

- Use the arrows, thumbnails or keyboard left and right keys to preview up to eight days. Choose **Set wallpaper** to apply the selection. The expand icon shows the whole photo without cropping.
- The calendar button opens **All wallpapers**. Pick a year and a month, then a photo to preview and set. An arrow marks photos already in your download folder and a tick marks the one on your desktop.
- **Refresh** reloads the gallery. Right-click the tray icon and choose **Set latest wallpaper** to fetch and apply the latest image immediately. **Previous wallpaper** and **Next wallpaper** apply their selections directly.
- **Esc** or **×** closes the current view. Closing the panel leaves Luma running. Use **Quit Luma** in the tray to stop it.

## Schedule and storage

Right-click the tray icon and open **Schedule**. Choose **Every hour**, **Every 6 hours**, **Daily at…** with a local time, or **Manual only**. The **Daily wallpaper** switch pauses and resumes automatic checks. Luma notices a new day at midnight or when it resumes from sleep. If you choose 8 AM, an earlier launch or midnight check still leaves the 8 AM check in place. If you wake up your PC at 9 AM instead, Luma checks immediately and counts it as the missed 8 AM run. If two checks are due together, Luma makes one request. Manual mode skips launch, date and scheduled updates. If an automatic request fails, Luma retries after 15 minutes.

**Choose download folder…** changes where future wallpapers are saved. The default is **Pictures → Luma**. Existing downloads stay in the previous folder. **Keep wallpapers** offers 1, 7, 14, 30 or 90 days, or forever. The default is 30 days from download. Shortening retention can immediately remove expired downloads. Cleanup runs only in the selected folder and skips the current wallpaper, changed files and files outside Luma’s download records.

**Settings → Storage** shows how many wallpapers are in the download folder and their total size. Choose **Free up space…** to select photos one by one or with **Select all**, then remove them. This deletes the files permanently, but keeps the wallpaper in use and any file that was changed outside Luma. Removed photos can be downloaded again from **All wallpapers**.

<p align="center"><img src="docs/storage.png" alt="Storage, with three of the downloaded photos selected for removal" width="584"></p>

## Sources and connection issues

Luma asks Bing for the US daily archive and requests UHD images. If Bing’s feed is blocked, it reads the [Bing Wallpaper Archive](https://github.com/npanuhin/Bing-Wallpaper-Archive) US index on GitHub. If Bing blocks an image, Luma can retrieve the dated JPEG from the archive’s storage at `bing.npanuhin.me`. The **Archive** label marks fallback photos. The archive can lag Bing. Luma keeps the last successful desktop when both sources fail.

**All wallpapers** reads the same archive. Luma requests a month’s list and small previews only when you open that month, and keeps them in `%LOCALAPPDATA%\Luma\Thumbnails`, so opening a finished month again needs no downloads. Some months in 2022 and 2023 exist only as large files and take longer the first time.

Images belong to their respective rights holders. Credits appear in the preview. Luma is independent of Microsoft and the archive maintainers.

## Update or uninstall

**Update from Luma.** Luma checks GitHub for a new release when it starts and every 12 hours, including in manual mode. When there is one, **Update to …** appears in the panel and the tray menu. Choose it and Luma downloads the installer, compares it with the release’s published hash, installs it and opens again. For a portable copy the button opens the download page instead.

**Update by hand.** Right-click the moon and choose **Quit Luma**, then run the newer installer in the same folder.

**Uninstall an installed copy.**

1. Right-click the moon in the tray and choose **Quit Luma**. Closing the preview alone leaves the app running.
2. Open **Settings → Apps → Installed apps** on Windows 11 or **Settings → Apps → Apps & features** on Windows 10.
3. Find **Luma**, choose **Uninstall** and confirm. You can also run `unins000.exe` in Luma’s installation folder.

The uninstaller removes Luma’s program files, shortcuts and the sign-in entry for this installation. It preserves your current wallpaper, downloaded photos and settings.

**Remove a portable copy.** Turn off **Start with Windows**, quit Luma and remove its extracted program files. Keep any downloads you saved there.

**Optional reset.** Settings and reduced copies of the listed photos are stored separately in `%LOCALAPPDATA%\Luma`. Back up any files you want to keep before removing that directory. Wallpapers normally live in **Pictures → Luma** or the download folder you selected.

## Build and test

Install Blood 0.0.28 and Clang 16 or later. Run these commands from the repository root.

```sh
blood check
blood test
```

For the Windows application, use an x64 Visual Studio developer shell with the Desktop development with C++ workload, a Windows SDK, LLVM with Clang and lld-link, PowerShell 7 and [Inno Setup 6.3+](https://jrsoftware.org/isdl.php). Start with a clean `publish/Luma` output directory.

```powershell
./Installer/Build.ps1
```

The script verifies a pinned download of the Blood compiler, tests and builds Luma, then creates Setup, the portable ZIP and checksums in `dist`. Clang compiles the C code inside Blood’s UI package.

The [Windows workflow](.github/workflows/release.yml) uses a clean runner to test the installed executable, live wallpaper changes, the panel, the archive, updating from an older copy, restart and uninstallation. These tests change the desktop and registry and require a disposable account with internet access.

The icon is a still render of the [Three.js scene](artwork/index.html). Run `npm ci` in `artwork`, serve that directory with a static HTTP server and capture its transparent canvas. Append `?tray` to render the simplified face for small icon sizes. Three.js is only used to produce the artwork.
