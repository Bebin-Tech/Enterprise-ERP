param([Parameter(Mandatory)][string]$Email, [Parameter(Mandatory)][securestring]$Password)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Use-LocalEnvironment.ps1"
Push-Location $repositoryRoot
try {
    $env:BEBIN_BOOTSTRAP_PASSWORD = [System.Net.NetworkCredential]::new('', $Password).Password
    dotnet run --project src/backend/BebinEnterprise.API --no-launch-profile -- --bootstrap-admin $Email
    if ($LASTEXITCODE -ne 0) { throw 'Platform bootstrap failed. Check safe server output.' }
} finally { Remove-Item Env:BEBIN_BOOTSTRAP_PASSWORD -ErrorAction SilentlyContinue; Pop-Location }
