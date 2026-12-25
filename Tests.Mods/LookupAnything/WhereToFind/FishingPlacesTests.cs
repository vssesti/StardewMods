using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Microsoft.Xna.Framework;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Tools;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Tests for <see cref="FishingPlaces"/> on the game's own maps.</summary>
[TestFixture]
internal class FishingPlacesTests
{
    /*********
    ** Unit tests
    *********/
    [SetUp]
    public void SetUp()
    {
        GameSetup.Reset();
    }

    [TearDown]
    public void TearDown()
    {
        GameSetup.LoadData();
    }

    /// <summary>Test that the places and their deepest water match the tables in the approved spec.</summary>
    [Test]
    public void Places()
    {
        GameWorld.Load();

        FishingPlacesTests.Describe(p => !p.IsFarm).Should().BeEquivalentTo(
            "Pelican Town (river): 5",
            "Pelican Town (fountain): 0",
            "Pelican Town (northmost bridge): 2, spot",
            "Pelican Beach: 5",
            "Pelican Beach (eastern pier): 5, spot",
            "Pelican Beach (southwest): 5, spot",
            "Pelican Beach: 5, NightMarket",
            "Pelican Beach (eastern pier): 5, spot, NightMarket",
            "Mountains: 5",
            "Cindersap Forest (river): 5",
            "Cindersap Forest (pond): 5",
            "Cindersap Forest (waterfall): 2, spot",
            "Cindersap Forest (south): 5, spot",
            "Cindersap Forest (river near south tip of large island): 5, spot",
            "Sewer: 5",
            "Mutant Bug Lair: 5",
            "Secret Woods: 3",
            "Calico Desert (north pond): 2",
            "Calico Desert (south pond): 0",
            "Calico Desert (north pond): 2, DesertFestival",
            "Calico Desert (south pond): 2, DesertFestival",
            "Railroad: 0",
            "Witch's Swamp: 5",
            "Night Market Submarine: 2, NightMarket, from 1700",
            "dock behind Willy's shop: 5",
            "Ginger Island South: 5",
            "Ginger Island Southeast: 5",
            "Ginger Island Southeast Cave: 5",
            "Ginger Island West (ocean): 5",
            "Ginger Island West (pond): 3",
            "Ginger Island North: 1",
            "Ginger Island North (southwest): 1, spot",
            "Ginger Island North (west): 1, spot",
            "Ginger Island farm cave: 0",
            "Ginger Island Caldera: 5"
        );
    }

    /// <summary>Test the parts of each farm type.</summary>
    [TestCase("Standard", "south")]
    [TestCase("Riverland", "northwest", "east", "center")]
    [TestCase("Forest", "center", "southeast")]
    [TestCase("Hilltop", "west", "southeast")]
    [TestCase("Wilderness", "southwest")]
    [TestCase("FourCorners", "southwest", "southwest, spot")]
    [TestCase("Beach", "ocean", "center", "southwest, spot")]
    [TestCase("MeadowlandsFarm", "northwest", "west", "south")]
    public void Places_Farm(string farmType, params string[] expected)
    {
        GameWorld.Load(farmType);

        FishingPlacesTests.Find()
            .Where(p => p.IsFarm)
            .Select(p => p.Name.Name.Replace("Sunny Farm (", "").Replace(")", "") + (p.SpotEntries != null ? ", spot" : ""))
            .Should().BeEquivalentTo(expected);
    }

    /// <summary>Test that no tile in a place is deeper than the one which is used for the odds.</summary>
    [Test]
    public void DeepestWater([Values("Standard", "Riverland", "Forest", "Hilltop", "Wilderness", "FourCorners", "Beach", "MeadowlandsFarm")] string farmType)
    {
        GameWorld.Load(farmType);
        FishingPlace[] places = FishingPlacesTests.Find().Where(p => p.SpotEntries is null && (p.IsFarm || farmType == "Standard")).ToArray();

        foreach (IGrouping<GameLocation, FishingPlace> group in places.GroupBy(p => p.Location))
        {
            GameLocation location = group.Key;
            int size = 0;
            int deepest = -1;
            for (int x = 0; x < location.map.Layers[0].LayerWidth; x++)
            {
                for (int y = 0; y < location.map.Layers[0].LayerHeight; y++)
                {
                    if (!location.isTileFishable(x, y))
                        continue;
                    size++;
                    deepest = System.Math.Max(deepest, FishingRod.distanceToLand(x, y, location));
                }
            }

            group.Max(p => p.Depth).Should().Be(deepest, location.Name);
            foreach (FishingPlace place in group)
                FishingRod.distanceToLand((int)place.Tile.Bobber!.Value.X, (int)place.Tile.Bobber.Value.Y, location).Should().Be(place.Depth, location.Name);
            if (location.Name is not ("Beach" or "BeachNightMarket" or "Forest" or "IslandNorth" or "IslandSouthEast")) // these have special spots, which are counted separately
                group.Sum(p => p.Size).Should().Be(size, location.Name);
        }
    }

