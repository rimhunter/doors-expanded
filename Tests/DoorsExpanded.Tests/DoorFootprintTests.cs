using Xunit;

namespace DoorsExpanded.Tests;

public class DoorFootprintTests
{
    const int North = 0, East = 1, South = 2, West = 3;

    // The gate and the 2x1 blast door turned from south to north keep their 2x1 shape, as does the 3x2 blast door: the door moves to keep
    // its cells. A non-rotatable 3x1 Stretch door of an add-on, which the original turns to face its walls, changes shape from north to
    // east: the original's rule then decides its cells and the position is kept.
    [Theory]
    [InlineData(2, 1, South, North, true)]
    [InlineData(3, 2, South, North, true)]
    [InlineData(1, 1, North, East, true)]
    [InlineData(2, 2, North, West, true)]
    [InlineData(3, 1, North, East, false)]
    [InlineData(2, 1, South, West, false)]
    public void KeepsShape(int sizeX, int sizeZ, int from, int to, bool expected) =>
        Assert.Equal(expected, DoorFootprint.KeepsShape(sizeX, sizeZ, from, to));
}
