$ErrorActionPreference = "Stop"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

Write-Host "1. Running Core unit tests..."
dotnet test tests\YtDlpStudio.Core.Tests\YtDlpStudio.Core.Tests.csproj -c Release

Write-Host "2. Publishing unpackaged self-contained WinUI 3 app..."
$publishDir = "artifacts\publish\win-x64"
if (Test-Path $publishDir) { Remove-Item -Recurse -Force $publishDir }
dotnet publish src\YtDlpStudio.App\YtDlpStudio.App.csproj -c Release -r win-x64 --self-contained true -p:Platform=x64 -o $publishDir

Write-Host "3. Compiling Inno Setup installer..."
$iscc = "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
if (-not (Test-Path $iscc)) {
    throw "Inno Setup 6 (ISCC.exe) not found at $iscc"
}
& $iscc installer\YtDlpStudio.iss

Write-Host "Done! Installer created at artifacts\YtDlpStudio-Setup.exe"
