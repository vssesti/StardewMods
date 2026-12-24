using System.Linq;
using FluentAssertions;
using Microsoft.Xna.Framework;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.OwnedItems;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything;

/// <summary>Unit tests for <see cref="OwnedBreakdown"/>.</summary>
[TestFixture]
internal class OwnedBreakdownTests
{
    /*********
    ** Fields
    *********/
    /// <summary>A sample position.</summary>
    private static readonly PositionLabel NearBarn = new PositionLabel.Near("Barn");

    /// <summary>A sample position.</summary>
    private static readonly PositionLabel NearHouse = new PositionLabel.Near("Farmhouse");

    /// <summary>A sample position.</summary>
    private static readonly PositionLabel InNorth = new PositionLabel.InArea(MapArea.North);


    /*********
    ** Unit tests
    *********/
    /// <summary>Test that items are grouped and sorted by location and place, with carried items last.</summary>
    [Test]
    public void Create_GroupsAndSorts()
    {
        OwnedBreakdown owned = OwnedBreakdown.Create(null, [
            Carried(100),
            InChest("Shed", 3, isIndoors: true),
            InChest("Farm", 10, "Big Chest", NearHouse),
            InChest("Farm", 20, "Chest", NearBarn, Color.Red),
            InChest("Beach", 3)
        ]);

        Describe(owned).Should().Equal(
            "Farm: 30",
            "- Chest [255,0,0] @Barn: 20",
            "- Big Chest @Farmhouse: 10",
            "Beach: 3",
            "- Chest: 3",
            "Shed: 3",
            "- Chest: 3",
            "Carried: 100",
            "- : 100"
        );
        owned.Count.Should().Be(136);
        owned.PlaceCount.Should().Be(5);
    }

    /// <summary>Test that containers which look the same are merged, and that multiple stacks in one container count as one container.</summary>
    [Test]
    public void Create_MergesIndistinguishableContainers()
    {
        object sharedChest = new();

        OwnedBreakdown owned = OwnedBreakdown.Create(null, [
            InChest("Farm", 1, position: NearBarn, color: Color.Red, container: sharedChest),
            InChest("Farm", 2, position: NearBarn, color: Color.Red, container: sharedChest),
            InChest("Farm", 17, position: NearBarn, color: Color.Red),
            InChest("Farm", 4, position: NearBarn, color: Color.Blue),
            InChest("Farm", 3, position: NearHouse, color: Color.Red),
            InChest("Farm", 2, name: "Stone Chest", position: NearBarn, color: Color.Red)
        ]);

        Describe(owned).Should().Equal(
            "Farm: 29",
            "- 2x Chest [255,0,0] @Barn: 20",
            "- Chest [0,0,255] @Barn: 4",
            "- Chest [255,0,0] @Farmhouse: 3",
            "- Stone Chest [255,0,0] @Barn: 2"
        );
    }

    /// <summary>Test that two locations with the same name aren't merged.</summary>
    [Test]
    public void Create_DoesNotMergeLocationsWithSameName()
    {
        OwnedBreakdown owned = OwnedBreakdown.Create(null, [
            InChest("Deluxe Coop", 5, locationKey: new object()),
            InChest("Deluxe Coop", 2, locationKey: new object())
        ]);

        Describe(owned).Should().Equal("Deluxe Coop: 5", "- Chest: 5", "Deluxe Coop: 2", "- Chest: 2");
    }

    /// <summary>Test that an indoor position is only shown to tell containers apart.</summary>
    [Test]
    public void Create_IndoorPositions()
    {
        OwnedCopy chest = InChest("Shed", 5, position: InNorth, isIndoors: true);
        OwnedCopy otherChest = InChest("Shed", 4, position: new PositionLabel.InArea(MapArea.South), isIndoors: true);
        OwnedCopy placed = Copy("Shed", 3) with { Name = "Placed", Position = InNorth, IsIndoors = true };

        Describe(OwnedBreakdown.Create(null, [chest, chest])).Should().Equal("Shed: 10", "- Chest: 10");
        Describe(OwnedBreakdown.Create(null, [chest, placed])).Should().Equal("Shed: 8", "- Chest: 5", "- Placed: 3");
        Describe(OwnedBreakdown.Create(null, [chest, otherChest, placed])).Should().Equal("Shed: 12", "- Chest @North: 5", "- Chest @South: 4", "- Placed: 3");
    }

    /// <summary>Test that looking up a flavored item only lists the same flavor, but still counts the others.</summary>
    [TestCase("sturgeon", 5, new[] { "Farm: 5", "- Chest: 5" })]
    [TestCase("tuna", 0, new string[0])]
    public void Create_WithFlavor(string flavorId, int expectedCount, string[] expected)
    {
        OwnedBreakdown owned = OwnedBreakdown.Create(flavorId, [
            Roe("Sturgeon", 5),
            Roe("Salmon", 15)
        ]);

        Describe(owned).Should().Equal(expected);
        owned.Count.Should().Be(expectedCount);
        owned.BaseCount.Should().Be(20);
    }

