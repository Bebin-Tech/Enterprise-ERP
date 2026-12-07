$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Use-LocalEnvironment.ps1"
$stateFile = Join-Path $repositoryRoot '.cache/e2e/current.json'
if (-not (Test-Path -LiteralPath $stateFile)) { return }
$state = Get-Content -LiteralPath $stateFile -Raw | ConvertFrom-Json
$databaseName = $state.databaseName
if ($databaseName -notmatch '^BebinEnterprise_E2E_[a-f0-9]{32}$') { throw 'Refusing to remove a database without a valid E2E-generated name.' }
if ($state.processId) {
    $apiProcess = Get-Process -Id $state.processId -ErrorAction SilentlyContinue
    if ($apiProcess) {
        if ($IsLinux) {
            $commandParts = [System.IO.File]::ReadAllText("/proc/$($apiProcess.Id)/cmdline").Split([char]0)
            $environmentParts = [System.IO.File]::ReadAllText("/proc/$($apiProcess.Id)/environ").Split([char]0)
            $owned = $state.instanceId -match '^[a-f0-9]{32}$' -and $commandParts -contains 'src/backend/BebinEnterprise.API/bin/Debug/net11.0/BebinEnterprise.API.dll' -and $environmentParts -contains "BEBIN_E2E_INSTANCE=$($state.instanceId)" -and $environmentParts -contains "BEBIN_DATABASE=$databaseName"
        } else {
            $owned = $apiProcess.ProcessName -eq 'dotnet' -and $apiProcess.StartTime.ToUniversalTime().Ticks -eq $state.processStartTicks
        }
        if (-not $owned) { throw 'Refusing to stop a process not owned by this browser fixture.' }
        Stop-Process -Id $apiProcess.Id
        $apiProcess.WaitForExit()
    }
}
Push-Location $repositoryRoot
try {
    $env:SQLCMDPASSWORD = $env:MSSQL_SA_PASSWORD
    "IF DB_ID(N'$databaseName') IS NOT NULL BEGIN ALTER DATABASE [$databaseName] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$databaseName]; END;" | docker compose exec -T -e SQLCMDPASSWORD sqlserver /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b
    if ($LASTEXITCODE -ne 0) { throw 'E2E cleanup failed.' }
    Remove-Item -LiteralPath $stateFile
} finally { Remove-Item Env:SQLCMDPASSWORD -ErrorAction SilentlyContinue; Pop-Location }
