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
Name: "dancefix"; Description: "Fix minion dancing (Nomi's Kitchen mod). Installs BepInEx into Hearthstone's folder. This changes the game client, which Blizzard's terms do not allow: use at your own risk."; GroupDescription: "Optional Hearthstone mod:"; Flags: unchecked

[Files]
Source: "..\out\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\licenses\*"; DestDir: "{app}\licenses"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}\licenses"; Flags: ignoreversion
; BepInEx (only when it is not in Hearthstone's folder yet; never removed, other mods may use it)
Source: "bepinex\*"; DestDir: "{code:HsDir}"; Excludes: "doorstop_config.ini"; Tasks: dancefix; Check: BepInExMissing; Flags: ignoreversion recursesubdirs createallsubdirs uninsneveruninstall
Source: "bepinex\doorstop_config.ini"; DestDir: "{code:HsDir}"; Tasks: dancefix; Check: BepInExMissing; Flags: onlyifdoesntexist uninsneveruninstall
; Nomi Can't Dance by RainWritesCode (MIT NON-AI License, see licenses\NomisKitchen-LICENSE.txt)
Source: "nomi\com.community.hs.NomiCantDance.dll"; DestDir: "{code:HsDir}\BepInEx\plugins"; Tasks: dancefix; Check: NoKitchen; Flags: ignoreversion

[Dirs]
Name: "{code:HsDir}\BepInEx\plugins"; Tasks: dancefix; Flags: uninsneveruninstall

[Icons]
Name: "{userprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"
Name: "{userdesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "RolcsysTavern"; ValueData: """{app}\{#MyAppExe}"" --tray"; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "{app}\{#MyAppExe}"; Description: "Start {#MyAppName}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/im {#MyAppExe} /f"; Flags: runhidden; RunOnceId: "StopApp"

[UninstallDelete]
Type: files; Name: "{app}\*.old"

[Code]
var
  HsPage: TInputDirWizardPage;
  BepInExWasMissing: Boolean;

function HsFromRegistry(): String;
var
  v: String;
begin
  Result := '';
  if RegQueryStringValue(HKLM32, 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Hearthstone', 'InstallLocation', v) and FileExists(AddBackslash(v) + 'Hearthstone.exe') then
    Result := RemoveBackslash(v)
  else if RegQueryStringValue(HKLM32, 'SOFTWARE\Blizzard Entertainment\Hearthstone', 'InstallLocation', v) and FileExists(AddBackslash(v) + 'Hearthstone.exe') then
    Result := RemoveBackslash(v);
end;

function GuessHsDir(): String;
begin
  Result := HsFromRegistry();
  if Result <> '' then exit;
  if FileExists(ExpandConstant('{commonpf32}\Hearthstone\Hearthstone.exe')) then
    Result := ExpandConstant('{commonpf32}\Hearthstone')
  else if FileExists(ExpandConstant('{commonpf64}\Hearthstone\Hearthstone.exe')) then
    Result := ExpandConstant('{commonpf64}\Hearthstone')
  else
    Result := ExpandConstant('{commonpf32}\Hearthstone');
end;

function HsDir(Param: String): String;
begin
  Result := RemoveBackslash(HsPage.Values[0]);
end;

// Nomi's Kitchen (the newer all-in-one plugin) already has the fix: adding the old one too would run it twice.
function NoKitchen(): Boolean;
begin
  Result := not FileExists(AddBackslash(HsPage.Values[0]) + 'BepInEx\plugins\com.community.hs.NomisKitchen.dll');
end;

function BepInExMissing(): Boolean;
begin
  Result := BepInExWasMissing;
end;

procedure InitializeWizard();
begin
  HsPage := CreateInputDirPage(wpSelectTasks, 'Hearthstone folder', 'Where is Hearthstone installed?',
    'The minion dancing fix goes into the folder that contains Hearthstone.exe.', False, '');
  HsPage.Add('');
  HsPage.Values[0] := GuessHsDir();
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = HsPage.ID) and not WizardIsTaskSelected('dancefix');
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = HsPage.ID) and not FileExists(AddBackslash(HsPage.Values[0]) + 'Hearthstone.exe') then
  begin
    MsgBox('There is no Hearthstone.exe in that folder. Pick the folder that contains Hearthstone.exe.', mbError, MB_OK);
    Result := False;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  d: String;
begin
  Result := '';
  if WizardIsTaskSelected('dancefix') then
  begin
    if FindWindowByClassName('UnityWndClass') <> 0 then
    begin
      Result := 'Close Hearthstone first: it keeps its files open while it runs. Then click Back and Next to try again.';
      exit;
    end;
    d := AddBackslash(HsPage.Values[0]);
    BepInExWasMissing := not (FileExists(d + 'BepInEx\core\BepInEx.dll') and FileExists(d + 'BepInEx\unstripped_corlib\mscorlib.dll') and FileExists(d + 'winhttp.dll'));
    // A fix the user turned off in the app is renamed to .disabled: installing it again turns it back on.
    DeleteFile(d + 'BepInEx\plugins\com.community.hs.NomiCantDance.dll.disabled');
  end;
end;
