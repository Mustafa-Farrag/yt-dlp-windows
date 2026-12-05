$ErrorActionPreference = "Stop"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

Write-Host "1. Running Core unit tests..."
dotnet test tests\YtDlpStudio.Core.Tests\YtDlpStudio.Core.Tests.csproj -c Release

Write-Host "2. Publishing unpackaged self-contained WinUI 3 app..."
$publishDir = "artifacts\publish\win-x64"
if (Test-Path $publishDir) { Remove-Item -Recurse -Force $publishDir }
dotnet publish src\YtDlpStudio.App\YtDlpStudio.App.csproj -c Release -r win-x64 --self-contained true -p:Platform=x64 -o $publishDir

$iscc = "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
if (-not (Test-Path $iscc)) {
    throw "Inno Setup 6 (ISCC.exe) not found at $iscc"
}

Write-Host "3. Compiling ONLINE installer (downloads yt-dlp/ffmpeg/deno at install time)..."
& $iscc installer\YtDlpStudio.iss
Write-Host "   -> artifacts\YtDlpStudio-Setup-Online.exe"

Write-Host "4. Staging offline dependencies from .\dependencies ..."
$depsSourceDir = "dependencies"
$depsExtractedDir = "artifacts\deps-extracted"
$haveAllDeps = (Test-Path "$depsSourceDir\yt-dlp.exe") -and
               (Test-Path "$depsSourceDir\ffmpeg.zip") -and
               (Test-Path "$depsSourceDir\deno.zip")

if (-not $haveAllDeps) {
    Write-Warning "dependencies\yt-dlp.exe, ffmpeg.zip and deno.zip must all be present to build the offline installer. Skipping it."
}
else {
    if (Test-Path $depsExtractedDir) { Remove-Item -Recurse -Force $depsExtractedDir }
    New-Item -ItemType Directory -Path $depsExtractedDir | Out-Null

    Copy-Item "$depsSourceDir\yt-dlp.exe" "$depsExtractedDir\yt-dlp.exe" -Force

    $ffmpegTmp = "artifacts\_ffmpeg_extract"
    if (Test-Path $ffmpegTmp) { Remove-Item -Recurse -Force $ffmpegTmp }
    Write-Host "   Extracting ffmpeg.zip..."
    Expand-Archive -Path "$depsSourceDir\ffmpeg.zip" -DestinationPath $ffmpegTmp -Force
    # gyan.dev's essentials build nests the binaries under a version-named folder (e.g.
    # ffmpeg-7.1-essentials_build\bin\), so search for them instead of assuming a fixed path.
    $ffmpegBins = Get-ChildItem -Path $ffmpegTmp -Recurse -Include ffmpeg.exe, ffprobe.exe
    if ($ffmpegBins.Count -lt 2) {
        throw "ffmpeg.exe/ffprobe.exe not found inside $depsSourceDir\ffmpeg.zip"
    }
    $ffmpegBins | Copy-Item -Destination $depsExtractedDir -Force
    Remove-Item -Recurse -Force $ffmpegTmp

    $denoTmp = "artifacts\_deno_extract"
    if (Test-Path $denoTmp) { Remove-Item -Recurse -Force $denoTmp }
    Write-Host "   Extracting deno.zip..."
    Expand-Archive -Path "$depsSourceDir\deno.zip" -DestinationPath $denoTmp -Force
    $denoBin = Get-ChildItem -Path $denoTmp -Recurse -Include deno.exe | Select-Object -First 1
    if (-not $denoBin) {
        throw "deno.exe not found inside $depsSourceDir\deno.zip"
    }
    Copy-Item $denoBin.FullName "$depsExtractedDir\deno.exe" -Force
    Remove-Item -Recurse -Force $denoTmp

    Write-Host "   Offline dependencies staged at $depsExtractedDir"

    Write-Host "5. Compiling OFFLINE installer (bundles yt-dlp/ffmpeg/deno, no internet needed)..."
    & $iscc /DOFFLINE installer\YtDlpStudio.iss
    Write-Host "   -> artifacts\YtDlpStudio-Setup-Offline.exe"
}

Write-Host "Done."
