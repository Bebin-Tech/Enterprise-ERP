$ErrorActionPreference = 'Stop'
$npmExecutable = if (Get-Command npm.cmd -ErrorAction SilentlyContinue) { 'npm.cmd' } else { 'npm' }
. "$PSScriptRoot/Use-LocalEnvironment.ps1"
Push-Location $repositoryRoot
try {
    dotnet restore BebinEnterprise.slnx --locked-mode
    if ($LASTEXITCODE -ne 0) { throw 'Locked restore failed.' }
    dotnet build BebinEnterprise.slnx --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'Backend build failed.' }
    dotnet test BebinEnterprise.slnx --no-build
    if ($LASTEXITCODE -ne 0) { throw 'Backend tests failed.' }
    Push-Location src/frontend
    try {
        & $npmExecutable ci --no-fund
        if ($LASTEXITCODE -ne 0) { throw 'Frontend restore failed.' }
        foreach ($check in @('lint', 'build', 'test', 'test:e2e')) {
            & $npmExecutable run $check
            if ($LASTEXITCODE -ne 0) { throw "Frontend $check failed." }
        }
    } finally { Pop-Location }
} finally { Pop-Location }
