; Compile after publishing the Windows application to publish\Luma.
#ifndef DisplayVersion
#error Use Installer/Build.ps1 to supply DisplayVersion
#endif
#define ProjectUrl "https://github.com/spitefulFr0g/Luma"

[Setup]
AppId={{8B28A128-37C3-486E-A21B-D1BEED68F3AD}
AppName=Luma
AppVersion={#DisplayVersion}
AppPublisher=spitefulFr0g
AppPublisherURL={#ProjectUrl}
AppSupportURL={#ProjectUrl}/issues
AppUpdatesURL={#ProjectUrl}/releases
VersionInfoVersion={#DisplayVersion}.0
VersionInfoDescription=Luma Setup
DefaultDirName={localappdata}\Programs\Luma
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
WizardStyle=modern
SetupIconFile=..\Desktop\luma.ico
UninstallDisplayIcon={app}\Luma.exe
UninstallDisplayName=Luma
AppMutex=Local\Luma.Bing.Wallpapers
OutputDir=..\dist
OutputBaseFilename=Luma-v{#DisplayVersion}-Setup-x64
Compression=lzma2/fast
SolidCompression=yes

[Messages]
SetupAppRunningError=Luma is running. Right-click the moon in the notification area and select Quit Luma, then click OK to continue setup.
UninstallAppRunningError=Luma is running. Right-click the moon in the notification area and select Quit Luma, then click OK to uninstall.

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked

[Files]
Source: "..\publish\Luma\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[InstallDelete]
; Versions before 0.2.0 kept their Windows bindings in a separate library.
Type: files; Name: "{app}\LumaWin.dll"

[Icons]
Name: "{userprograms}\Luma"; Filename: "{app}\Luma.exe"
Name: "{userdesktop}\Luma"; Filename: "{app}\Luma.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\Luma.exe"; Description: "Open Luma and apply the daily wallpaper"; Flags: postinstall nowait skipifsilent

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Command: String;
  RunKey: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    // A portable copy can own this value. Only remove this installation's command.
    RunKey := 'Software\Microsoft\Windows\CurrentVersion\Run';
    if RegQueryStringValue(HKCU, RunKey, 'Luma', Command) then
      if CompareText(Command, ExpandConstant('"{app}\Luma.exe" --tray')) = 0 then
        RegDeleteValue(HKCU, RunKey, 'Luma');
  end;
end;
