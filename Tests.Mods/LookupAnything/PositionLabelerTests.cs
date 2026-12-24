using FluentAssertions;
using Microsoft.Xna.Framework;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.OwnedItems;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything;

/// <summary>Unit tests for <see cref="PositionLabeler"/>.</summary>
[TestFixture]
internal class PositionLabelerTests
{
    /*********
    ** Fields
    *********/
    /// <summary>The size of the standard farm map.</summary>
    private static readonly Point FarmSize = new(80, 65);


    /*********
    ** Unit tests
    *********/
    /// <summary>Test that a landmark is only used up to eight tiles from its closest edge. The barn covers tiles (20, 20) through (26, 23).</summary>
    [TestCase(22, 21, true, TestName = "Landmark_Inside")]
    [TestCase(27, 21, true, TestName = "Landmark_Adjacent")]
    [TestCase(27, 24, true, TestName = "Landmark_DiagonallyAdjacent")]
    [TestCase(34, 21, true, TestName = "Landmark_EightTilesRight")]
    [TestCase(35, 21, false, TestName = "Landmark_NineTilesRight")]
    [TestCase(12, 21, true, TestName = "Landmark_EightTilesLeft")]
    [TestCase(11, 21, false, TestName = "Landmark_NineTilesLeft")]
    [TestCase(22, 31, true, TestName = "Landmark_EightTilesBelow")]
    [TestCase(22, 32, false, TestName = "Landmark_NineTilesBelow")]
    [TestCase(22, 12, true, TestName = "Landmark_EightTilesAbove")]
    [TestCase(22, 11, false, TestName = "Landmark_NineTilesAbove")]
    [TestCase(34, 31, true, TestName = "Landmark_EightTilesDiagonal")]
    [TestCase(34, 32, false, TestName = "Landmark_EightTilesRightButNineBelow")]
    public void GetLabel_LandmarkDistance(int x, int y, bool isNear)
    {
        PositionLabel label = PositionLabeler.GetLabel(Tile(x, y), [new Landmark("Barn", new Rectangle(20, 20, 7, 4))], FarmSize);

        if (isNear)
            label.Should().Be(new PositionLabel.Near("Barn"));
        else
            label.Should().BeOfType<PositionLabel.InArea>();
    }

    /// <summary>Test that the closest landmark is chosen, even if another is larger or listed first.</summary>
    [Test]
    public void GetLabel_PrefersClosestLandmark()
    {
        PositionLabel label = PositionLabeler.GetLabel(
            Tile(30, 20),
            [new Landmark("Barn", new Rectangle(20, 20, 7, 4)), new Landmark("Well", new Rectangle(32, 20, 3, 3))], // four vs. two tiles away
            FarmSize
        );

        label.Should().Be(new PositionLabel.Near("Well"));
    }

    /// <summary>Test that the larger landmark is chosen when two are equally close.</summary>
    [Test]
    public void GetLabel_WhenEquallyClose_PrefersLargerLandmark()
    {
        PositionLabel label = PositionLabeler.GetLabel(
            Tile(30, 20),
            [new Landmark("Well", new Rectangle(33, 20, 3, 3)), new Landmark("Barn", new Rectangle(21, 20, 7, 4))], // both three tiles away
            FarmSize
        );

        label.Should().Be(new PositionLabel.Near("Barn"));
    }

    /// <summary>Test that each part of the map is recognized, including at its boundaries. The map is split at tiles 10 and 20.</summary>
    [TestCase(0, 0, nameof(MapArea.NorthWest))]
    [TestCase(9, 9, nameof(MapArea.NorthWest))]
    [TestCase(10, 9, nameof(MapArea.North))]
    [TestCase(20, 9, nameof(MapArea.NorthEast))]
    [TestCase(9, 10, nameof(MapArea.West))]
    [TestCase(10, 10, nameof(MapArea.Center))]
    [TestCase(19, 19, nameof(MapArea.Center))]
    [TestCase(20, 19, nameof(MapArea.East))]
    [TestCase(9, 20, nameof(MapArea.SouthWest))]
    [TestCase(19, 20, nameof(MapArea.South))]
    [TestCase(29, 29, nameof(MapArea.SouthEast))]
    [TestCase(-1, 35, nameof(MapArea.SouthWest), TestName = "GetLabel_MapArea_OutOfBounds")]
    public void GetLabel_MapArea(int x, int y, string expected)
    {
        PositionLabel label = PositionLabeler.GetLabel(Tile(x, y), [], new Point(30, 30));

        label.Should().BeOfType<PositionLabel.InArea>().Which.Area.ToString().Should().Be(expected);
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the area covered by one tile.</summary>
    /// <param name="x">The tile X position.</param>
    /// <param name="y">The tile Y position.</param>
    private static Rectangle Tile(int x, int y)
    {
        return new Rectangle(x, y, 1, 1);
    }
}
