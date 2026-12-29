namespace WarehouseNav.Shared.Enums;

public enum VehicleMode
{
    Picker,
    Forklift,
    ReachTruck
}

public enum UserRole
{
    Admin,
    Supervisor,
    Operator
}

public enum TurnDirection
{
    Straight,
    Left,
    Right,
    UTurn,
    Arrive
}

public enum ObstacleStatus
{
    Active,
    Resolved
}

public enum NodeType
{
    Aisle,
    Intersection,
    RackAccess,
    Staging,
    QrCheckpoint
}