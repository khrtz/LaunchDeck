#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef PublishDir
  #define PublishDir "..\.artifacts\win-x64"
#endif

[Setup]
AppId={{B6F740AD-6873-4DA2-B3E0-D9712BD42BD2}
AppName=LaunchDeck
AppVersion={#AppVersion}
AppPublisher=khrtz
AppPublisherURL=https://khrtz.github.io/LaunchDeck/
AppSupportURL=https://github.com/khrtz/LaunchDeck/issues
AppUpdatesURL=https://github.com/khrtz/LaunchDeck/releases/latest
DefaultDirName={localappdata}\Programs\LaunchDeck
DefaultGroupName=LaunchDeck
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19045
AppMutex=Local\LaunchDeck-Installer
UninstallDisplayIcon={app}\LaunchDeck.exe
SetupIconFile=..\Assets\LaunchDeck.ico
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
OutputBaseFilename=LaunchDeck-Setup-win-x64

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\LaunchDeck"; Filename: "{app}\LaunchDeck.exe"
Name: "{autodesktop}\LaunchDeck"; Filename: "{app}\LaunchDeck.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\LaunchDeck.exe"; Description: "{cm:LaunchProgram,LaunchDeck}"; Flags: nowait postinstall skipifsilent
