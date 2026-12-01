; Installer for Rolcsy's Tavern (Inno Setup 6). GitHub Actions builds it on every release:
;   ISCC.exe /DMyAppVersion=2.0.1 installer\RolcsysTavern.iss
; It installs for the current user only (no admin prompt), into a folder the app can update itself in.

#define MyAppName "Rolcsy's Tavern"
#define MyAppExe "RolcsysTavern.exe"
#ifndef MyAppVersion
  #define MyAppVersion "0.0.0"
#endif

[Setup]
AppId={{8F4C2A61-5B7E-4C1D-9E3A-2B6D7F0A1C55}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher=Rolcsy
AppPublisherURL=https://github.com/rolcsyvagyok/RolcsysTavern
AppSupportURL=https://github.com/rolcsyvagyok/RolcsysTavern/issues
AppUpdatesURL=https://github.com/rolcsyvagyok/RolcsysTavern/releases
DefaultDirName={localappdata}\RolcsysTavern
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
OutputDir=..\dist
OutputBaseFilename=RolcsysTavernSetup
SetupIconFile=..\src\Resources\app.ico
UninstallDisplayIcon={app}\{#MyAppExe}
UninstallDisplayName={#MyAppName}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
Name: "autostart"; Description: "Start with Windows"

[Files]
Source: "..\out\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"
Name: "{userdesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "RolcsysTavern"; ValueData: """{app}\{#MyAppExe}"""; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "{app}\{#MyAppExe}"; Description: "Start {#MyAppName}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/im {#MyAppExe} /f"; Flags: runhidden; RunOnceId: "StopApp"

[UninstallDelete]
Type: files; Name: "{app}\*.old"
