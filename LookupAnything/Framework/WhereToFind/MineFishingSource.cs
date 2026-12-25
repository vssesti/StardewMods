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

    /// <summary>The items in <c>Data/Fish</c> which are caught without the fishing minigame.</summary>
    private static readonly string[] CaughtWithoutMinigame = ["(O)152", "(O)153", "(O)157", "(O)CaveJelly", "(O)RiverJelly", "(O)SeaJelly"];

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
    public IEnumerable<FindLine> GetLines(Item item, bool showUncaughtFish)
    {
        string itemId = item.QualifiedItemId;
        if (!showUncaughtFish && ItemRegistry.GetData(itemId)?.ObjectType == "Fish" && !Game1.player.fishCaught.ContainsKey(itemId))
            yield break;

        LocationCatches catches = new("UndergroundMine", this.Mine.Value, this.Reader);
        FishingSetup current = FishingSetup.FromPlayer(Game1.player);
        foreach (SpecialFish floor in MineFishingSource.Floors)
        {
            if (MineFishingSource.GetLine(floor, catches, current, itemId) is { } line)
                yield return line;
        }
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the line for an item on a mine floor, if it can be caught there.</summary>
    /// <param name="floor">The mine floor.</param>
    /// <param name="catches">Everything which can be caught based on the location data.</param>
    /// <param name="current">The fishing setup that the player has now.</param>
    /// <param name="itemId">The qualified item ID.</param>
    private static FindLine? GetLine(SpecialFish floor, LocationCatches catches, FishingSetup current, string itemId)
    {
        // skip if it can't be caught
        bool usesLocationData = floor.Floor < MineFishingSource.FirstLavaFloor;
        bool inLocationData = usesLocationData && catches.CanCatch(itemId);
        if (!inLocationData && itemId != floor.FishId && !MineFishingSource.Trash.Contains(itemId) && (usesLocationData || itemId != "(O)CaveJelly"))
            return null;

        // find the first setup which can catch it
        FishingMoment[] moments = catches.GetMoments();
        SourceCondition[] conditions = inLocationData ? catches.GetConditions(itemId).ToArray() : [];
        foreach (string? assumeFor in new[] { null, itemId })
        {
            foreach (FishingSetup setup in catches.GetSetups(itemId, current))
            {
                (FishingMoment Moment, double Chance)[] odds = moments
                    .Select(moment => (Moment: moment, Chance: MineFishingSource.GetOdds(floor, catches, setup, moment, assumeFor).GetValueOrDefault(itemId)))
                    .Where(p => p.Chance > 0)
                    .ToArray();
                if (odds.Length == 0)
                    continue;

                // get odds now, or the best odds if it's not available now
                FishingMoment now = MineFishingSource.GetCurrentMoment(moments);
                double chance = odds.FirstOrDefault(p => p.Moment == now).Chance;
                bool isHighest = false;
                if (chance <= 0)
                {
                    chance = odds.Max(p => p.Chance);
                    isHighest = chance - odds.Min(p => p.Chance) > 0.000001;
                }

                return new FindLine(
                    Name: I18n.Item_WhereToFind_Fishing(),
                    Places: [new MineFloors(MineArea.Mines, floor.Floor, floor.Floor)],
                    Odds: catches.HasKnownOdds(itemId)
                        ? new FindOdds.Chance(chance, I18n.Item_WhereToFind_Attempt_Cast(), isHighest)
                        : new FindOdds.Unknown(I18n.Item_WhereToFind_Attempt_Cast()),
                    Amount: new FindAmount(1, MineFishingSource.UsesMinigame(itemId) ? setup.MaxFish : 1),
                    Conditions: [
                        .. MineFishingSource.GetMomentText(odds.Select(p => p.Moment).ToArray(), moments),
                        .. conditions.Where(p => p.ShowAlways || (!p.IsMet && assumeFor != null)).Select(p => p.Text),
                        .. setup.Needs
                    ]
                );
            }
        }

        return null;
    }

    /// <summary>Get the chance to catch each item on a mine floor.</summary>
    /// <param name="floor">The mine floor.</param>
    /// <param name="catches">Everything which can be caught based on the location data.</param>
    /// <param name="setup">The fishing setup.</param>
    /// <param name="moment">The date, time, and weather.</param>
    /// <param name="assumeFor">The qualified ID of an item for which to assume that any other conditions are met, if any.</param>
    private static Dictionary<string, double> GetOdds(SpecialFish floor, LocationCatches catches, FishingSetup setup, FishingMoment moment, string? assumeFor)
    {
        Dictionary<string, double> odds = [];
        double left = 1;

        // special fish
        if (!setup.IsTrainingRod)
        {
            double chance = floor.GetChance(setup);
            Add(floor.FishId, chance);
            left -= chance;

            // other catches
            if (floor.Floor < MineFishingSource.FirstLavaFloor)
            {
                Dictionary<string, double> others = catches.GetOdds(setup, moment, assumeFor);
                foreach ((string id, double otherChance) in others)
                    Add(id, left * otherChance);
                Add("(O)168", left * Math.Max(0, 1 - others.Values.Sum())); // default if there's no match
                return odds;
            }
            else
            {
                double jellyChance = left * Math.Clamp(0.05 + Game1.player.LuckLevel * 0.05, 0, 1);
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

    /// <summary>Get the moment in a list which matches the current date, time, and weather.</summary>
    /// <param name="moments">The possible moments.</param>
    private static FishingMoment GetCurrentMoment(FishingMoment[] moments)
    {
        int time = moments.Select(p => p.Time).Where(p => p <= Game1.timeOfDay).DefaultIfEmpty(TimeRange.DayStart).Max();
        return new FishingMoment(Game1.season, Game1.isRaining, time);
    }

    /// <summary>Get the display text for the seasons, weather, and times when an item can be caught, except those which don't matter.</summary>
    /// <param name="available">When the item can be caught.</param>
    /// <param name="all">All possible moments.</param>
    private static IEnumerable<string> GetMomentText(FishingMoment[] available, FishingMoment[] all)
    {
        // seasons
        Season[] seasons = SpawnConditions.AllSeasons.Where(season => available.Any(p => p.Season == season)).ToArray();
        if (seasons.Length < SpawnConditions.AllSeasons.Length)
            yield return SpawnConditions.GetSeasonText(seasons);

        // weather
        bool[] weathers = available.Select(p => p.IsRaining).Distinct().ToArray();
        if (weathers.Length == 1)
            yield return SpawnConditions.GetWeatherText(rain: weathers[0]);

        // times
        int[] times = all.Select(p => p.Time).Distinct().OrderBy(p => p).ToArray();
        if (times.Any(time => available.All(p => p.Time != time)))
        {
            var ranges = new List<TimeRange>();
            for (int i = 0; i < times.Length; i++)
            {
                if (available.All(p => p.Time != times[i]))
                    continue;

                int end = i + 1 < times.Length ? times[i + 1] : TimeRange.DayEnd;
                if (ranges.LastOrDefault() is { } last && last.To == times[i])
                    ranges[^1] = last with { To = end };
                else
                    ranges.Add(new TimeRange(times[i], end));
            }
            yield return SpawnConditions.GetTimeText(ranges);
        }
    }

    /// <summary>Get whether an item is caught with the fishing minigame, which some baits need to catch more than one.</summary>
    /// <param name="itemId">The qualified item ID.</param>
    private static bool UsesMinigame(string itemId)
    {
        return !MineFishingSource.CaughtWithoutMinigame.Contains(itemId) && FishRequirements.Read(itemId) != null;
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
            if (setup.HasCuriosityLure)
                bonus += 5;
            if (setup.BaitName.Contains(this.FishName))
                bonus += 10;

            return Math.Clamp(this.BaseChance + this.BonusMultiplier * bonus, 0, 1);
        }
    }
}
