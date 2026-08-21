; RoboDrop Installer Script for Inno Setup 7
; https://github.com/andruhan123YT/RoboDrop

#define MyAppName "RoboDrop"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "andruhan123YT"
#define MyAppURL "https://github.com/andruhan123YT/RoboDrop"

[Setup]
AppId={{8F3A2B1C-9D4E-4F5A-8B6C-1E2D3F4A5B6C}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={autopf}\{#MyAppName}
DisableProgramGroupPage=yes
LicenseFile=LICENSE
OutputDir=.\
OutputBaseFilename=RoboDrop-Setup
SetupIconFile=src\icon.ico
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=admin
UninstallDisplayIcon={app}\RoboMove.exe

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Files]
; Main executables
Source: "RoboDropShell.dll"; DestDir: "{app}"; Flags: ignoreversion regserver 64bit
Source: "RoboMove.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "README.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\README.md"

[Registry]
; Register shell extension
Root: HKCR; Subkey: "*\shellex\DragDropHandlers\RoboDrop"; ValueType: string; ValueName: ""; ValueData: "{{8F3A2B1C-9D4E-4F5A-8B6C-1E2D3F4A5B6C}"; Flags: uninsdeletekey
Root: HKCR; Subkey: "Directory\shellex\DragDropHandlers\RoboDrop"; ValueType: string; ValueName: ""; ValueData: "{{8F3A2B1C-9D4E-4F5A-8B6C-1E2D3F4A5B6C}"; Flags: uninsdeletekey

[Run]
Filename: "{app}\README.md"; Description: "Open README file"; Flags: postinstall shellexec skipifsilent unchecked
Filename: "https://github.com/andruhan123YT/RoboDrop"; Description: "Visit project on GitHub"; Flags: postinstall shellexec skipifsilent unchecked

[UninstallRun]
; Unregister DLL before uninstall
Filename: "regsvr32.exe"; Parameters: "/u /s ""{app}\RoboDropShell.dll"""; Flags: runhidden

[Code]
procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
begin
  if CurStep = ssPostInstall then
  begin
    // Restart Explorer to reload shell extensions
    Exec('taskkill', '/F /IM explorer.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    Exec(ExpandConstant('{win}\explorer.exe'), '', '', SW_SHOW, ewNoWait, ResultCode);
  end;
end;
