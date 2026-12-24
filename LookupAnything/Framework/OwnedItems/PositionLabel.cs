namespace Pathoschild.Stardew.LookupAnything.Framework.OwnedItems;

/// <summary>A rough position within a location, used to help the player find something there.</summary>
internal abstract record PositionLabel
{
    /// <summary>A position close to a recognizable building.</summary>
    /// <param name="Name">The building's display name.</param>
    public sealed record Near(string Name) : PositionLabel;

    /// <summary>A position within one of nine equal areas of the map.</summary>
    /// <param name="Area">The map area.</param>
    public sealed record InArea(MapArea Area) : PositionLabel;
}

/// <summary>One of nine equal areas of a map. The values are in reading order (left to right, then top to bottom).</summary>
internal enum MapArea
{
    NorthWest,
    North,
    NorthEast,
    West,
    Center,
    East,
    SouthWest,
    South,
    SouthEast
}
