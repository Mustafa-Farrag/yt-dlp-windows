#define MyAppName "YtDlpStudio"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "YtDlpStudio"
#define MyAppExeName "YtDlpStudio.App.exe"
#define PublishDir "..\artifacts\publish\win-x64"

[Setup]
AppId={{8D6B4A2E-7C91-4B28-9E12-5B1A7F3C9A10}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DisableDirPage=no
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
OutputDir=..\artifacts
OutputBaseFilename=YtDlpStudio-Setup
SetupIconFile=..\src\YtDlpStudio.App\Assets\AppIcon.ico
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
UninstallDisplayIcon={app}\{#MyAppExeName}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}\bin"

[Code]
var
  DownloadPage: TDownloadWizardPage;
  NeedYtDlp, NeedFfmpeg, NeedDeno: Boolean;

function OnDownloadProgress(const Url, FileName: String; const Progress, ProgressMax: Int64): Boolean;
begin
  Result := True;
end;

procedure InitializeWizard;
begin
  DownloadPage := CreateDownloadPage(
    'Downloading Dependencies',
    'Downloading yt-dlp, FFmpeg, and Deno into your installation directory...',
    @OnDownloadProgress);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  LocalDepsDir: String;
begin
  Result := True;

  if CurPageID = wpReady then
  begin
    LocalDepsDir := ExpandConstant('{src}\deps');
    NeedYtDlp := not FileExists(LocalDepsDir + '\yt-dlp.exe');
    NeedFfmpeg := not (FileExists(LocalDepsDir + '\ffmpeg.exe') and FileExists(LocalDepsDir + '\ffprobe.exe'));
    NeedDeno := not FileExists(LocalDepsDir + '\deno.exe');

    if NeedYtDlp or NeedFfmpeg or NeedDeno then
    begin
      DownloadPage.Show;
      try
        try
          DownloadPage.Clear;
          if NeedYtDlp then
            DownloadPage.Add('https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe', 'yt-dlp.exe', '');
          if NeedFfmpeg then
            DownloadPage.Add('https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip', 'ffmpeg.zip', '');
          if NeedDeno then
            DownloadPage.Add('https://github.com/denoland/deno/releases/latest/download/deno-x86_64-pc-windows-msvc.zip', 'deno.zip', '');

          DownloadPage.Download;
          Result := True;
        except
          if DownloadPage.AbortedByUser then
            MsgBox('Dependency download was canceled by the user.', mbError, MB_OK)
          else
            MsgBox('Failed to download dependencies: ' + GetExceptionMessage, mbCriticalError, MB_OK);
          Result := False;
        end;
      finally
        DownloadPage.Hide;
      end;
    end;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  BinDir, TmpDir, LocalDepsDir, PSCommand: String;
  ResultCode: Integer;
begin
  if CurStep = ssPostInstall then
  begin
    BinDir := ExpandConstant('{app}\bin');
    TmpDir := ExpandConstant('{tmp}');
    LocalDepsDir := ExpandConstant('{src}\deps');
    ForceDirectories(BinDir);

    if NeedYtDlp then
      FileCopy(TmpDir + '\yt-dlp.exe', BinDir + '\yt-dlp.exe', False)
    else
      FileCopy(LocalDepsDir + '\yt-dlp.exe', BinDir + '\yt-dlp.exe', False);

    if not NeedFfmpeg then
    begin
      FileCopy(LocalDepsDir + '\ffmpeg.exe', BinDir + '\ffmpeg.exe', False);
      FileCopy(LocalDepsDir + '\ffprobe.exe', BinDir + '\ffprobe.exe', False);
    end;

    if not NeedDeno then
      FileCopy(LocalDepsDir + '\deno.exe', BinDir + '\deno.exe', False);

    if NeedFfmpeg or NeedDeno then
    begin
      PSCommand := '$ErrorActionPreference = "Stop"; ';
      if NeedFfmpeg then
      begin
        PSCommand := PSCommand +
          '$ffOut = "' + TmpDir + '\ffmpeg_ext"; ' +
          'Expand-Archive -Path "' + TmpDir + '\ffmpeg.zip" -DestinationPath $ffOut -Force; ' +
          'Get-ChildItem -Path $ffOut -Recurse -Include ffmpeg.exe,ffprobe.exe | Copy-Item -Destination "' + BinDir + '" -Force; ';
      end;
      if NeedDeno then
      begin
        PSCommand := PSCommand +
          'Expand-Archive -Path "' + TmpDir + '\deno.zip" -DestinationPath "' + BinDir + '" -Force; ';
      end;

      if not Exec('powershell.exe', '-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command "' + PSCommand + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
      begin
        MsgBox('Failed to extract FFmpeg/Deno archives into ' + BinDir, mbError, MB_OK);
      end;
    end;
  end;
end;
