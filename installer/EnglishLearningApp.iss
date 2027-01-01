; Inno Setup 6.3 or later. Build it with installer\build-installer.ps1.
; Save this file as UTF-8 with BOM: it contains Ukrainian text.

#ifndef AppVersion
  #error Define AppVersion. Use installer\build-installer.ps1.
#endif
#ifndef SourceDir
  #define SourceDir "..\artifacts\publish"
#endif
#ifndef OutputDir
  #define OutputDir "..\artifacts"
#endif

#define AppName "English Learning App"
#define AppExe "EnglishLearningApp.Desktop.exe"
#define AppRepository "https://github.com/NizelanStasiv/EnglishLearningApp"
#define Manifest "install-files.txt"
; The app holds this mutex while it runs (App.xaml.cs).
#define RunningMutex "EnglishLearningApp.Desktop.Running"

[Setup]
; Never change AppId: it connects an update to the installed version.
AppId={{8C1F4A7E-5B2D-4E93-A6C4-1D7B9F30E258}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=NizelanStasiv
AppPublisherURL={#AppRepository}
AppSupportURL={#AppRepository}/issues
AppUpdatesURL={#AppRepository}/releases
VersionInfoVersion={#AppVersion}
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\EnglishLearningApp
; A fixed folder keeps the removal of old files away from other data.
DisableDirPage=yes
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
LicenseFile=..\LICENSE
CloseApplications=yes
RestartApplications=no
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
OutputDir={#OutputDir}
OutputBaseFilename=EnglishLearningApp-Setup-{#AppVersion}-x64

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "ukrainian"; MessagesFile: "compiler:Languages\Ukrainian.isl"

[CustomMessages]
english.DataKept=Your downloaded models and learning data were not removed.%n%nModels: %1%nSettings, history and AI engines: %2%n%nDelete these folders yourself if you do not need them.
ukrainian.DataKept=Завантажені моделі та дані навчання не видалено.%n%nМоделі: %1%nНалаштування, історія та AI-рушії: %2%n%nЯкщо вони вам не потрібні, видаліть ці папки самостійно.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[Code]
var
  { The file list of the installed version. It is nil for a new installation. }
  OldFiles: TStringList;

{ True for a relative path inside the program folder that is not user data. }
function IsProgramFile(const Name: String): Boolean;
begin
  Result := (Name <> '') and (Name[1] <> '\') and (Pos('..', Name) = 0) and
    (Pos(':', Name) = 0) and (Pos('/', Name) = 0) and (Pos('models\', Lowercase(Name)) <> 1);
end;

{ RemoveDir removes only empty folders. }
procedure RemoveEmptyFolders(const AppDir: String; Name: String);
begin
  Name := ExtractFileDir(Name);
  while (Name <> '') and RemoveDir(AppDir + '\' + Name) do
    Name := ExtractFileDir(Name);
end;

{ Keeps the list of the installed version before the new files replace it. }
procedure ReadOldFileList;
var
  FileName: String;
begin
  FileName := ExpandConstant('{app}\{#Manifest}');
  if not FileExists(FileName) then
    Exit;

  OldFiles := TStringList.Create;
  OldFiles.LoadFromFile(FileName);
end;

procedure FreeOldFileList;
begin
  if OldFiles <> nil then
  begin
    OldFiles.Free;
    OldFiles := nil;
  end;
end;

{ Deletes the files that the installed version had and this version does not have.
  Only files from the list of the installed version can be deleted. }
procedure RemoveStaleFiles;
var
  AppDir: String;
  NewFiles: TStringList;
  I: Integer;
begin
  if OldFiles = nil then
    Exit;

  AppDir := ExpandConstant('{app}');
  NewFiles := TStringList.Create;
  try
    NewFiles.LoadFromFile(AppDir + '\{#Manifest}');
    for I := 0 to OldFiles.Count - 1 do
      if IsProgramFile(OldFiles[I]) and (NewFiles.IndexOf(OldFiles[I]) < 0) and
        FileExists(AppDir + '\' + OldFiles[I]) then
      begin
        if DeleteFile(AppDir + '\' + OldFiles[I]) then
          RemoveEmptyFolders(AppDir, OldFiles[I])
        else
          Log('Not removed: ' + OldFiles[I]);
      end;
  finally
    NewFiles.Free;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssInstall then
    ReadOldFileList
  else if CurStep = ssPostInstall then
  begin
    { The new files are installed, so a cancelled update cannot lose files. }
    RemoveStaleFiles;
    FreeOldFileList;
  end;
end;

procedure DeinitializeSetup;
begin
  FreeOldFileList;
end;

{ A running app keeps its files locked. Ask the user to close it before the uninstall. }
function InitializeUninstall: Boolean;
begin
  Result := True;
  while Result and CheckForMutexes('{#RunningMutex}') do
    Result := SuppressibleMsgBox(FmtMessage(SetupMessage(msgUninstallAppRunningError), ['{#AppName}']),
      mbError, MB_OKCANCEL, IDCANCEL) = IDOK;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    SuppressibleMsgBox(
      FmtMessage(CustomMessage('DataKept'), [ExpandConstant('{app}\models'),
        ExpandConstant('{localappdata}\EnglishLearningApp')]),
      mbInformation, MB_OK, IDOK);
end;
