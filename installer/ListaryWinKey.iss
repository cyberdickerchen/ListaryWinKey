; Inno Setup 6 script. Build with ..\build.ps1, which passes /DAppVersion.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif
#define AppName "ListaryWinKey"
#define AppExe "ListaryWinKey.exe"
#define AppRepo "https://github.com/cyberdickerchen/ListaryWinKey"
#define TaskName "ListaryWinKey"

[Setup]
AppId={{6B0E2C1D-4F7A-4C55-9B2E-8D1F3A7C5E90}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=ListaryWinKey contributors
AppPublisherURL={#AppRepo}
AppSupportURL={#AppRepo}/issues
AppUpdatesURL={#AppRepo}/releases
; Fixed location: Program Files is writable only by administrators, which
; matters because the app runs elevated. The startup task points here.
DefaultDirName={autopf}\{#AppName}
DisableDirPage=yes
DisableProgramGroupPage=yes
DefaultGroupName={#AppName}
PrivilegesRequired=admin
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
LicenseFile=..\LICENSE
InfoAfterFile=after-install.txt
OutputDir=..\dist
OutputBaseFilename={#AppName}-Setup-{#AppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
VersionInfoVersion={#AppVersion}
VersionInfoProductName={#AppName}
VersionInfoDescription={#AppName} Setup

[Files]
Source: "..\bin\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\obj\ListaryWinKey.task.xml"; DestDir: "{tmp}"

[Icons]
Name: "{autoprograms}\{#AppName}\Start {#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autoprograms}\{#AppName}\Stop {#AppName}"; Filename: "{app}\{#AppExe}"; Parameters: "--stop"

[Run]
Filename: "{sys}\schtasks.exe"; Parameters: "/Create /TN ""{#TaskName}"" /XML ""{tmp}\ListaryWinKey.task.xml"" /F"; \
  Flags: runhidden waituntilterminated; StatusMsg: "Setting it to start when you sign in..."
; runascurrentuser: start it with Setup's admin rights (postinstall entries
; otherwise run as the original user, which would show a second UAC prompt).
Filename: "{app}\{#AppExe}"; Description: "Start {#AppName} now"; Flags: postinstall nowait runascurrentuser

[UninstallRun]
Filename: "{sys}\schtasks.exe"; Parameters: "/Delete /TN ""{#TaskName}"" /F"; Flags: runhidden; RunOnceId: "DeleteTask"
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM {#AppExe}"; Flags: runhidden; RunOnceId: "StopApp"

[Code]
function IsProcessRunning(const FileName: String): Boolean;
var
  Locator, Service, Items: Variant;
begin
  Result := False;
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('.', 'root\CIMV2');
    Items := Service.ExecQuery(Format('SELECT ProcessId FROM Win32_Process WHERE Name = ''%s''', [FileName]));
    Result := Items.Count > 0;
  except
  end;
end;

function InitializeSetup(): Boolean;
begin
  Result := True;
  if IsProcessRunning('ListaryWithWinKey.exe') and not WizardSilent() then
    MsgBox('The original ListaryWithWinKey is running.' + #13#10#13#10 +
      'Running both makes the Windows key open Listary and close it again straight away. ' +
      'After installing, stop ListaryWithWinKey and remove it from startup (its Configurator, ' +
      'Task Scheduler or the Startup folder).', mbInformation, MB_OK);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ResultCode: Integer;
begin
  // Stop a running copy so an upgrade can replace the exe.
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#AppExe}', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Result := '';
end;
