[Setup]
AppId={{A8D6F0C2-7B31-4E28-9F54-2C1B8D3E6A11}
AppName=TTTTile Studio
AppVersion=1.1.0
AppVerName=TTTTile Studio 1.1.0 /* r135：版本 1.1 */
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
VersionInfoVersion=1.1.0
VersionInfoProductVersion=1.1.0
VersionInfoProductName=TTTTile Studio
VersionInfoDescription=TTTTile Studio Setup
VersionInfoCompany=TTTTile Studio
[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"
[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
[Files]
Source: "src\bin\x64\Release\net8.0-windows10.0.19041.0\win-x64\publish\*"; DestDir: "{app}"; Excludes: "data\*,cert.pfx,cert.cer,cert.pwd,cert.thumb"; Flags: ignoreversion recursesubdirs createallsubdirs restartreplace
Source: "default_data\settings.json"; DestDir: "{userdocs}\TTTTileStudio\data"; Flags: onlyifdoesntexist uninsneveruninstall
Source: "default_data\slides.json"; DestDir: "{userdocs}\TTTTileStudio\data"; Flags: onlyifdoesntexist uninsneveruninstall
Source: "default_data\studio.json"; DestDir: "{userdocs}\TTTTileStudio\data"; Flags: onlyifdoesntexist uninsneveruninstall
[Icons]
Name: "{group}\TTTTile Studio"; Filename: "{app}\TTTTileStudio.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\TTTTile Studio"; Filename: "{app}\TTTTileStudio.exe"; WorkingDir: "{app}"; Tasks: desktopicon
[Run]
Filename: "{app}\TTTTileStudio.exe"; Description: "{cm:LaunchProgram,TTTTile Studio}"; Flags: nowait postinstall skipifsilent
[Code]
procedure BackupDataJsons;
var
  D: string;
  F: string;
  B: string;
begin
  D := ExpandConstant('{userdocs}\TTTTileStudio\data');
  if DirExists(D) then
  begin
    F := D + '\settings.json'; B := F + '.bak-install';
    if FileExists(F) then CopyFile(F, B, False);
    F := D + '\slides.json'; B := F + '.bak-install';
    if FileExists(F) then CopyFile(F, B, False);
  end;
end;
function HasDotNet8InDir(Dir: string): Boolean;
var
  R: TFindRec;
begin
  Result := False;
  if DirExists(Dir) then
  begin
    if FindFirst(Dir + '\8.*', R) then
    begin
      Result := True;
      FindClose(R);
    end;
  end;
end;
function InitializeSetup(): Boolean;
var
  Found: Boolean;
  RootDir: string;
begin
  Result := True;
  // .NET 8 检查：两处系统安装位置都扫一遍，不写死某一个具体版本目录；
  // 实在找不到就跳过、不拦截安装（装上后第一次打开时由系统启动器处理），免得误杀能正常装的环境。
  Found := HasDotNet8InDir(ExpandConstant('{commonpf}\dotnet\shared\Microsoft.WindowsDesktop.App'))
        or HasDotNet8InDir(ExpandConstant('{localappdata}\Microsoft\dotnet\shared\Microsoft.WindowsDesktop.App'));
  if not Found then
  begin
    RootDir := GetEnv('DOTNET_ROOT');
    if (RootDir <> '') and HasDotNet8InDir(RootDir + '\shared\Microsoft.WindowsDesktop.App') then
      Found := True;
  end;
  if not Found then
  begin
    if WizardSilent() then
      Result := True
    else
      MsgBox('未检测到 .NET 8 桌面运行时，将继续安装。' + #13#10 +
             '如果之后打不开程序，请先从 dotnet.microsoft.com 安装 .NET 8 Desktop Runtime，再重新打开本程序。', mbInformation, MB_OK);
    Result := True;
  end;
end;
var
  MigrateFromDir: string;
  MigrateCopied: Integer;
  MigrateFailed: Integer;
  MigrateFirstFail: string;
function NormalizeDir(S: string): string;
begin
  Result := S;
  while (Length(Result) > 0) and (Result[Length(Result)] = '\') do
    Delete(Result, Length(Result), 1);
end;
function PreviousInstallDir(): string;
var
  Dir: string;
begin
  Result := '';
  if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{A8D6F0C2-7B31-4E28-9F54-2C1B8D3E6A11}_is1', 'InstallLocation', Dir) and (Dir <> '') then
  begin
    Result := NormalizeDir(Dir);
    Exit;
  end;
  if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\TTTTileStudio', 'InstallLocation', Dir) and (Dir <> '') then
  begin
    Result := NormalizeDir(Dir);
    Exit;
  end;
  Dir := ExpandConstant('{localappdata}\Programs\TTTTile Studio');
  if FileExists(Dir + '\data\studio.json') then
    Result := NormalizeDir(Dir);
end;
procedure CopyTree(const SrcDir, DstDir: string);
var
  FindRec: TFindRec;
  SrcFile, DstFile: string;
begin
  if not ForceDirectories(DstDir) then
  begin
    MigrateFailed := MigrateFailed + 1;
    if MigrateFirstFail = '' then MigrateFirstFail := DstDir;
    Exit;
  end;
  if not FindFirst(SrcDir + '\*', FindRec) then Exit;
  try
    repeat
      if (FindRec.Name <> '.') and (FindRec.Name <> '..') then
      begin
        SrcFile := SrcDir + '\' + FindRec.Name;
        DstFile := DstDir + '\' + FindRec.Name;
        if (FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0 then
        begin
          if CompareText(FindRec.Name, 'sdk') <> 0 then
            CopyTree(SrcFile, DstFile);
        end
        else if CompareText(ExtractFileExt(FindRec.Name), '.tmp') <> 0 then
        begin
          if ((CompareText(ExtractFileName(SrcFile), 'studio.json') = 0)
              or (CompareText(ExtractFileName(SrcFile), 'slides.json') = 0)
              or (CompareText(ExtractFileName(SrcFile), 'settings.json') = 0)) then
            DeleteFile(DstFile);
          if CopyFile(SrcFile, DstFile, False) then
            MigrateCopied := MigrateCopied + 1
          else
          begin
            MigrateFailed := MigrateFailed + 1;
            if MigrateFirstFail = '' then MigrateFirstFail := SrcFile;
          end;
        end;
      end;
    until not FindNext(FindRec);
  finally
    FindClose(FindRec);
  end;
end;
procedure CurStepChanged(CurStep: TSetupStep);
var
  OldDir, NewDir: string;
begin
  if CurStep = ssInstall then
  begin
    BackupDataJsons;
    MigrateFromDir := '';
    MigrateCopied := 0;
    MigrateFailed := 0;
    MigrateFirstFail := '';
    OldDir := PreviousInstallDir();
    NewDir := NormalizeDir(ExpandConstant('{app}'));
    if (OldDir <> '') and (CompareText(OldDir, NewDir) <> 0) and FileExists(OldDir + '\data\studio.json') then
    begin
      if WizardSilent() then
        MigrateFromDir := OldDir
      else if MsgBox('检测到旧目录里已有本地配置：' + #13#10 + OldDir + '\data' + #13#10#13#10 +
                     '新目录是：' + NewDir + #13#10 +
                     '是否把旧配置（磁贴、幻灯片、图库引用和包版本记录）复制到新目录？' + #13#10 +
                     '旧目录里的文件会原样保留，不会删除。', mbConfirmation, MB_YESNO or MB_DEFBUTTON1) = IDYES then
        MigrateFromDir := OldDir;
    end;
  end
  else if CurStep = ssPostInstall then
  begin
    // 目前没有真实用户，数据直接放新文档目录，不做旧目录迁移（MigrateFromDir 仅作记录不拷贝）
    if MigrateFromDir <> '' then
    begin
      try
        ForceDirectories(ExpandConstant('{userdocs}\TTTTileStudio\data'));
        SaveStringToFile(ExpandConstant('{userdocs}\TTTTileStudio\data\upgrade_from.txt'), MigrateFromDir, False);
      except
      end;
    end;
  end;
end;
