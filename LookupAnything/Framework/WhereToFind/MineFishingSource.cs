using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.Locations;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>Finds the mine floors where an item can be caught.</summary>
/// <remarks>Derived from <see cref="MineShaft.getFish"/>. This is copied by hand from the game, and <c>MineFishingSourceTests</c> fails if the game no longer matches it.</remarks>
internal class MineFishingSource : IItemSource
{
    /*********
    ** Fields
    *********/
    /// <summary>The mine floors with water, and the fish which the game tries before any other catch.</summary>
    private static readonly SpecialFish[] Floors =
    [
        new(20, "(O)158", "Stonefish", 0.02, 0.01),
        new(60, "(O)161", "Ice Pip", 0.015, 0.009),
        new(100, "(O)162", "Lava Eel", 0.01, 0.008)
    ];

    /// <summary>The first floor where the game doesn't use the location data.</summary>
    private const int FirstLavaFloor = 80;

    /// <summary>The trash which can be caught on any floor.</summary>
    private static readonly string[] Trash = ["(O)167", "(O)168", "(O)169", "(O)170", "(O)171", "(O)172"];

    /// <summary>Reads sources, and skips the ones which can't be read.</summary>
    private readonly SourceReader Reader;

    /// <summary>An empty mine floor with which to check conditions in the fish data.</summary>
    private readonly Lazy<GameLocation> Mine = new(() => new MineShaft(MineFishingSource.Floors[0].Floor));


    /*********
    ** Public methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="reader">Reads sources, and skips the ones which can't be read.</param>
    public MineFishingSource(SourceReader reader)
    {
        this.Reader = reader;
    }

    /// <inheritdoc />
    public IEnumerable<FindLine> GetLines(Item item, bool showUncaughtFish, PlayerValues player)
    {
        string itemId = item.QualifiedItemId;
        if (FishingLines.IsHidden(itemId, showUncaughtFish))
            yield break;

        FishingTile tile = new(this.Mine.Value, null, null);
        LocationClimate climate = LocationClimate.Get(tile.Location);
        LocationCatches catches = new("UndergroundMine", tile.Location, tile, this.Reader);
        FishingSetup current = new(player);
        foreach (SpecialFish floor in MineFishingSource.Floors)
        {
            // skip if it can't be caught
            bool usesLocationData = floor.Floor < MineFishingSource.FirstLavaFloor;
            CatchWay[] ways = usesLocationData ? catches.GetWays(itemId, player).ToArray() : [];
            if (ways.Length == 0 && itemId != floor.FishId && !MineFishingSource.Trash.Contains(itemId) && (usesLocationData || itemId != "(O)CaveJelly"))
                continue;

            // get line
            FishingPlace place = new(tile, FishingSetup.MaxDepth, climate, new FishingArea("", []), 0);
            foreach (FishingLine line in FishingLines.GetLines(itemId, ways, current, place, [catches], (setup, moment, assume) => MineFishingSource.GetOdds(floor, catches, setup, moment, assume).GetValueOrDefault(itemId)))
            {
                if (line.Line != null)
                    yield return line.Line with { Places = [new MineFloors(MineArea.Mines, floor.Floor, floor.Floor)] };
            }
        }
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the chance to catch each item on a mine floor.</summary>
    /// <param name="floor">The mine floor.</param>
    /// <param name="catches">Everything which can be caught based on the location data.</param>
    /// <param name="setup">The fishing setup.</param>
    /// <param name="moment">The date, time, and weather.</param>
    /// <param name="assume">Whether to assume that other conditions are true or false, instead of checking them now.</param>
    private static Dictionary<string, double> GetOdds(SpecialFish floor, LocationCatches catches, FishingSetup setup, FishingMoment moment, IReadOnlyDictionary<string, bool>? assume)
    {
        Dictionary<string, double> odds = [];
        double left = 1;

        // special fish
        if (!setup.Rod.IsTrainingRod)
        {
            double chance = floor.GetChance(setup);
            Add(floor.FishId, chance);
            left -= chance;

            // other catches
            if (floor.Floor < MineFishingSource.FirstLavaFloor)
            {
                IReadOnlyDictionary<string, double> others = catches.GetOdds(setup, moment, assume)!;
                foreach ((string id, double otherChance) in others)
                    Add(id, left * otherChance);
                Add("(O)168", left * Math.Max(0, 1 - others.Values.Sum())); // default if there's no match
                return odds;
            }
            else
            {
                double jellyChance = left * Math.Clamp(0.05 + setup.Player.LuckLevel * 0.05, 0, 1);
                Add("(O)CaveJelly", jellyChance);
                left -= jellyChance;
            }
        }

        // trash
        foreach (string id in MineFishingSource.Trash)
            Add(id, left / MineFishingSource.Trash.Length);
        return odds;

        void Add(string id, double chance)
        {
            if (chance > 0.0000001) // ignore leftovers from rounding
                odds[id] = odds.GetValueOrDefault(id) + chance;
        }
    }

    /// <summary>A mine floor with water, and the fish which the game tries before any other catch.</summary>
    /// <param name="Floor">The mine floor.</param>
    /// <param name="FishId">The qualified ID of the special fish.</param>
    /// <param name="FishName">The fish's internal name, which the game looks for in the bait name.</param>
    /// <param name="BaseChance">The base chance to catch the fish.</param>
    /// <param name="BonusMultiplier">How much of the bonus for the player's setup to add to the chance.</param>
    private record SpecialFish(int Floor, string FishId, string FishName, double BaseChance, double BonusMultiplier)
    {
        /// <summary>Get the chance to catch the fish.</summary>
        /// <param name="setup">The fishing setup.</param>
        public double GetChance(FishingSetup setup)
        {
            double bonus = 1 + 0.4 * setup.FishingLevel + 0.1 * setup.Depth;
            if (setup.Rod.HasCuriosityLure)
                bonus += 5;
            if (setup.Rod.BaitName.Contains(this.FishName))
                bonus += 10;

            return Math.Clamp(this.BaseChance + this.BonusMultiplier * bonus, 0, 1);
        }
    }
}
