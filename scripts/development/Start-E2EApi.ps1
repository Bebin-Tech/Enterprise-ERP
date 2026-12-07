$ErrorActionPreference = 'Stop'
$databaseName = 'BebinEnterprise_E2E_' + [Guid]::NewGuid().ToString('N')
& "$PSScriptRoot/Initialize-Local.ps1" -DatabaseName $databaseName
. "$PSScriptRoot/Use-LocalEnvironment.ps1"
$directory = Join-Path $repositoryRoot '.cache/e2e'
New-Item -ItemType Directory -Path $directory -Force | Out-Null
$password = 'Ee4!' + [Convert]::ToHexString([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
$email = 'operator@browser-fixture.example'
@{ databaseName = $databaseName; email = $email; password = $password } | ConvertTo-Json | Set-Content (Join-Path $directory 'current.json')
$env:BEBIN_BOOTSTRAP_PASSWORD = $password
$env:RateLimiting__AuthPermitLimit = '500'
$env:RateLimiting__PublicPermitLimit = '1000'
Push-Location $repositoryRoot
try {
    dotnet run --project src/backend/BebinEnterprise.API --no-launch-profile --no-build -- --bootstrap-admin $email
    if ($LASTEXITCODE -ne 0) { throw 'E2E platform bootstrap failed.' }
    Remove-Item Env:BEBIN_BOOTSTRAP_PASSWORD
    $env:ASPNETCORE_CONTENTROOT = Join-Path $repositoryRoot 'src/backend/BebinEnterprise.API'
    $instanceId = [Guid]::NewGuid().ToString('N')
    $env:BEBIN_E2E_INSTANCE = $instanceId
    $processOptions = @{
        FilePath = (Get-Command dotnet).Source
        ArgumentList = @('src/backend/BebinEnterprise.API/bin/Debug/net11.0/BebinEnterprise.API.dll')
        WorkingDirectory = $repositoryRoot
        PassThru = $true
        RedirectStandardOutput = (Join-Path $directory 'api.log')
        RedirectStandardError = (Join-Path $directory 'api-error.log')
    }
    if ($IsWindows) { $processOptions.WindowStyle = 'Hidden' }
    $apiProcess = Start-Process @processOptions
    @{ databaseName = $databaseName; email = $email; password = $password; processId = $apiProcess.Id; processStartTicks = $apiProcess.StartTime.ToUniversalTime().Ticks; instanceId = $instanceId } | ConvertTo-Json | Set-Content (Join-Path $directory 'current.json')
    $apiProcess.WaitForExit()
} finally { Remove-Item Env:BEBIN_BOOTSTRAP_PASSWORD -ErrorAction SilentlyContinue; Pop-Location }
