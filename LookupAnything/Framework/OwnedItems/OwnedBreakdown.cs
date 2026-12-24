using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Pathoschild.Stardew.LookupAnything.Framework.OwnedItems;

/// <summary>The number of items with a given flavor.</summary>
/// <param name="Name">The item's display name including its flavor.</param>
/// <param name="Count">The number of items.</param>
internal record OwnedFlavor(string Name, int Count);

/// <summary>One or more indistinguishable places within a group which have the item.</summary>
/// <param name="Name">The display name for the container, or for how the item is stored if there's no container.</param>
/// <param name="Color">The color chosen by the player for the container, if any.</param>
/// <param name="Position">Where the place is within the location, if it should be shown.</param>
/// <param name="ContainerCount">The number of containers represented by this place.</param>
/// <param name="Count">The number of items in this place.</param>
/// <param name="Flavors">The number of items for each flavor, or empty if they shouldn't be listed.</param>
internal record OwnedPlace(string Name, Color? Color, PositionLabel? Position, int ContainerCount, int Count, OwnedFlavor[] Flavors);

/// <summary>A location (or equivalent) which has the item.</summary>
/// <param name="Kind">The type of place.</param>
/// <param name="Heading">The name of the place.</param>
/// <param name="Count">The number of items in all places within the group.</param>
/// <param name="Places">The places within the group.</param>
internal record OwnedGroup(OwnedGroupKind Kind, LocationHeading Heading, int Count, OwnedPlace[] Places);

/// <summary>The number of an item owned by the player, and where they are.</summary>
/// <param name="Count">The number of listed items.</param>
/// <param name="BaseCount">The number of items regardless of flavor.</param>
/// <param name="Groups">The places which have the listed items.</param>
internal record OwnedBreakdown(int Count, int BaseCount, OwnedGroup[] Groups)
{
    /*********
    ** Accessors
    *********/
    /// <summary>The number of places in all groups.</summary>
    public int PlaceCount => this.Groups.Sum(group => group.Places.Length);


    /*********
    ** Public methods
    *********/
    /// <summary>Get whether there are too many places to list by default.</summary>
    /// <param name="config">When to collapse large fields.</param>
    public bool ShouldCollapse(ModCollapseLargeFieldsConfig config)
    {
        return config.Enabled && this.PlaceCount > config.ItemOwnedPlaces;
    }

    /// <summary>Summarize where an item is.</summary>
    /// <param name="flavorId">The unique ID for the flavor to list, or <c>null</c> to list every flavor.</param>
    /// <param name="copies">The matching items owned by the player, regardless of flavor.</param>
    public static OwnedBreakdown Create(string? flavorId, IReadOnlyCollection<OwnedCopy> copies)
    {
        // get listed items
        bool showFlavors = flavorId is null && copies.Any(copy => copy.FlavorId != null);
        OwnedCopy[] listed = flavorId is null
            ? copies.ToArray()
            : copies.Where(copy => copy.FlavorId == flavorId).ToArray();

        // group by location
        OwnedGroup[] groups = listed
            .GroupBy(copy => copy.GroupKey, ReferenceEqualityComparer.Instance)
            .Select(group => new OwnedGroup(
                Kind: group.First().GroupKind,
                Heading: group.First().Heading,
                Count: group.Sum(copy => copy.Count),
                Places: OwnedBreakdown.GetPlaces(group.ToArray(), showFlavors)
            ))
            .OrderBy(group => group.Kind == OwnedGroupKind.Carried)
            .ThenByDescending(group => group.Count)
            .ThenBy(group => group.Heading.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();

        return new OwnedBreakdown(
            Count: listed.Sum(copy => copy.Count),
            BaseCount: copies.Sum(copy => copy.Count),
            Groups: groups
        );
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Merge items in the same location into distinguishable places.</summary>
    /// <param name="copies">The items in the location.</param>
    /// <param name="showFlavors">Whether to list the flavors in each place.</param>
    private static OwnedPlace[] GetPlaces(OwnedCopy[] copies, bool showFlavors)
    {
        bool hasMultipleContainers = OwnedBreakdown.CountContainers(copies) > 1;

        return copies
            .GroupBy(copy => (
                IsContainer: copy.Container != null,
                copy.Name,
                copy.Color,
                Position: !copy.IsIndoors || (hasMultipleContainers && copy.Container != null) ? copy.Position : null
            ))
            .Select(group => new OwnedPlace(
                Name: group.Key.Name,
                Color: group.Key.Color,
                Position: group.Key.Position,
                ContainerCount: OwnedBreakdown.CountContainers(group),
                Count: group.Sum(copy => copy.Count),
                Flavors: showFlavors ? OwnedBreakdown.GetFlavors(group) : []
            ))
            .OrderByDescending(place => place.Count)
            .ThenBy(place => place.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    /// <summary>Get the number of items for each flavor.</summary>
    /// <param name="copies">The items to count.</param>
    private static OwnedFlavor[] GetFlavors(IEnumerable<OwnedCopy> copies)
    {
        return copies
            .GroupBy(copy => copy.FlavoredName)
            .Select(group => new OwnedFlavor(group.Key, group.Sum(copy => copy.Count)))
            .OrderByDescending(flavor => flavor.Count)
            .ThenBy(flavor => flavor.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    /// <summary>Get the number of unique containers.</summary>
    /// <param name="copies">The items whose containers to count.</param>
    private static int CountContainers(IEnumerable<OwnedCopy> copies)
    {
        return copies
            .Select(copy => copy.Container)
            .Where(container => container != null)
            .Distinct(ReferenceEqualityComparer.Instance)
            .Count();
    }
}
