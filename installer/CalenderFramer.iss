; CalenderFramer Desktop Windows インストーラー定義 (Inno Setup 6 / PKG-18)
; 事前手順:
;   dotnet publish src\CalenderFramer.Desktop\CalenderFramer.Desktop.csproj -c Release -r win-x64 --self-contained true -o publish\CalenderFramer_v1.1_win-x64
;   iscc installer\CalenderFramer.iss

#define MyAppName "CalenderFramer Desktop"
#define MyAppVersion "1.1.0"
#define MyAppPublisher "CalenderFramer"
#define MyAppURL "https://github.com/Hakutaka683681/CalenderFramerPackage"
#define MyAppExeName "CalenderFramer.Desktop.exe"
#define MyPublishDir "..\publish\CalenderFramer_v1.1_win-x64"

[Setup]
AppId={{6F49B8C2-9B2B-4E9A-9D86-61E93387D4E5}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={autopf}\CalenderFramer
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
OutputDir=..\backups
OutputBaseFilename=CalenderFramer_v1.1_win-x64_Setup
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog

[Languages]
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#MyPublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
