using WarehouseNav.Shared.Enums;

namespace WarehouseNav.Application.Routing;

public sealed record VehicleProfile(
    double RequiredWidthMeters,
    bool EnforceOneWay,
    bool ApplyCongestionWeight,
    double AverageSpeedMetersPerSecond);

public static class VehicleRoutingProfile
{
    public static VehicleProfile GetProfile(VehicleMode mode) => mode switch
    {
        VehicleMode.Picker => new(RequiredWidthMeters: 0.6, EnforceOneWay: false, ApplyCongestionWeight: false, AverageSpeedMetersPerSecond: 1.3),
        VehicleMode.Forklift => new(RequiredWidthMeters: 2.5, EnforceOneWay: true, ApplyCongestionWeight: true, AverageSpeedMetersPerSecond: 2.5),
        VehicleMode.ReachTruck => new(RequiredWidthMeters: 2.2, EnforceOneWay: true, ApplyCongestionWeight: true, AverageSpeedMetersPerSecond: 2.0),
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "VehicleMode tidak dikenal.")
    };
}