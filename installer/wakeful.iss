; Inno Setup 6 script for the Wakeful installer.
;
; Build the standalone exe first, then this script:
;   dotnet publish src/Wakeful -p:PublishProfile=self-contained
;   ISCC.exe installer/wakeful.iss
;
; Everything installs for the current user only, so it never asks for admin rights.

#define AppExe "Wakeful.exe"
; Same name as InstanceName in src/Wakeful/Program.cs.
#define InstanceName "Wakeful.SingleInstance"
; Same name as ValueName in src/Wakeful/Platform/StartupRegistry.cs.
#define StartupValue "Wakeful"
#define SourceExe "..\artifacts\self-contained\" + AppExe
; Read the version from the exe, so it is only ever set in Directory.Build.props.
#define AppVersion GetStringFileInfo(SourceExe, "ProductVersion")

[Setup]
; Identifies Wakeful to Windows across versions. Never change it.
AppId={{6F0B7C52-3D0E-4B7B-9C39-5E1B5C1A7D84}
AppName=Wakeful
AppVersion={#AppVersion}
AppVerName=Wakeful {#AppVersion}
AppPublisher=Joe Brandibas
VersionInfoVersion={#AppVersion}

PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\Wakeful
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

; The code below offers to close a running copy. If that fails, this makes Setup show its own
; "please close it" message instead of replacing files that are in use.
AppMutex={#InstanceName}

; Don't repeat the choices made in the last setup. The user may have changed "Start with Windows"
; in the app since then, so the code below ticks the box from the current setting instead.
UsePreviousTasks=no

OutputDir=..\artifacts\installer
OutputBaseFilename=Wakeful-Setup-{#AppVersion}
SetupIconFile=..\assets\active.ico
UninstallDisplayIcon={app}\{#AppExe}
WizardStyle=modern
Compression=lzma2
SolidCompression=yes

[Tasks]
Name: "startup"; Description: "Start Wakeful when I sign in to Windows"; Flags: unchecked

[Files]
Source: "{#SourceExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Wakeful"; Filename: "{app}\{#AppExe}"

[Registry]
; The same value that the "Start with Windows" setting in the app writes.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#StartupValue}"; ValueData: """{app}\{#AppExe}"""; Tasks: startup

[Run]
Filename: "{app}\{#AppExe}"; Description: "Start Wakeful now"; Flags: nowait postinstall skipifsilent

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  EVENT_MODIFY_STATE = 2;      { Permission to signal an event. }
  CloseTimeoutSeconds = 10;

var
  StartupBoxIsSet: Boolean;

{ Opens an event that another program created. Returns 0 if it doesn't exist. }
function OpenEvent(Access: LongWord; Inherit: BOOL; Name: String): THandle;
  external 'OpenEventW@kernel32.dll stdcall';

{ Signals the event, which Wakeful is waiting for. }
function SetEvent(Event: THandle): BOOL;
  external 'SetEvent@kernel32.dll stdcall';

function CloseHandle(Handle: THandle): BOOL;
  external 'CloseHandle@kernel32.dll stdcall';

{ Asks Wakeful to exit normally, as if the user chose Exit, and waits until it has. }
procedure CloseWakeful;
var
  ExitEvent: THandle;
  Tries: Integer;
begin
  ExitEvent := OpenEvent(EVENT_MODIFY_STATE, False, 'Local\{#InstanceName}.Exit');
  if ExitEvent = 0 then
    Exit;

  SetEvent(ExitEvent);
  CloseHandle(ExitEvent);

  Tries := 0;
  while CheckForMutexes('{#InstanceName}') and (Tries < CloseTimeoutSeconds * 10) do
  begin
    Sleep(100);
    Tries := Tries + 1;
  end;
end;

{ Returns False if the user wants to leave Wakeful running, which cancels everything.
  A fully silent run can't ask, so it counts as No. }
function OfferToCloseWakeful(Activity: String): Boolean;
begin
  Result := True;
  if not CheckForMutexes('{#InstanceName}') then
    Exit;

  Result := SuppressibleMsgBox(
    'Wakeful is running and needs to close before ' + Activity + ' can continue.' + #13#10#13#10
      + 'All your saved settings will be kept.' + #13#10#13#10
      + 'Close it now?',
    mbConfirmation, MB_YESNO, IDNO) = IDYES;
  if Result then
    CloseWakeful;
end;

function InitializeSetup: Boolean;
begin
  Result := OfferToCloseWakeful('setup');
end;

function InitializeUninstall: Boolean;
begin
  Result := OfferToCloseWakeful('uninstall');
end;

{ Uninstalling has to remove the startup entry, so it leaves this empty file next to the saved
  settings to remember that "Start with Windows" was on. }
function StartupNote: String;
begin
  Result := ExpandConstant('{userappdata}\Wakeful\start-with-windows');
end;

{ Ticks the startup box if "Start with Windows" is on now, or was on when last uninstalled.
  A /TASKS= choice on the command line wins. }
procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpSelectTasks) and not StartupBoxIsSet then
  begin
    StartupBoxIsSet := True; { Only once, so going Back and Next keeps the user's choice. }
    if (ExpandConstant('{param:TASKS|none given}') = 'none given')
      and (RegValueExists(HKEY_CURRENT_USER, RunKey, '{#StartupValue}') or FileExists(StartupNote)) then
    begin
      WizardSelectTasks('startup');
    end;
  end;
end;

{ A ticked box is handled by the Registry section. An unticked one has to turn startup off. }
procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    if not WizardIsTaskSelected('startup') then
      RegDeleteValue(HKEY_CURRENT_USER, RunKey, '{#StartupValue}');
    DeleteFile(StartupNote); { It has done its job. }
  end;
end;

{ Removes the startup entry whether the installer or the app created it, but leaves it alone
  if it starts a copy of Wakeful in another folder. }
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Command: String;
begin
  if (CurUninstallStep = usUninstall)
    and RegQueryStringValue(HKEY_CURRENT_USER, RunKey, '{#StartupValue}', Command)
    and (CompareText(Command, ExpandConstant('"{app}\{#AppExe}"')) = 0) then
  begin
    RegDeleteValue(HKEY_CURRENT_USER, RunKey, '{#StartupValue}');
    ForceDirectories(ExtractFileDir(StartupNote));
    SaveStringToFile(StartupNote, '', False);
  end;
end;
