using System.Collections.Generic;
using FluentAssertions;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.OwnedItems;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything;

/// <summary>Unit tests for <see cref="LocationHeading"/>.</summary>
[TestFixture]
internal class LocationHeadingTests
{
    /*********
    ** Fields
    *********/
    /// <summary>A sample position.</summary>
    private static readonly PositionLabel NearSilo = new PositionLabel.Near("Silo");

    /// <summary>A sample position.</summary>
    private static readonly PositionLabel InEast = new PositionLabel.InArea(MapArea.East);


    /*********
    ** Unit tests
    *********/
    /// <summary>Test that only interiors which share a name get a position, and only those which share both get a number.</summary>
    [Test]
    public void ForInteriors_AddsOnlyNeededInfo()
    {
        Dictionary<string, LocationHeading> headings = LocationHeading.ForInteriors<string>([
            ("shed", "Shed", NearSilo),
            ("coop A", "Deluxe Coop", NearSilo),
            ("coop B", "Deluxe Coop", InEast),
            ("coop C", "Deluxe Coop", InEast),
            ("cabin A", "Cabin", null),
            ("cabin B", "Cabin", null)
        ]);

        headings.Should().BeEquivalentTo(new Dictionary<string, LocationHeading>
        {
            ["shed"] = new("Shed"),
            ["coop A"] = new("Deluxe Coop", NearSilo),
            ["coop B"] = new("Deluxe Coop", InEast, 1),
            ["coop C"] = new("Deluxe Coop", InEast, 2),
            ["cabin A"] = new("Cabin", null, 1),
            ["cabin B"] = new("Cabin", null, 2)
        });
    }
}
