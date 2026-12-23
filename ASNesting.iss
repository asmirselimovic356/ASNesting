; ASNesting Windows installer - Inno Setup 6
#define MyAppName "ASNesting"
#define MyAppVersion "0.2.0"
#define MyAppPublisher "ASNesting"
#define MyAppExeName "ASNesting.exe"

[Setup]
AppId={{A4B1D7C2-6E9A-4A72-9A3B-8F7D9A12C501}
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
Name: "bosnian"; MessagesFile: "compiler:Languages\Bosnian.isl"

[Tasks]
Name: "desktopicon"; Description: "Kreiraj ikonu na radnoj površini"; GroupDescription: "Dodatne ikone:"

[Files]
Source: "dist\ASNesting\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\ASNesting"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\ASNesting"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Pokreni ASNesting"; Flags: postinstall nowait skipifsilent
