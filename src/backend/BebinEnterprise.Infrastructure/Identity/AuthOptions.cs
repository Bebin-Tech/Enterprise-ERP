namespace BebinEnterprise.Infrastructure.Identity;

public sealed class AuthOptions
{
    public required string SigningKeyPath { get; init; }
    public required string CertificatePath { get; init; }
    public required string CertificatePassword { get; init; }
    public required string DataProtectionPath { get; init; }
    public required string PublicOrigin { get; init; }
    public required string[] AllowedOrigins { get; init; }
    public string Issuer { get; init; } = "bebin-enterprise";
    public string SmtpHost { get; init; } = "127.0.0.1";
    public int SmtpPort { get; init; } = 11025;
    public string? SmtpUser { get; init; }
    public string? SmtpPassword { get; init; }
    public bool SmtpTls { get; init; } = true;
    public string FromEmail { get; init; } = "no-reply@bebin.example";
}
