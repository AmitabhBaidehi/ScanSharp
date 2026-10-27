; Inno Setup Script for ScanSharp static static x64 Windows installer
; Compatible with Windows Server 2016, 2019, 2022, Windows 10, Windows 11

#define MyAppName "ScanSharp"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "ScanSharp Security Team"
#define MyAppExeName "ScanSharp.UI.exe"

[Setup]
AppId={{D9A83F12-8E1A-4C82-94C3-7E1A9D4B5C62}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputBaseFilename=ScanSharp_Setup_x64
OutputDir=..\dist
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
UninstallDisplayIcon={app}\{#MyAppExeName}
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline dialog
CloseApplications=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; Main application binaries (Release build, x64, excluding PDBs)
Source: "..\ScanSharp.UI\bin\x64\Release\net48\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb"
; Explicitly include resources
Source: "..\resources\rules.json"; DestDir: "{app}\resources"; Flags: ignoreversion
Source: "..\resources\sql-rules.json"; DestDir: "{app}\resources"; Flags: ignoreversion
Source: "..\resources\sp2016-se-rules.json"; DestDir: "{app}\resources"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
// .NET Framework 4.8 Registry Check
function IsDotNet48Installed(): Boolean;
var
  ReleaseVal: Cardinal;
begin
  Result := False;
  if RegQueryDWordValue(HKLM64, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', ReleaseVal) or
     RegQueryDWordValue(HKLM, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', ReleaseVal) then
  begin
    // 528040 is the minimum Release DWORD for .NET Framework 4.8
    if ReleaseVal >= 528040 then
      Result := True;
  end;
end;

function InitializeSetup(): Boolean;
begin
  Result := True;
  if not IsDotNet48Installed() then
  begin
    MsgBox('ScanSharp requires Microsoft .NET Framework 4.8 or higher to be installed on your system.' + #13#10 + #13#10 +
           'Please download and install .NET Framework 4.8 from:' + #13#10 +
           'https://dotnet.microsoft.com/download/dotnet-framework/net48' + #13#10 + #13#10 +
           'Setup will now cancel.', mbCriticalError, MB_OK);
    Result := False;
  end;
end;
