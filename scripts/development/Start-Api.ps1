$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Use-LocalEnvironment.ps1"
Push-Location $repositoryRoot
try { dotnet run --project src/backend/BebinEnterprise.API --no-launch-profile } finally { Pop-Location }
