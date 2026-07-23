$ProjectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$OutputDir = Join-Path $ProjectRoot "publish"

Write-Host "Publishing TcpForwarder..." -ForegroundColor Green

dotnet publish "$ProjectRoot/TcpForwarder.csproj" `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:DebugType=embedded `
    -o "$OutputDir"

if ($LASTEXITCODE -eq 0) {
    Write-Host "`nPublish successful!" -ForegroundColor Green
    Write-Host "Output: $OutputDir/TcpForwarder.exe" -ForegroundColor Cyan
    Write-Host "`nFile size: $((Get-Item "$OutputDir/TcpForwarder.exe").Length / 1MB) MB" -ForegroundColor Cyan
} else {
    Write-Host "`nPublish failed!" -ForegroundColor Red
    exit 1
}
