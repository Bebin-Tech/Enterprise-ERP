using BebinEnterprise.Application.Abstractions;
using BebinEnterprise.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BebinEnterprise.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<EnterpriseDbContext>(options => options.UseSqlServer(connectionString,
            sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "system").EnableRetryOnFailure(3)));
        services.AddScoped<IDatabaseReadiness, DatabaseReadiness>();
        return services;
    }
}
