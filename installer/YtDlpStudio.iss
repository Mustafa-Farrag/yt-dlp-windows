#define MyAppName "YtDlpStudio"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "YtDlpStudio"
#define MyAppExeName "YtDlpStudio.App.exe"
#define PublishDir "..\artifacts\publish\win-x64"
#define DepsDir "..\artifacts\deps-extracted"

; Two variants built from this one script (see scripts\build-installer.ps1):
;   ISCC YtDlpStudio.iss                 -> online installer  (downloads yt-dlp/ffmpeg/deno at install time)
;   ISCC /DOFFLINE YtDlpStudio.iss        -> offline installer (bundles them, built from the dependencies\ folder)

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
#ifdef OFFLINE
OutputBaseFilename=YtDlpStudio-Setup-Offline
#else
OutputBaseFilename=YtDlpStudio-Setup-Online
#endif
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
#ifdef OFFLINE
; yt-dlp.exe, ffmpeg.exe, ffprobe.exe and deno.exe, staged by scripts\build-installer.ps1 from the
; dependencies\ folder (yt-dlp.exe as-is, ffmpeg.zip and deno.zip extracted). Baked straight into the
; installer via Inno's own [Files] mechanism (and its LZMA2 compression), so this variant needs no
; internet access and no separate folder at install time.
Source: "{#DepsDir}\*"; DestDir: "{app}\bin"; Flags: ignoreversion
#endif

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}\bin"

#ifndef OFFLINE
[Code]
var
  DownloadPage: TDownloadWizardPage;
  NeedFfmpeg, NeedDeno: Boolean;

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

{ Verifies {tmp}\yt-dlp.exe against the "<sha256>  <filename>" lines in the SHA2-256SUMS file
  downloaded alongside it. Requires Inno Setup 6.3+ for GetSHA256OfFile. }
function VerifyYtDlpChecksum(const ExePath, SumsPath: String): Boolean;
var
  SumsLines: TArrayOfString;
  I, SpacePos: Integer;
  Line, ExpectedHash, FileNamePart: String;
begin
  Result := False;
  if not (FileExists(ExePath) and FileExists(SumsPath)) then
    Exit;
  if not LoadStringsFromFile(SumsPath, SumsLines) then
    Exit;

  ExpectedHash := '';
  for I := 0 to GetArrayLength(SumsLines) - 1 do
  begin
    Line := Trim(SumsLines[I]);
    if Length(Line) = 0 then Continue;

    SpacePos := Pos(' ', Line);
    if SpacePos = 0 then Continue;

    FileNamePart := Trim(Copy(Line, SpacePos, Length(Line) - SpacePos + 1));
    if (Length(FileNamePart) > 0) and (FileNamePart[1] = '*') then
      FileNamePart := Copy(FileNamePart, 2, Length(FileNamePart) - 1);

    if CompareText(FileNamePart, 'yt-dlp.exe') = 0 then
    begin
      ExpectedHash := Copy(Line, 1, SpacePos - 1);
      Break;
    end;
  end;

  if ExpectedHash = '' then
    Exit;

  Result := CompareText(ExpectedHash, GetSHA256OfFile(ExePath)) = 0;
end;

procedure TryStoreToCache(const TmpFile, CacheDest: String);
begin
  if FileExists(TmpFile) then
    CopyFile(TmpFile, CacheDest, False);
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  CacheDir: String;
  YtDlpVerified, UserAborted: Boolean;