    /// <summary>Test that looking up the plain version of a flavored item lists every flavor by name.</summary>
    [Test]
    public void Create_WithoutFlavor_ListsEveryFlavor()
    {
        OwnedCopy sturgeon = Roe("Sturgeon", 3);

        OwnedBreakdown owned = OwnedBreakdown.Create(null, [
            sturgeon,
            sturgeon with { Count = 2 }, // e.g. a different quality
            Roe("Salmon", 15) with { Container = sturgeon.Container },
            Carried(1) with { FlavoredName = "Roe" }
        ]);

        Describe(owned).Should().Equal(
            "Farm: 20",
            "- Chest: 15 Salmon Roe, 5 Sturgeon Roe",
            "Carried: 1",
            "- : 1 Roe"
        );
        owned.Count.Should().Be(21);
        owned.BaseCount.Should().Be(21);
    }

    /// <summary>Test that a copy is still counted and listed if its location, container, and position are unknown.</summary>
    [Test]
    public void Create_WithUnknownPlace()
    {
        OwnedBreakdown owned = OwnedBreakdown.Create(null, [
            InChest("Farm", 5),
            Copy("Unknown location", 2) with { Name = "unknown" }
        ]);

        Describe(owned).Should().Equal("Farm: 5", "- Chest: 5", "Unknown location: 2", "- unknown: 2");
        owned.Count.Should().Be(7);
    }

    /// <summary>Test that the list is only collapsed when there are more than ten places by default.</summary>
    [TestCase(10, true, false)]
    [TestCase(11, true, true)]
    [TestCase(11, false, false)]
    public void ShouldCollapse(int places, bool enabled, bool expected)
    {
        OwnedBreakdown owned = OwnedBreakdown.Create(null, Enumerable.Range(1, places).Select(i => InChest("Farm", 1, name: $"Chest {i}")).ToArray());

        owned.ShouldCollapse(new ModCollapseLargeFieldsConfig { Enabled = enabled }).Should().Be(expected);
    }

    /// <summary>Test that the result is empty if the player doesn't own the item.</summary>
    [Test]
    public void Create_WithoutCopies()
    {
        OwnedBreakdown owned = OwnedBreakdown.Create(null, []);

        owned.Count.Should().Be(0);
        owned.PlaceCount.Should().Be(0);
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get a readable representation of an owned item breakdown.</summary>
    /// <param name="owned">The breakdown to describe.</param>
    private static string[] Describe(OwnedBreakdown owned)
    {
        return owned.Groups
            .SelectMany(group => group.Places
                .Select(place =>
                {
                    string name = place.ContainerCount > 1 ? $"{place.ContainerCount}x {place.Name}" : place.Name;
                    string color = place.Color is { } c ? $" [{c.R},{c.G},{c.B}]" : "";
                    string position = place.Position switch
                    {
                        PositionLabel.Near near => $" @{near.Name}",
                        PositionLabel.InArea inArea => $" @{inArea.Area}",
                        _ => ""
                    };
                    string amount = place.Flavors.Any()
                        ? string.Join(", ", place.Flavors.Select(p => $"{p.Count} {p.Name}"))
                        : place.Count.ToString();

                    return $"- {name}{color}{position}: {amount}";
                })
                .Prepend($"{group.Heading.Name}: {group.Count}")
            )
            .ToArray();
    }

    /// <summary>Get a sample item which isn't in a container.</summary>
    /// <param name="location">The location name.</param>
    /// <param name="count">The number of items.</param>
    /// <param name="locationKey">The unique location instance, or <c>null</c> to identify it by name.</param>
    private static OwnedCopy Copy(string location, int count, object? locationKey = null)
    {
        return new OwnedCopy(count, OwnedGroupKind.Location, locationKey ?? string.Intern(location), new LocationHeading(location));
    }

    /// <summary>Get a sample item in a chest.</summary>
    /// <param name="location">The location name.</param>
    /// <param name="count">The number of items.</param>
    /// <param name="name">The chest name.</param>
    /// <param name="position">The chest position.</param>
    /// <param name="color">The chest color.</param>
    /// <param name="container">The unique chest instance, or <c>null</c> for a new one.</param>
    /// <param name="isIndoors">Whether the chest is indoors.</param>
    /// <param name="locationKey">The unique location instance, or <c>null</c> to identify it by name.</param>
    private static OwnedCopy InChest(string location, int count, string name = "Chest", PositionLabel? position = null, Color? color = null, object? container = null, bool isIndoors = false, object? locationKey = null)
    {
        return Copy(location, count, locationKey) with
        {
            Container = container ?? new object(),
            Name = name,
            Position = position,
            Color = color,
            IsIndoors = isIndoors
        };
    }

    /// <summary>Get sample flavored roe in a chest.</summary>
    /// <param name="fish">The fish name.</param>
    /// <param name="count">The number of items.</param>
    private static OwnedCopy Roe(string fish, int count)
    {
        return InChest("Farm", count) with { FlavorId = fish.ToLower(), FlavoredName = $"{fish} Roe" };
    }

    /// <summary>Get a sample item carried by the player.</summary>
    /// <param name="count">The number of items.</param>
    private static OwnedCopy Carried(int count)
    {
        return new OwnedCopy(count, OwnedGroupKind.Carried, "player", new LocationHeading("Carried"));
    }
}
