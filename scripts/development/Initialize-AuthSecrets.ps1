$ErrorActionPreference = 'Stop'
$repositoryRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$environmentPath = Join-Path $repositoryRoot '.env'
if (-not (Test-Path $environmentPath)) { throw 'Initialize the local environment first.' }
$lines = @(Get-Content -LiteralPath $environmentPath)
foreach ($setting in @('BEBIN_CONTROL_PASSWORD','BEBIN_CERT_PASSWORD')) {
    if (-not ($lines | Where-Object { $_.StartsWith("$setting=") })) {
        $value = 'Cc3!' + [Convert]::ToHexString([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
        $lines += "$setting=$value"
    }
}
[System.IO.File]::WriteAllLines($environmentPath, $lines)
$certificatePassword = (($lines | Where-Object { $_.StartsWith('BEBIN_CERT_PASSWORD=') }) -split '=',2)[1]
$certificateDirectory = Join-Path $repositoryRoot '.cache/devcert'
$authDirectory = Join-Path $repositoryRoot '.cache/auth'
New-Item -ItemType Directory -Force -Path $certificateDirectory,$authDirectory,(Join-Path $repositoryRoot '.cache/data-protection') | Out-Null
if (-not (Test-Path (Join-Path $certificateDirectory 'localhost.pfx'))) {
    $rsa = [System.Security.Cryptography.RSA]::Create(3072)
    try {
        $request = [System.Security.Cryptography.X509Certificates.CertificateRequest]::new('CN=BEBIN local development', $rsa, [System.Security.Cryptography.HashAlgorithmName]::SHA256, [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $san = [System.Security.Cryptography.X509Certificates.SubjectAlternativeNameBuilder]::new()
        $san.AddDnsName('localhost'); $san.AddIpAddress([System.Net.IPAddress]::Parse('127.0.0.1'))
        $request.CertificateExtensions.Add($san.Build())
        $certificate = $request.CreateSelfSigned([DateTimeOffset]::UtcNow.AddDays(-1),[DateTimeOffset]::UtcNow.AddMonths(6))
        [System.IO.File]::WriteAllBytes((Join-Path $certificateDirectory 'localhost.pfx'), $certificate.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Pfx,$certificatePassword))
        [System.IO.File]::WriteAllText((Join-Path $certificateDirectory 'localhost.pem'), $certificate.ExportCertificatePem())
        [System.IO.File]::WriteAllText((Join-Path $certificateDirectory 'localhost-key.pem'), $rsa.ExportPkcs8PrivateKeyPem())
    } finally { $rsa.Dispose() }
}
if (-not (Test-Path (Join-Path $authDirectory 'jwt-private.pem'))) {
    $signingKey = [System.Security.Cryptography.RSA]::Create(3072)
    try { [System.IO.File]::WriteAllText((Join-Path $authDirectory 'jwt-private.pem'),$signingKey.ExportPkcs8PrivateKeyPem()) } finally { $signingKey.Dispose() }
}
Write-Output 'Local signing/certificate material is generated under ignored .cache; no secret values printed.'
