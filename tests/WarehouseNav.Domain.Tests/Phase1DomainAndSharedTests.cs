using WarehouseNav.Domain.ValueObjects;
using WarehouseNav.Shared.DTOs;
using WarehouseNav.Shared.Enums;
using WarehouseNav.Shared.Geometry;
using WarehouseNav.Shared.Validation;

namespace WarehouseNav.Domain.Tests;

public sealed class Phase1DomainAndSharedTests
{
    [Fact]
    public void LocationCode_Parse_ValidInput_ExtractsComponents()
    {
        var code = LocationCode.Parse("a02-b03-l3");

        Assert.Equal("A02-B03-L3", code.Value);
        Assert.Equal("A02", code.RackCode);
        Assert.Equal(3, code.BayNumber);
        Assert.Equal(3, code.LevelNumber);
    }

    [Theory]
    [InlineData("")]
    [InlineData("A02-B3-L1")]
    [InlineData("A02-B00-L1")]
    [InlineData("INVALID")]
    public void LocationCode_TryParse_InvalidInput_ReturnsFalse(string raw)
    {
        Assert.False(LocationCode.TryParse(raw, out _));
    }

    [Fact]
    public void Coordinate2D_DistanceTo_ReturnsEuclideanDistance()
    {
        var p1 = new Coordinate2D(0, 0);
        var p2 = new Coordinate2D(3, 4);

        Assert.Equal(5.0, p1.DistanceTo(p2), precision: 6);
    }

    [Fact]
    public void GridGeometryHelper_SnapToGrid_RoundsToNearestGridPoint()
    {
        var (x, y) = GridGeometryHelper.SnapToGrid(3.4, 5.6, 1.0);

        Assert.Equal(3.0, x);
        Assert.Equal(6.0, y);
    }

    [Fact]
    public void GraphConnectivityValidator_ValidGraph_ReturnsValid()
    {
        var n1 = new NavNodeDto(Guid.NewGuid(), 0, 0, NodeType.Staging, "Start", "QR-1", true);
        var n2 = new NavNodeDto(Guid.NewGuid(), 5, 0, NodeType.RackAccess, "Access", null, true);
        var e1 = new NavEdgeDto(Guid.NewGuid(), n1.Id, n2.Id, 5.0, false, 3.0, 1.0, "A1", false);
        var r1 = new RackDto(Guid.NewGuid(), Guid.NewGuid(), n2.Id, "A01", 5, 2, 2, 4, 0, 3, 3);

        var result = GraphConnectivityValidator.Validate([n1, n2], [e1], [r1]);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void GraphConnectivityValidator_OrphanNodeAndInvalidRack_ReturnsErrors()
    {
        var n1 = new NavNodeDto(Guid.NewGuid(), 0, 0, NodeType.Aisle, "N1", null, true);
        var n2 = new NavNodeDto(Guid.NewGuid(), 5, 0, NodeType.Aisle, "N2", null, true);
        var orphan = new NavNodeDto(Guid.NewGuid(), 10, 10, NodeType.Aisle, "Orphan", null, true);

        var e1 = new NavEdgeDto(Guid.NewGuid(), n1.Id, n2.Id, 5.0, false, 3.0, 1.0, "A1", false);
        var badRack = new RackDto(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "R99", 1, 1, 2, 2, 0, 2, 2);

        var result = GraphConnectivityValidator.Validate([n1, n2, orphan], [e1], [badRack]);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("Orphan node", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Errors, e => e.Contains("AccessNodeId", StringComparison.OrdinalIgnoreCase));
    }
}