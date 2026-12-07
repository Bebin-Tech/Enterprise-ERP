using BebinEnterprise.Application.Abstractions;
using BebinEnterprise.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using BebinEnterprise.Infrastructure.Identity;
using BebinEnterprise.Infrastructure.Tenancy;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using System.Security.Cryptography.X509Certificates;

namespace BebinEnterprise.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddScoped<TenantContext>();
        services.AddScoped<TenantConnectionInterceptor>();
        services.AddDbContext<EnterpriseDbContext>((provider, options) => options.UseSqlServer(connectionString,
            sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "system")).AddInterceptors(provider.GetRequiredService<TenantConnectionInterceptor>()));
        services.AddScoped<IDatabaseReadiness, DatabaseReadiness>();
        return services;
    }
    public static IServiceCollection AddIdentityInfrastructure(this IServiceCollection services, string connection, AuthOptions options)
    {
        services.AddSingleton(options);
        services.AddDbContext<ControlDbContext>(builder => builder.UseSqlServer(connection, sql => sql.MigrationsHistoryTable("__ControlMigrationsHistory", "control")));
        services.AddIdentityCore<EnterpriseUser>(identity =>
        {
            identity.User.RequireUniqueEmail = true;
            identity.Password.RequiredLength = 12;
            identity.Password.RequireDigit = true; identity.Password.RequireUppercase = true; identity.Password.RequireLowercase = true; identity.Password.RequireNonAlphanumeric = true;
            identity.Lockout.MaxFailedAccessAttempts = 5; identity.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            identity.SignIn.RequireConfirmedEmail = true;
        }).AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<ControlDbContext>().AddSignInManager().AddDefaultTokenProviders();
        services.Configure<DataProtectionTokenProviderOptions>(tokens => tokens.TokenLifespan = TimeSpan.FromHours(1));
        Directory.CreateDirectory(options.DataProtectionPath);
        var certificate = X509CertificateLoader.LoadPkcs12FromFile(options.CertificatePath, options.CertificatePassword);
        services.AddDataProtection().SetApplicationName("BebinEnterprise").PersistKeysToFileSystem(new DirectoryInfo(options.DataProtectionPath)).ProtectKeysWithCertificate(certificate);
        services.AddScoped<AuthService>(); services.AddScoped<EmailQueue>(); services.AddScoped<PermissionService>();
        services.AddHostedService<EmailDispatcher>();
        return services;
    }
}
