using WarehouseNav.Domain.Entities;
using WarehouseNav.Domain.ValueObjects;

namespace WarehouseNav.Domain.Tests;

public class StorageBinMultiSlotTests
{
    private static Rack CreateRack(Guid? id = null, int bayCount = 4, int levelCount = 3) =>
        new(id ?? Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "A02", 10, 10, 2.5, 5.0, 0, bayCount, levelCount);

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    [InlineData(1, 0)]
    [InlineData(1, -2)]
    public void Constructor_InvalidSpan_ThrowsArgumentOutOfRangeException(int baySpan, int levelSpan)
    {
        var loc = LocationCode.Create("A02", 1, 1);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new StorageBin(Guid.NewGuid(), Guid.NewGuid(), loc, isActive: true, baySpan: baySpan, levelSpan: levelSpan));
    }

    [Fact]
    public void EndNumbers_ComputedCorrectlyFromSpans()
    {
        var bin = new StorageBin(Guid.NewGuid(), Guid.NewGuid(), LocationCode.Create("A02", 2, 1), true, baySpan: 2, levelSpan: 3);

        Assert.Equal(3, bin.EndBayNumber);
        Assert.Equal(3, bin.EndLevelNumber);
    }

    [Fact]
    public void FitsWithin_ValidAndExceedingBounds_ReturnsExpectedResult()
    {
        var rack = CreateRack(bayCount: 4, levelCount: 3);

        var fitsExact = new StorageBin(Guid.NewGuid(), rack.Id, LocationCode.Create("A02", 3, 2), true, baySpan: 2, levelSpan: 2);
        var exceedsBay = new StorageBin(Guid.NewGuid(), rack.Id, LocationCode.Create("A02", 4, 1), true, baySpan: 2, levelSpan: 1);
        var exceedsLevel = new StorageBin(Guid.NewGuid(), rack.Id, LocationCode.Create("A02", 1, 2), true, baySpan: 1, levelSpan: 3);

        Assert.True(fitsExact.FitsWithin(rack));
        Assert.False(exceedsBay.FitsWithin(rack));
        Assert.False(exceedsLevel.FitsWithin(rack));
    }

    [Fact]
    public void OverlapsWith_PartialOverlap_ReturnsTrue()
    {
        var rackId = Guid.NewGuid();
        var a = new StorageBin(Guid.NewGuid(), rackId, LocationCode.Create("A02", 1, 1), true, baySpan: 2, levelSpan: 2); // B01..B02, L1..L2
        var b = new StorageBin(Guid.NewGuid(), rackId, LocationCode.Create("A02", 2, 2), true, baySpan: 2, levelSpan: 2); // B02..B03, L2..L3

        Assert.True(a.OverlapsWith(b));
        Assert.True(b.OverlapsWith(a));
    }

    [Fact]
    public void OverlapsWith_FullOverlap_ReturnsTrue()
    {
        var rackId = Guid.NewGuid();
        var outer = new StorageBin(Guid.NewGuid(), rackId, LocationCode.Create("A02", 1, 1), true, baySpan: 3, levelSpan: 3);
        var inner = new StorageBin(Guid.NewGuid(), rackId, LocationCode.Create("A02", 2, 2), true, baySpan: 1, levelSpan: 1);

        Assert.True(outer.OverlapsWith(inner));
        Assert.True(inner.OverlapsWith(outer));
    }

    [Fact]
    public void OverlapsWith_AdjacentWithoutOverlap_ReturnsFalse()
    {
        var rackId = Guid.NewGuid();
        var baseBin = new StorageBin(Guid.NewGuid(), rackId, LocationCode.Create("A02", 1, 1), true, baySpan: 2, levelSpan: 1); // B01..B02, L1
        var nextBay = new StorageBin(Guid.NewGuid(), rackId, LocationCode.Create("A02", 3, 1), true, baySpan: 1, levelSpan: 1); // B03, L1
        var nextLevel = new StorageBin(Guid.NewGuid(), rackId, LocationCode.Create("A02", 1, 2), true, baySpan: 2, levelSpan: 1); // B01..B02, L2

        Assert.False(baseBin.OverlapsWith(nextBay));
        Assert.False(baseBin.OverlapsWith(nextLevel));
    }

    [Fact]
    public void OverlapsWith_DifferentRack_ReturnsFalse()
    {
        var a = new StorageBin(Guid.NewGuid(), Guid.NewGuid(), LocationCode.Create("A02", 1, 1), true, baySpan: 2, levelSpan: 2);
        var b = new StorageBin(Guid.NewGuid(), Guid.NewGuid(), LocationCode.Create("A03", 1, 1), true, baySpan: 2, levelSpan: 2);

        Assert.False(a.OverlapsWith(b));
    }

    [Theory]
    [InlineData(1, 1, 1, 1, "A02-B01-L1")]
    [InlineData(1, 1, 2, 1, "A02-B01..B02-L1")]
    [InlineData(2, 1, 1, 2, "A02-B02-L1..L2")]
    [InlineData(1, 1, 2, 2, "A02-B01..B02-L1..L2")]
    public void FormatDisplayLocation_ReturnsExpectedFormat(int bay, int level, int baySpan, int levelSpan, string expected)
    {
        var bin = new StorageBin(Guid.NewGuid(), Guid.NewGuid(), LocationCode.Create("A02", bay, level), true, baySpan, levelSpan);

        Assert.Equal(expected, bin.FormatDisplayLocation());
    }
}

