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
AppMutex=YtDlpStudio_SingleInstance_Mutex
CloseApplications=yes
CloseApplicationsFilter=YtDlpStudio.App.exe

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
  LocalDepsDir, CacheDir: String;
begin
  Result := True;

  if CurPageID = wpReady then
  begin
    LocalDepsDir := ExpandConstant('{src}\deps');
    CacheDir := ExpandConstant('{localappdata}\YtDlpStudio\cache');
    ForceDirectories(CacheDir);

    NeedYtDlp := not (FileExists(LocalDepsDir + '\yt-dlp.exe') or FileExists(CacheDir + '\yt-dlp.exe'));
    NeedFfmpeg := not ((FileExists(LocalDepsDir + '\ffmpeg.exe') and FileExists(LocalDepsDir + '\ffprobe.exe')) or FileExists(CacheDir + '\ffmpeg.zip'));
    NeedDeno := not (FileExists(LocalDepsDir + '\deno.exe') or FileExists(CacheDir + '\deno.zip'));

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

          if NeedYtDlp and FileExists(ExpandConstant('{tmp}\yt-dlp.exe')) then
            CopyFile(ExpandConstant('{tmp}\yt-dlp.exe'), CacheDir + '\yt-dlp.exe', False);
          if NeedFfmpeg and FileExists(ExpandConstant('{tmp}\ffmpeg.zip')) then
            CopyFile(ExpandConstant('{tmp}\ffmpeg.zip'), CacheDir + '\ffmpeg.zip', False);
          if NeedDeno and FileExists(ExpandConstant('{tmp}\deno.zip')) then
            CopyFile(ExpandConstant('{tmp}\deno.zip'), CacheDir + '\deno.zip', False);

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
  BinDir, TmpDir, LocalDepsDir, CacheDir, PSCommand, FfmpegZip, DenoZip: String;
  ResultCode: Integer;
begin
  if CurStep = ssPostInstall then
  begin
    BinDir := ExpandConstant('{app}\bin');
    TmpDir := ExpandConstant('{tmp}');
    LocalDepsDir := ExpandConstant('{src}\deps');
    CacheDir := ExpandConstant('{localappdata}\YtDlpStudio\cache');
    ForceDirectories(BinDir);

    if FileExists(LocalDepsDir + '\yt-dlp.exe') then
      CopyFile(LocalDepsDir + '\yt-dlp.exe', BinDir + '\yt-dlp.exe', False)
    else if FileExists(CacheDir + '\yt-dlp.exe') then
      CopyFile(CacheDir + '\yt-dlp.exe', BinDir + '\yt-dlp.exe', False);

    if FileExists(LocalDepsDir + '\ffmpeg.exe') and FileExists(LocalDepsDir + '\ffprobe.exe') then
    begin
      CopyFile(LocalDepsDir + '\ffmpeg.exe', BinDir + '\ffmpeg.exe', False);
      CopyFile(LocalDepsDir + '\ffprobe.exe', BinDir + '\ffprobe.exe', False);
      FfmpegZip := '';
    end
    else
      FfmpegZip := CacheDir + '\ffmpeg.zip';

    if FileExists(LocalDepsDir + '\deno.exe') then
    begin
      CopyFile(LocalDepsDir + '\deno.exe', BinDir + '\deno.exe', False);
      DenoZip := '';
    end
    else
      DenoZip := CacheDir + '\deno.zip';

    if (FfmpegZip <> '') or (DenoZip <> '') then
    begin
      PSCommand := '$ErrorActionPreference = ''Stop''; Add-Type -AssemblyName System.IO.Compression.FileSystem; ';
      if FfmpegZip <> '' then
      begin
        PSCommand := PSCommand +
          '$ffOut = ''' + TmpDir + '\ffmpeg_ext''; ' +
          'if (Test-Path $ffOut) { Remove-Item -Recurse -Force $ffOut }; ' +
          '[System.IO.Compression.ZipFile]::ExtractToDirectory(''' + FfmpegZip + ''', $ffOut); ' +
          'Get-ChildItem -Path $ffOut -Recurse -Include ffmpeg.exe,ffprobe.exe | Copy-Item -Destination ''' + BinDir + ''' -Force; ';
      end;
      if DenoZip <> '' then
      begin
        PSCommand := PSCommand +
          '$denoOut = ''' + TmpDir + '\deno_ext''; ' +
          'if (Test-Path $denoOut) { Remove-Item -Recurse -Force $denoOut }; ' +
          '[System.IO.Compression.ZipFile]::ExtractToDirectory(''' + DenoZip + ''', $denoOut); ' +
          'Get-ChildItem -Path $denoOut -Recurse -Include deno.exe | Copy-Item -Destination ''' + BinDir + ''' -Force; ';
      end;

      if not Exec('powershell.exe', '-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command "' + PSCommand + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) or (ResultCode <> 0) then
      begin
        MsgBox('Failed to extract FFmpeg/Deno archives into ' + BinDir + ' (exit code ' + IntToStr(ResultCode) + ').', mbError, MB_OK);
      end;
    end;
  end;
end;
