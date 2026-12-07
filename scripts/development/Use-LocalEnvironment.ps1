$ErrorActionPreference = 'Stop'
$repositoryRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$dotnetDirectory = 'C:\Program Files\dotnet'
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue) -and (Test-Path "$dotnetDirectory/dotnet.exe")) {
    $env:PATH = "$dotnetDirectory;$env:PATH"
}
$env:DOTNET_CLI_HOME = Join-Path $repositoryRoot '.cache/dotnet'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:PLAYWRIGHT_BROWSERS_PATH = Join-Path $repositoryRoot '.cache/playwright'
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ASPNETCORE_URLS = 'http://127.0.0.1:5080'
$environmentFile = Join-Path $repositoryRoot '.env'
if (-not (Test-Path -LiteralPath $environmentFile)) { throw 'Run scripts/development/Initialize-Local.ps1 first.' }
foreach ($line in Get-Content -LiteralPath $environmentFile) {
    if ($line -match '^(MSSQL_SA_PASSWORD|BEBIN_APP_PASSWORD)=(.+)$') {
        [Environment]::SetEnvironmentVariable($Matches[1], $Matches[2], 'Process')
    }
}
$env:ConnectionStrings__SqlServer = "Server=127.0.0.1,14333;Database=BebinEnterprise;User Id=bebin_app;Password=$env:BEBIN_APP_PASSWORD;Encrypt=True;TrustServerCertificate=True;Connect Timeout=5"