begin
  Result := True;
  if CurPageID <> wpReady then
    Exit;

  CacheDir := ExpandConstant('{localappdata}\YtDlpStudio\cache');
  ForceDirectories(CacheDir);

  { yt-dlp's extractors break against YouTube frequently, so always try to fetch the current
    build rather than reusing whatever was cached by a previous install; only fall back to the
    cache if a fresh download or its checksum verification fails. ffmpeg/deno change far less
    often, so those keep the original "skip if already cached" behavior. }
  NeedFfmpeg := not FileExists(CacheDir + '\ffmpeg.zip');
  NeedDeno := not FileExists(CacheDir + '\deno.zip');

  UserAborted := False;
  DownloadPage.Show;
  try
    try
      DownloadPage.Clear;
      DownloadPage.Add('https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe', 'yt-dlp.exe', '');
      DownloadPage.Add('https://github.com/yt-dlp/yt-dlp/releases/latest/download/SHA2-256SUMS', 'SHA2-256SUMS', '');
      if NeedFfmpeg then
        DownloadPage.Add('https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip', 'ffmpeg.zip', '');
      if NeedDeno then
        DownloadPage.Add('https://github.com/denoland/deno/releases/latest/download/deno-x86_64-pc-windows-msvc.zip', 'deno.zip', '');

      DownloadPage.Download;
    except
      { A file later in the batch can fail after earlier ones already finished writing to {tmp};
        handle whatever actually landed below instead of assuming the whole batch failed. }
      if DownloadPage.AbortedByUser then
        UserAborted := True;
    end;
  finally
    DownloadPage.Hide;
  end;

  if UserAborted then
  begin
    MsgBox('Dependency download was canceled by the user.', mbError, MB_OK);
    Result := False;
    Exit;
  end;

  YtDlpVerified := False;
  if FileExists(ExpandConstant('{tmp}\yt-dlp.exe')) and FileExists(ExpandConstant('{tmp}\SHA2-256SUMS')) then
  begin
    if VerifyYtDlpChecksum(ExpandConstant('{tmp}\yt-dlp.exe'), ExpandConstant('{tmp}\SHA2-256SUMS')) then
    begin
      CopyFile(ExpandConstant('{tmp}\yt-dlp.exe'), CacheDir + '\yt-dlp.exe', False);
      YtDlpVerified := True;
    end
    else
      MsgBox('The downloaded yt-dlp.exe failed checksum verification against the official SHA2-256SUMS and was discarded.', mbError, MB_OK);
  end;

  if not YtDlpVerified and not FileExists(CacheDir + '\yt-dlp.exe') then
  begin
    MsgBox('Could not obtain a verified copy of yt-dlp.exe (no internet connection, or checksum verification failed), and no previously cached copy is available. Setup cannot continue.', mbCriticalError, MB_OK);
    Result := False;
    Exit;
  end
  else if not YtDlpVerified then
    MsgBox('Could not refresh yt-dlp.exe from the internet; continuing with a previously downloaded copy, which may be out of date.', mbInformation, MB_OK);

  TryStoreToCache(ExpandConstant('{tmp}\ffmpeg.zip'), CacheDir + '\ffmpeg.zip');
  TryStoreToCache(ExpandConstant('{tmp}\deno.zip'), CacheDir + '\deno.zip');

  if (not FileExists(CacheDir + '\ffmpeg.zip')) or (not FileExists(CacheDir + '\deno.zip')) then
  begin
    MsgBox('FFmpeg or Deno could not be downloaded and no cached copy is available. Setup cannot continue.', mbCriticalError, MB_OK);
    Result := False;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  BinDir, TmpDir, CacheDir, PSCommand: String;
  ResultCode: Integer;
begin
  if CurStep = ssPostInstall then
  begin
    BinDir := ExpandConstant('{app}\bin');
    TmpDir := ExpandConstant('{tmp}');
    CacheDir := ExpandConstant('{localappdata}\YtDlpStudio\cache');
    ForceDirectories(BinDir);

    if FileExists(CacheDir + '\yt-dlp.exe') then
      CopyFile(CacheDir + '\yt-dlp.exe', BinDir + '\yt-dlp.exe', False);

    PSCommand := '$ErrorActionPreference = ''Stop''; Add-Type -AssemblyName System.IO.Compression.FileSystem; ' +
      '$ffOut = ''' + TmpDir + '\ffmpeg_ext''; ' +
      'if (Test-Path $ffOut) { Remove-Item -Recurse -Force $ffOut }; ' +
      '[System.IO.Compression.ZipFile]::ExtractToDirectory(''' + CacheDir + '\ffmpeg.zip'', $ffOut); ' +
      'Get-ChildItem -Path $ffOut -Recurse -Include ffmpeg.exe,ffprobe.exe | Copy-Item -Destination ''' + BinDir + ''' -Force; ' +
      '$denoOut = ''' + TmpDir + '\deno_ext''; ' +
      'if (Test-Path $denoOut) { Remove-Item -Recurse -Force $denoOut }; ' +
      '[System.IO.Compression.ZipFile]::ExtractToDirectory(''' + CacheDir + '\deno.zip'', $denoOut); ' +
      'Get-ChildItem -Path $denoOut -Recurse -Include deno.exe | Copy-Item -Destination ''' + BinDir + ''' -Force; ';

    if not Exec('powershell.exe', '-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command "' + PSCommand + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) or (ResultCode <> 0) then
    begin
      MsgBox('Failed to extract FFmpeg/Deno archives into ' + BinDir + ' (exit code ' + IntToStr(ResultCode) + ').', mbError, MB_OK);
    end;
  end;
end;
#endif
