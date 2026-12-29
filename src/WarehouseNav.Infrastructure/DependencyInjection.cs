using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using WarehouseNav.Application.Common.Interfaces;
using WarehouseNav.Infrastructure.Caching;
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

        // Redis 8 (resilient untuk local dev jika Redis belum jalan)
        var redisConn = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redisConn))
        {
            var options = ConfigurationOptions.Parse(redisConn);
            options.AbortOnConnectFail = false;
            options.ConnectTimeout = 1500;
            services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(options));
        }

        services.AddSingleton<IWarehouseGraphCache, InMemoryWarehouseGraphCache>();
        services.AddSingleton<IOperatorLiveStateStore, RedisOperatorLiveStateStore>();

        return services;
    }
}