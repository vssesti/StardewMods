using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Pathoschild.Stardew.LookupAnything.Framework.OwnedItems;

/// <summary>A building which can be used to describe the position of something near it.</summary>
/// <param name="Name">The building's display name.</param>
/// <param name="TileArea">The tiles covered by the building.</param>
internal record Landmark(string Name, Rectangle TileArea);

/// <summary>Describes where something is on a map in terms the player can recognize.</summary>
internal static class PositionLabeler
{
    /*********
    ** Fields
    *********/
    /// <summary>The maximum tile distance at which something is considered to be near a landmark.</summary>
    private const int MaxLandmarkDistance = 8;


    /*********
    ** Public methods
    *********/
    /// <summary>Get the closest landmark if it's near enough, else the part of the map.</summary>
    /// <param name="tileArea">The tiles covered by the thing to describe.</param>
    /// <param name="landmarks">The landmarks on the same map.</param>
    /// <param name="mapSize">The map size in tiles.</param>
    public static PositionLabel GetLabel(Rectangle tileArea, IEnumerable<Landmark> landmarks, Point mapSize)
    {
        Landmark? closest = landmarks
            .Select(landmark => (Landmark: landmark, Distance: PositionLabeler.GetDistance(tileArea, landmark.TileArea)))
            .Where(p => p.Distance <= PositionLabeler.MaxLandmarkDistance)
            .OrderBy(p => p.Distance)
            .ThenByDescending(p => p.Landmark.TileArea.Width * p.Landmark.TileArea.Height)
            .Select(p => p.Landmark)
            .FirstOrDefault();

        return closest != null
            ? new PositionLabel.Near(closest.Name)
            : new PositionLabel.InArea(PositionLabeler.GetArea(tileArea, mapSize));
    }

    /// <summary>Get the part of the map which contains the center of a tile area.</summary>
    /// <param name="tileArea">The tiles covered by the thing to describe.</param>
    /// <param name="mapSize">The map size in tiles.</param>
    public static MapArea GetArea(Rectangle tileArea, Point mapSize)
    {
        int column = PositionLabeler.GetThird(tileArea.X, tileArea.Width, mapSize.X);
        int row = PositionLabeler.GetThird(tileArea.Y, tileArea.Height, mapSize.Y);

        return (MapArea)(row * 3 + column);
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the tile distance between the closest edges of two areas, where adjacent tiles (including diagonally) have a distance of one.</summary>
    /// <param name="a">The first tile area.</param>
    /// <param name="b">The second tile area.</param>
    private static int GetDistance(Rectangle a, Rectangle b)
    {
        int x = Math.Max(b.Left - a.Right, a.Left - b.Right) + 1;
        int y = Math.Max(b.Top - a.Bottom, a.Top - b.Bottom) + 1;

        return Math.Max(0, Math.Max(x, y));
    }

    /// <summary>Get which third of a map dimension contains the center of a range (as a value between 0 and 2).</summary>
    /// <param name="start">The first tile in the range.</param>
    /// <param name="length">The number of tiles in the range.</param>
    /// <param name="mapLength">The number of tiles in the map dimension.</param>
    private static int GetThird(int start, int length, int mapLength)
    {
        int third = (2 * start + length) * 3 / (2 * Math.Max(1, mapLength));
        return Math.Clamp(third, 0, 2);
    }
}
