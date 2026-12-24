using Microsoft.Xna.Framework;

namespace Pathoschild.Stardew.LookupAnything.Framework.OwnedItems;

/// <summary>A type of place in which the player's items can be found.</summary>
internal enum OwnedGroupKind
{
    /// <summary>A location in the world.</summary>
    Location,

    /// <summary>An inventory shared by containers in any number of locations.</summary>
    SharedInventory,

    /// <summary>Carried or worn by the current player.</summary>
    Carried
}

/// <summary>A stack of an item owned by the player, and where it is.</summary>
/// <param name="Count">The number of items in the stack.</param>
/// <param name="GroupKind">The type of place which has the item.</param>
/// <param name="GroupKey">The unique instance for the place which has the item (e.g. the location).</param>
/// <param name="Heading">The name of the place which has the item.</param>
internal record OwnedCopy(int Count, OwnedGroupKind GroupKind, object GroupKey, LocationHeading Heading)
{
    /// <summary>The outermost entity which contains the item, or <c>null</c> if it's not in a container.</summary>
    public object? Container { get; init; }

    /// <summary>The display name for the container, or for how the item is stored if there's no container.</summary>
    public string Name { get; init; } = "";

    /// <summary>The color chosen by the player for the container, if any.</summary>
    public Color? Color { get; init; }

    /// <summary>Where the item is within the location, if known.</summary>
    public PositionLabel? Position { get; init; }

    /// <summary>Whether the item is indoors, where the <see cref="Position"/> is only useful to tell containers apart.</summary>
    public bool IsIndoors { get; init; }

    /// <summary>The unique ID for the item's flavor, or <c>null</c> if it has none.</summary>
    public string? FlavorId { get; init; }

    /// <summary>The item's display name including its flavor.</summary>
    public string FlavoredName { get; init; } = "";
}
