; ASNesting .NET Windows installer
#define MyAppName "ASNesting"
#define MyAppVersion "1.0.0-alpha.1"
#define MyAppPublisher "ASNesting"
#define MyAppExeName "ASNesting.exe"

[Setup]
AppId={{B4E3C2D1-7A6F-4C5B-9D8E-1234567890AB}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\ASNesting
DefaultGroupName=ASNesting
OutputDir=installer
OutputBaseFilename=ASNesting_Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
ArchitecturesInstallIn64BitMode=x64
UninstallDisplayIcon={app}\{#MyAppExeName}
DisableProgramGroupPage=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Kreiraj ikonu na radnoj površini"; GroupDescription: "Dodatne ikone:"

[Files]
Source: "publish\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\ASNesting"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\ASNesting"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Pokreni ASNesting"; Flags: postinstall nowait skipifsilent
