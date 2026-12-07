using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using BebinEnterprise.Application.Contracts;
using Microsoft.IdentityModel.Tokens;

namespace BebinEnterprise.Infrastructure.Identity;

public sealed class TokenIssuer : IDisposable
{
    private readonly RSA rsa;
    public RsaSecurityKey Key { get; }
    private readonly AuthOptions options;
    public string DummyPasswordHash { get; } = new Microsoft.AspNetCore.Identity.PasswordHasher<EnterpriseUser>().HashPassword(new EnterpriseUser(), RandomToken());
    public TokenIssuer(AuthOptions options)
    {
        this.options = options;
        rsa = RSA.Create(); rsa.ImportFromPem(File.ReadAllText(options.SigningKeyPath));
        if (rsa.KeySize < 3072) throw new InvalidOperationException("JWT signing key must be at least RSA-3072.");
        Key = new RsaSecurityKey(rsa) { KeyId = Hash(Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo()))[..16] };
    }
    public AuthResponse Issue(EnterpriseUser user, SessionFamily family, CompanyMembership? membership)
    {
        var now = DateTimeOffset.UtcNow;
        var expires = now.AddMinutes(5);
        var claims = new List<Claim> { new("sub", user.Id.ToString()), new("sid", family.Id.ToString()), new("jti", Guid.NewGuid().ToString()), new("sv", family.StampHash) };
        if (membership is not null) { claims.Add(new("company", membership.CompanyId.ToString())); claims.Add(new("membership", membership.Id.ToString())); claims.Add(new("av", membership.AuthorizationVersion.ToString(System.Globalization.CultureInfo.InvariantCulture))); }
        var token = new JwtSecurityToken(options.Issuer, family.Audience, claims, now.UtcDateTime, expires.UtcDateTime, new SigningCredentials(Key, SecurityAlgorithms.RsaSha256));
        return new AuthResponse(new JwtSecurityTokenHandler().WriteToken(token), expires, family.Audience, membership?.CompanyId);
    }
    public static string RandomToken() => Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(48));
    public static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    public void Dispose() => rsa.Dispose();
}
