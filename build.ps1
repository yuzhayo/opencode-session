$ErrorActionPreference = 'Stop'

$projectPath = Join-Path $PSScriptRoot 'opencode-session-launcher.csproj'
$outputPath = Join-Path $PSScriptRoot 'dist'

dotnet publish $projectPath `
    --configuration Release `
    --output $outputPath `
    --nologo

if ($LASTEXITCODE -ne 0) {
    throw "opencode session launcher publish failed with exit code $LASTEXITCODE."
}

Write-Host "Built: $(Join-Path $outputPath 'opencode-session.exe')"
