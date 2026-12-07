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
    if ($line -match '^(MSSQL_SA_PASSWORD|BEBIN_APP_PASSWORD|BEBIN_CONTROL_PASSWORD|BEBIN_CERT_PASSWORD|BEBIN_PROXY_NETWORK)=(.+)$') {
        [Environment]::SetEnvironmentVariable($Matches[1], $Matches[2], 'Process')
    }
}
$localDatabase = if ($env:BEBIN_DATABASE) { $env:BEBIN_DATABASE } else { 'BebinEnterprise' }
if ($localDatabase -notmatch '^(BebinEnterprise|BebinEnterprise_E2E_[a-f0-9]{32})$') { throw 'Unsupported local database name.' }
$env:ConnectionStrings__SqlServer = "Server=127.0.0.1,14333;Database=$localDatabase;User Id=bebin_app;Password=$env:BEBIN_APP_PASSWORD;Encrypt=True;TrustServerCertificate=True;Connect Timeout=5"
$env:ConnectionStrings__Control = "Server=127.0.0.1,14333;Database=$localDatabase;User Id=bebin_control;Password=$env:BEBIN_CONTROL_PASSWORD;Encrypt=True;TrustServerCertificate=True;Connect Timeout=5"
$env:Auth__SigningKeyPath = Join-Path $repositoryRoot '.cache/auth/jwt-private.pem'
$env:Auth__CertificatePath = Join-Path $repositoryRoot '.cache/devcert/localhost.pfx'
$env:Auth__CertificatePassword = $env:BEBIN_CERT_PASSWORD
$env:Auth__DataProtectionPath = Join-Path $repositoryRoot '.cache/data-protection'
$env:Auth__PublicOrigin = 'https://127.0.0.1:5173'
$env:Auth__AllowedOrigins__0 = 'https://127.0.0.1:5173'
$env:Auth__AllowedOrigins__1 = 'https://127.0.0.1:8443'
$env:Auth__SmtpHost = '127.0.0.1'
$env:Auth__SmtpPort = '11025'
$env:Auth__SmtpTls = 'false'
$env:Auth__TrustedProxyNetwork = $env:BEBIN_PROXY_NETWORK
