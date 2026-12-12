; Inno Setup 6 script for the Wakeful installer.
;
; Build the standalone exe first, then this script:
;   dotnet publish src/Wakeful -p:PublishProfile=self-contained
;   ISCC.exe installer/wakeful.iss
;
; Everything installs for the current user only, so it never asks for admin rights.

#define AppExe "Wakeful.exe"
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

; Same name as InstanceName in Program.cs. Setup asks the user to exit Wakeful if it is running.
AppMutex=Wakeful.SingleInstance

; Don't re-tick "Start with Windows" on upgrades. The user may have turned it off in the app.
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
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Wakeful"; ValueData: """{app}\{#AppExe}"""; Tasks: startup

[Run]
Filename: "{app}\{#AppExe}"; Description: "Start Wakeful now"; Flags: nowait postinstall skipifsilent

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';

{ Removes the startup entry whether the installer or the app created it, but leaves it alone
  if it starts a copy of Wakeful in another folder. }
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Command: String;
begin
  if (CurUninstallStep = usUninstall)
    and RegQueryStringValue(HKEY_CURRENT_USER, RunKey, 'Wakeful', Command)
    and (CompareText(Command, ExpandConstant('"{app}\{#AppExe}"')) = 0) then
  begin
    RegDeleteValue(HKEY_CURRENT_USER, RunKey, 'Wakeful');
  end;
end;
