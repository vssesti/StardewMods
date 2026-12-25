using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Extensions;
using StardewValley.Locations;
using StardewValley.Monsters;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Generates mine floors with the game's own code.</summary>
internal static class MineFloor
{
    /*********
    ** Fields
    *********/
    /// <summary>The level number used by the game for the Quarry Mine.</summary>
    public const int QuarryMineLevel = 77377;

    /// <summary>The number of mine levels before the first Skull Cavern floor.</summary>
    public const int SkullCavernOffset = 120;

    /// <summary>The method which generates a floor.</summary>
    private static readonly MethodInfo GenerateContents = typeof(MineShaft).GetMethod("generateContents", BindingFlags.Instance | BindingFlags.NonPublic)!;


    /*********
    ** Public methods
    *********/
    /// <summary>Create a floor without generating its map.</summary>
    /// <param name="level">The mine level, where levels above 120 are in Skull Cavern.</param>
    /// <param name="isDangerous">Whether it's the dangerous version.</param>
    public static MineShaft Create(int level, bool isDangerous = false)
    {
        Game1.netWorldState.Value.MinesDifficulty = isDangerous ? 1 : 0;
        Game1.netWorldState.Value.SkullCavesDifficulty = isDangerous ? 1 : 0;

        MineShaft mine = new(level);
        Game1.currentLocation = mine;
        return mine;
    }

    /// <summary>Generate a floor.</summary>
    /// <param name="level">The mine level, where levels above 120 are in Skull Cavern.</param>
    /// <param name="isDangerous">Whether it's the dangerous version.</param>
    /// <param name="seed">The seed for the random numbers.</param>
    public static MineShaft Generate(int level, bool isDangerous, int seed)
    {
        MineShaft mine = MineFloor.Create(level, isDangerous);
        GameSetup.Set(typeof(MineShaft), mine, "mineRandom", new Random(seed * 7919 + level));
        MineFloor.GenerateContents.Invoke(mine, null);
        return mine;
    }

    /// <summary>Get the tiles on a generated floor where a monster can be placed.</summary>
    /// <param name="mine">The mine floor.</param>
    public static Point[] GetOpenTiles(MineShaft mine)
    {
        return MineFloor.GetTiles(mine).Where(tile => mine.isTileOnClearAndSolidGround(tile.X, tile.Y)).ToArray();
    }

    /// <summary>Get whether a generated floor has any tile which matches a condition.</summary>
    /// <param name="mine">The mine floor.</param>
    public static IEnumerable<Point> GetTiles(MineShaft mine)
    {
        var layer = mine.map.GetLayer("Back");
        for (int x = 0; x < layer.LayerWidth; x++)
        {
            for (int y = 0; y < layer.LayerHeight; y++)
                yield return new Point(x, y);
        }
    }

    /// <summary>Get random monsters which the game would add to a generated floor.</summary>
    /// <param name="mine">The mine floor.</param>
    /// <param name="count">The number of monsters to get.</param>
    public static IEnumerable<Monster> GetRandomMonsters(MineShaft mine, int count)
    {
        Point[] tiles = MineFloor.GetOpenTiles(mine);
        for (int i = 0; i < count && tiles.Length > 0; i++)
        {
            GameSetup.Set(typeof(MineShaft), mine, "ghostAdded", false);
            Point tile = Game1.random.ChooseFrom(tiles);
            yield return mine.BuffMonsterIfNecessary(mine.getMonsterForThisLevel(mine.mineLevel, tile.X, tile.Y));
        }
    }
}
