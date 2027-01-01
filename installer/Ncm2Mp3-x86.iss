; Non-commercial use only.
#ifndef MyAppVersion
  #define MyAppVersion "1.0.0"
#endif

#define MyAppName "Ncm2Mp3"
#define MyAppPublisher "Feiyang Studios"
#define MyAppExeName "Ncm2Mp3GUI.exe"
#define MyAppURL "https://github.com/feiyangstudions/Ncm2Mp3"
#define DoubleAmp(Value) StringChange(Value, "&", "&&")
#define PublishDir "..\publish\win-x86"

[Setup]
AppId={{B5C82DC2-40DD-40FF-A1EC-40B6678AA251}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppSupportURL={#MyAppURL}
DefaultDirName={autopf}\{#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExeName}
; 32 位应用允许在 x86、x64、ARM64 Windows 上运行（后两者靠模拟）
ArchitecturesAllowed=x86compatible
; 不要设置 ArchitecturesInstallIn64BitMode，32 位程序用 32 位安装模式
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=..\output
OutputBaseFilename=Ncm2Mp3-x86-{#MyAppVersion}-Setup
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
