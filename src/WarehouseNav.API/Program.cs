using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using StackExchange.Redis;
using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Json.Serialization;
using WarehouseNav.API.Hubs;
using WarehouseNav.API.OpenApi;
using WarehouseNav.Application;
using WarehouseNav.Application.Common.Exceptions;
using WarehouseNav.Application.Common.Interfaces;
using WarehouseNav.Domain.Exceptions;
using WarehouseNav.Infrastructure;
using WarehouseNav.Infrastructure.Persistence;
using ValidationException = FluentValidation.ValidationException;
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddControllers()
    .AddJsonOptions(opt => opt.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
});

// CORS
var allowedOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
{
    options.AddPolicy("WarehouseCors", policy =>
    {
        if (allowedOrigins.Length > 0)
            policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
        else
            policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
    });
});

// JWT Authentication & RBAC
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Jwt:Key belum dikonfigurasi di appsettings.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/warehouse"))
                    context.Token = accessToken;

                return Task.CompletedTask;
            }
        };
    });

var signalRBuilder = builder.Services.AddSignalR()
    .AddJsonProtocol(opt => opt.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var redisConn = builder.Configuration.GetConnectionString("Redis");
var enableRedisBackplane = builder.Configuration.GetValue("Redis:EnableSignalRBackplane", false);
if (enableRedisBackplane && !string.IsNullOrWhiteSpace(redisConn))
{
    signalRBuilder.AddStackExchangeRedis(redisConn, options =>
    {
        options.Configuration.ChannelPrefix = RedisChannel.Literal("WarehouseNav");
        options.Configuration.AbortOnConnectFail = false;
    });
}

builder.Services.AddScoped<IWarehouseRealtimeNotifier, SignalRWarehouseRealtimeNotifier>();

builder.Services.AddAuthorization();

var app = builder.Build();

// Global validation error handler
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (FluentValidation.ValidationException ex)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(new
        {
            message = "Validasi gagal.",
            errors = ex.Errors.Select(e => new { e.PropertyName, e.ErrorMessage })
        });
    }
    catch (GraphValidationException ex)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(new { message = ex.Message, errors = ex.Errors });
    }
    catch (BinCapacityExceededException ex)
    {
        context.Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        await context.Response.WriteAsJsonAsync(new
        {
            message = ex.Message,
            locationCode = ex.LocationCode,
            maxCapacity = ex.MaxCapacity,
            usedCapacity = ex.UsedCapacity,
            remainingCapacity = ex.RemainingCapacity,
            requestedDelta = ex.RequestedDelta
        });
    }
    catch (RouteNotFoundException ex)
    {
        context.Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        await context.Response.WriteAsJsonAsync(new { message = ex.Message });
    }
    catch (ConcurrencyConflictException ex)
    {
        context.Response.StatusCode = StatusCodes.Status409Conflict;
        await context.Response.WriteAsJsonAsync(new { message = ex.Message });
    }
    catch (KeyNotFoundException ex)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        await context.Response.WriteAsJsonAsync(new { message = ex.Message });
    }
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(); // UI interaktif di /scalar/v1

    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<WarehouseNavDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
    await DevelopmentDataSeeder.SeedAsync(db, hasher);
}

app.UseHttpsRedirection();
app.UseCors("WarehouseCors");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<WarehouseHub>("/hubs/warehouse");
app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "WarehouseNav.API" }));

app.Run();

public partial class Program;