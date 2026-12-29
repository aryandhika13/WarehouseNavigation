using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using WarehouseNav.Application.Common.Behaviors;
using WarehouseNav.Application.Routing;

namespace WarehouseNav.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(assembly));
        services.AddValidatorsFromAssembly(assembly);
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

        services.AddSingleton<IAStarPathfinder, AStarPathfinder>();
        services.AddSingleton<IMultiStopRouteOptimizer, MultiStopRouteOptimizer>();
        services.AddSingleton<ITurnInstructionGenerator, TurnInstructionGenerator>();
        services.AddSingleton<IMapMatchingService, MapMatchingService>();

        return services;
    }
}