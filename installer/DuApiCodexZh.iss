; DuApi · Codex 中文助手 Windows Installer Script (Inno Setup 6)

#define MyAppName "DuApi Codex 中文助手"
#define MyAppDisplayName "DuApi · Codex 中文助手"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "DuApi.cc"
#define MyAppURL "https://duapi.cc/"
#define MyAppExeName "DuApiCodexZh.exe"

[Setup]
AppId={{8E9D5C4A-4B61-4E9B-9E38-6A1B2C3D4E5F}
AppName={#MyAppDisplayName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppDisplayName} v{#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={autopf}\DuApiCodexZh
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=DuApiCodexZh-Setup-{#MyAppVersion}
SetupIconFile=..\assets\AppIcon.ico
WizardStyle=modern
WizardImageFile=WizardSidebar.bmp
WizardSmallImageFile=WizardSmall.bmp
Compression=lzma2/ultra64
SolidCompression=yes
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppDisplayName}
CloseApplications=yes
RestartApplications=no
VersionInfoVersion=1.0.0.0
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription={#MyAppDisplayName} Windows 安装包
VersionInfoProductName={#MyAppDisplayName}
VersionInfoCopyright=Copyright (C) 2026 {#MyAppPublisher}

[Languages]
Name: "chinesesimplified"; MessagesFile: "ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\dist\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\assets\AppIcon.ico"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppDisplayName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\AppIcon.ico"; Comment: "Codex Desktop 无损中文启动工具 (DuApi.cc)"
Name: "{group}\{cm:ProgramOnTheWeb}"; Filename: "{#MyAppURL}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\AppIcon.ico"; Tasks: desktopicon; Comment: "Codex Desktop 无损中文启动工具 (DuApi.cc)"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppDisplayName}}"; Flags: nowait postinstall skipifsilent
Filename: "{#MyAppURL}"; Description: "{cm:OpenWebsiteAfterInstall}"; Flags: shellexec postinstall unchecked skipifsilent
