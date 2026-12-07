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
        if ($apiProcess.ProcessName -ne 'dotnet' -or $apiProcess.StartTime.ToUniversalTime().Ticks -ne $state.processStartTicks) { throw 'Refusing to stop a process not owned by this browser fixture.' }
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
