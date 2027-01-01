; Non-commercial use only.
#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif

#define MyAppName "Ncm2Mp3"
#define MyAppPublisher "Feiyang Studios"
#define MyAppExeName "Ncm2Mp3GUI.exe"
#define MyAppURL "https://github.com/feiyangstudions/Ncm2Mp3"
#define DoubleAmp(Value) StringChange(Value, "&", "&&")
#define PublishDir "..\publish\win-x64"

[Setup]
AppId={{B5C82DC2-40DD-40FF-A1EC-40B6678AA251}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppSupportURL={#MyAppURL}
DefaultDirName={autopf}\{#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExeName}
; x64compatible 覆盖 x64 Windows 和 ARM64 Windows 11（模拟运行）
; 若不想让 ARM64 用户装 x64 包，改为：ArchitecturesAllowed=x64compatible and not arm64
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=..\output
OutputBaseFilename=Ncm2Mp3-x64-{#MyAppVersion}-Setup
SolidCompression=yes
WizardStyle=modern dynamic windows11

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#DoubleAmp(MyAppName)}}"; Flags: nowait postinstall skipifsilent