    /// <summary>Test that the deepest water near a player's spot doesn't depend on how far they can cast, which is 5 tiles at level 1 and 8 tiles at level 15. (At level 0 it's only 4, which isn't enough for the deepest water in the Four Corners pond.)</summary>
    [Test]
    public void PlayerSpots_AnyCastDistance([Values(5, 6, 7, 8)] int distance)
    {
        GameWorld.Load("FourCorners");
        FishingPlace[] places = FishingPlacesTests.Find().Where(p => p.Tile.Player.HasValue).ToArray();
        places.Should().HaveCount(6);

        foreach (FishingPlace place in places)
        {
            GameLocation location = place.Location;
            Rectangle area = place.SpotEntries!.First().PlayerPosition!.Value;
            int deepest = -1;
            for (int x = 0; x < location.map.Layers[0].LayerWidth; x++)
            {
                for (int y = 0; y < location.map.Layers[0].LayerHeight; y++)
                {
                    if (!area.Contains(x, y) || location.isWaterTile(x, y) || !location.isTilePassable(new Vector2(x, y)))
                        continue;
                    for (int i = 2; i <= distance; i++)
                    {
                        foreach (Point tile in new Point[] { new(x + i, y), new(x - i, y), new(x, y + i), new(x, y - i) })
                        {
                            if (location.isTileOnMap(tile.X, tile.Y) && location.isTileFishable(tile.X, tile.Y))
                                deepest = System.Math.Max(deepest, FishingRod.distanceToLand(tile.X, tile.Y, location));
                        }
                    }
                }
            }
            place.Depth.Should().Be(deepest, place.Name.Name);
        }
    }

    /// <summary>Test that the Railroad is still found in winter, when it can't be fished.</summary>
    [Test]
    public void Railroad_InWinter()
    {
        GameWorld.Load();
        string[] summer = FishingPlacesTests.Describe(_ => true);
        GameWorld.SetDate(Season.Winter, 10, 1200);

        FishingPlacesTests.Describe(_ => true).Should().Equal(summer);
    }

    /// <summary>Test that a fish pond isn't counted as the farm's water.</summary>
    [Test]
    public void FishPond()
    {
        GameWorld.Load("Standard");
        Farm farm = Game1.getFarm();
        FishingPlace before = FishingPlacesTests.Find().Single(p => p.IsFarm);

        FishPond pond = new(new Vector2(60, 15));
        pond.daysOfConstructionLeft.Value = 0;
        farm.buildings.Add(pond);
        try
        {
            farm.isTileFishable(62, 17).Should().BeTrue();
            FishingPlacesTests.Find().Single(p => p.IsFarm).Size.Should().Be(before.Size);
        }
        finally
        {
            farm.buildings.Remove(pond);
        }
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Find every place.</summary>
    private static FishingPlace[] Find()
    {
        return new FishingPlaces(new SourceReader(new TestMonitor(null))).GetAll();
    }

    /// <summary>Get a text for each place.</summary>
    /// <param name="filter">Get whether to include a place.</param>
    private static string[] Describe(System.Func<FishingPlace, bool> filter)
    {
        return FishingPlacesTests.Find()
            .Where(filter)
            .Select(p => $"{p.Name.Name}: {p.Depth}{(p.SpotEntries != null ? ", spot" : "")}{(p.Festival != null ? $", {p.Festival.Id}" : "")}{(p.OpenTime > 600 ? $", from {p.OpenTime}" : "")}")
            .ToArray();
    }
}
