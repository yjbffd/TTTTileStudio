[Setup]
AppId={{A8D6F0C2-7B31-4E28-9F54-2C1B8D3E6A11}
AppName=TTTTile Studio
AppVersion=1.0.1
AppVerName=TTTTile Studio 1.0.1
AppPublisher=TTTTile Studio
DefaultDirName={localappdata}\Programs\TTTTile Studio
DisableDirPage=no
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\..\dist
OutputBaseFilename=TTTTileStudio-Setup
SetupIconFile=assets\app.ico
UninstallDisplayIcon={app}\TTTTileStudio.exe
Compression=lzma2/ultra64
SolidCompression=yes
VersionInfoVersion=1.0.1.0
VersionInfoProductVersion=1.0.1
VersionInfoProductName=TTTTile Studio
VersionInfoDescription=TTTTile Studio Setup
VersionInfoCompany=TTTTile Studio

[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "src\bin\x64\Release\net8.0-windows10.0.19041.0\win-x64\publish\*"; DestDir: "{app}"; Excludes: "data\settings.json"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "default_data\settings.json"; DestDir: "{app}\data"; Flags: onlyifdoesntexist uninsneveruninstall
Source: "default_data\slides.json"; DestDir: "{app}\data"; Flags: onlyifdoesntexist uninsneveruninstall
Source: "default_data\studio.json"; DestDir: "{app}\data"; Flags: onlyifdoesntexist uninsneveruninstall

[Icons]
Name: "{group}\TTTTile Studio"; Filename: "{app}\TTTTileStudio.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\TTTTile Studio"; Filename: "{app}\TTTTileStudio.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\TTTTileStudio.exe"; Description: "{cm:LaunchProgram,TTTTile Studio}"; Flags: nowait postinstall skipifsilent
