using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WarehouseNav.Application.Common.Interfaces;
using WarehouseNav.Infrastructure.Persistence;
using WarehouseNav.Infrastructure.Security;

namespace WarehouseNav.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection belum dikonfigurasi.");

        services.AddDbContext<WarehouseNavDbContext>(options =>
            options.UseNpgsql(connString));

        services.AddScoped<IWarehouseNavDbContext>(sp => sp.GetRequiredService<WarehouseNavDbContext>());
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();

        return services;
    }
}