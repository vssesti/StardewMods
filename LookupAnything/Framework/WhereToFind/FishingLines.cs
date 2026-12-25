using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using StardewValley;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>Gets the chance to catch an item.</summary>
/// <param name="setup">The fishing setup.</param>
/// <param name="moment">The date, time, and weather.</param>
/// <param name="assume">Whether to assume that other conditions are true or false, instead of checking them now.</param>
/// <returns>Returns the chance, or <c>null</c> if the game never tries the item.</returns>
internal delegate double? GetCatchChance(FishingSetup setup, FishingMoment moment, IReadOnlyDictionary<string, bool>? assume);

/// <summary>A line for an item which can be caught in one place.</summary>
/// <param name="Line">The line to show, or <c>null</c> if the game always catches something else first.</param>
/// <param name="FestivalId">The ID of the passive festival which makes it available, if any.</param>
/// <param name="IsNow">Whether the odds are for the current moment and the player's current rod.</param>
internal record FishingLine(FindLine? Line, string? FestivalId, bool IsNow = false);

/// <summary>Builds the lines for items which can be caught by fishing.</summary>
internal static class FishingLines
{
    /*********
    ** Fields
    *********/
    /// <summary>The items in <c>Data/Fish</c> which are caught without the fishing minigame.</summary>
    private static readonly string[] CaughtWithoutMinigame = ["(O)152", "(O)153", "(O)157", "(O)CaveJelly", "(O)RiverJelly", "(O)SeaJelly"];


    /*********
    ** Public methods
    *********/
    /// <summary>Get whether the player doesn't want to see where to catch an item.</summary>
    /// <param name="itemId">The qualified item ID.</param>
    /// <param name="showUncaughtFish">Whether to show where to catch a fish which the player hasn't caught yet.</param>
    public static bool IsHidden(string itemId, bool showUncaughtFish)
    {
        return !showUncaughtFish && ItemRegistry.GetData(itemId)?.ObjectType == "Fish" && !Game1.player.fishCaught.ContainsKey(itemId);
    }

    /// <summary>Get the lines for an item in one place: one for normal days, and one for each passive festival which has its own entry for the item.</summary>
    /// <param name="itemId">The qualified item ID.</param>
    /// <param name="ways">The ways to catch the item based on the location data. This can be empty if it's only in the game's code.</param>
    /// <param name="current">The fishing setup that the player has now.</param>
    /// <param name="place">The place where the player is fishing.</param>
    /// <param name="catches">Everything which can be caught there based on the location data.</param>
    /// <param name="getChance">Get the chance to catch the item.</param>
    public static IEnumerable<FishingLine> GetLines(string itemId, CatchWay[] ways, FishingSetup current, FishingPlace place, LocationCatches[] catches, GetCatchChance getChance)
    {
        // already caught
        if (ways.Length > 0 && ways.All(p => p.IsSpent))
        {
            string[] once = ways.SelectMany(p => p.Conditions).Where(p => p.IsOnce).Select(p => p.Text).Distinct().ToArray();
            yield return new FishingLine(new FindLine(I18n.Item_WhereToFind_Fishing(), [place.Name], new FindOdds.AlreadyCaught(), FindAmount.One, once), null);
            yield break;
        }
        if (ways.Length > 0 && !ways.Any(p => p.IsPossible))
            yield break;

        // get festivals with their own line
        PassiveFestival[] festivals = place.Festival is null
            ? ways.SelectMany(p => p.Festivals).Distinct().Select(PassiveFestival.Get).OfType<PassiveFestival>().ToArray()
            : [];
        foreach (PassiveFestival? festival in festivals.Prepend(null))
        {
            FishingMoments moments = place.GetMoments(catches, festival);
            bool ignoresFestival = festival is null && festivals.Any(p => p.IsToday());
            if (ignoresFestival && moments.Now != null)
                moments = moments with { Now = moments.Now with { Festivals = moments.Now.Festivals.Except(festivals.Select(p => p.Id)).ToArray() } };

            if (FishingLines.GetLine(itemId, ways, current, place, moments, catches, festival, getChance) is { } line)
                yield return line with { IsNow = line.IsNow && !ignoresFestival };
        }
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the line for an item in one place, using the first way in which the player can catch it.</summary>
    /// <param name="itemId">The qualified item ID.</param>
    /// <param name="ways">The ways to catch the item based on the location data.</param>
    /// <param name="current">The fishing setup that the player has now.</param>
    /// <param name="place">The place where the player is fishing.</param>
    /// <param name="moments">When the player can fish there.</param>
    /// <param name="catches">Everything which can be caught there based on the location data.</param>
    /// <param name="festival">The passive festival to show, or <c>null</c> for any other day.</param>
    /// <param name="getChance">Get the chance to catch the item.</param>
    private static FishingLine? GetLine(string itemId, CatchWay[] ways, FishingSetup current, FishingPlace place, FishingMoments moments, LocationCatches[] catches, PassiveFestival? festival, GetCatchChance getChance)
    {
        ways = ways
            .Where(way => way.IsPossible && (place.Festival != null || way.Festivals.All(id => id == festival?.Id)))
            .ToArray();
        if (festival != null && !ways.Any(way => way.Festivals.Contains(festival.Id)))
            return null;

        // group the moments which have the same odds
        FishingMoment[][] groups = moments.Possible
            .GroupBy(moment =>
            {
                StringBuilder key = new();
                foreach (LocationCatches part in catches)
                    part.AddMomentKey(moment, key);
                return key.ToString();
            })
            .Select(p => p.ToArray())
            .ToArray();

        bool isTried = false;
        FishingSetup[] setups = FishingLines.GetSetups(ways, current).ToArray();
        foreach (Dictionary<string, bool>? assume in FishingLines.GetAssumptions(ways, setups))
        {
            foreach (FishingSetup setup in setups)
            {
                CatchWay[] usedWays = ways.Where(way => way.AllowsSetup(setup) && way.GetConditions(setup).All(p => p.IsMetIf(assume))).ToArray();
                if (ways.Length > 0 && usedWays.Length == 0)
                    continue;

                double? now = moments.Now != null ? getChance(setup, moments.Now, assume) : null;
                (FishingMoment[] Moments, double Chance)[] odds = groups
                    .Select(group => (Moments: group, Chance: getChance(setup, group[0], assume)))
                    .Where(p => p.Chance.HasValue)
                    .Select(p => (p.Moments, p.Chance!.Value))
                    .ToArray();
                isTried = isTried || now.HasValue || odds.Length > 0;
                odds = odds.Where(p => p.Chance > 0).ToArray();
                if (odds.Length == 0 && now is not > 0)
                    continue;

                // get odds now, or the best odds if it's not available now
                double chance = now ?? 0;
                bool isHighest = false;
                if (chance <= 0)
                {
                    chance = odds.Max(p => p.Chance);
                    isHighest = chance - odds.Min(p => p.Chance) > 0.000001;
                }

                string attempt = I18n.Item_WhereToFind_Attempt_Cast();
                return new FishingLine(
                    new FindLine(
                        Name: I18n.Item_WhereToFind_Fishing(),
                        Places: [place.Name],
                        Odds: usedWays.All(p => p.IsKnown)
                            ? new FindOdds.Chance(chance, attempt, isHighest)
                            : new FindOdds.Unknown(attempt),
                        Amount: new FindAmount(1, FishingLines.UsesMinigame(itemId) ? setup.GetMaxFish(usedWays.Any(p => p.IsBossFish)) : 1),
                        Conditions: [
                            .. (festival ?? place.Festival) is { } during ? [during.GetText()] : Array.Empty<string>(),
                            .. moments.GetText(odds.SelectMany(p => p.Moments).ToArray()),
                            .. FishingLines.GetConditionText(usedWays, setup),
                            .. setup.Needs
                        ]
                    ),
                    festival?.Id,
                    IsNow: now is > 0 && assume is null && setup == (object)current
                );
            }
        }

        return isTried
            ? new FishingLine(null, festival?.Id)
            : null;
    }

    /// <summary>Get the conditions to assume, starting with none and then those needed for each way to catch an item.</summary>
    /// <param name="ways">The ways to catch the item.</param>
    /// <param name="setups">The setups to try.</param>
    private static IEnumerable<Dictionary<string, bool>?> GetAssumptions(CatchWay[] ways, FishingSetup[] setups)
    {
        yield return null;

        HashSet<string> found = [];
        foreach (SourceCondition[] conditions in ways.SelectMany(way => setups.Where(way.AllowsSetup).Select(way.GetConditions).Distinct()))
        {
            SourceCondition[] unmet = conditions.Where(p => !p.IsMet && p.Query != null).ToArray();
            if (unmet.Length > 0 && found.Add(string.Join('\n', unmet.Select(p => $"{p.IsNegated} {p.Query}"))))
                yield return unmet.DistinctBy(p => p.Query).ToDictionary(p => p.Query!, p => !p.IsNegated);
        }
    }

    /// <summary>Get the different setups to try for an item, starting with the one that the player has now.</summary>
    /// <param name="ways">The ways to catch the item.</param>
    /// <param name="current">The setup that the player has now.</param>
    private static IEnumerable<FishingSetup> GetSetups(CatchWay[] ways, FishingSetup current)
    {
        // current or plain rod
        FishingSetup plain = current.WithPlainRod();
        FishingSetup[] rods = current.IsPlainRod ? [current] : [current, plain];
        foreach (FishingSetup setup in rods)
            yield return setup;

        // changes needed for this item
        foreach (CatchWay way in ways.OrderBy(p => p.RequireMagicBait).ThenBy(p => p.MinFishingLevel))
        {
            int depth = Math.Min(current.Depth, way.MaxDepth);
            int level = way.MinFishingLevel;
            if (depth == current.Depth && level <= current.FishingLevel && !way.RequireMagicBait)
                continue;

            foreach (FishingSetup setup in way.RequireMagicBait ? [plain.WithMagicBait()] : rods)
            {
                yield return level > current.FishingLevel
                    ? setup with { Depth = depth, FishingLevel = level, Needs = [.. setup.Needs, I18n.Item_WhereToFind_Condition_FishingLevel(level: level)] }
                    : setup with { Depth = depth };
            }
        }
    }

    /// <summary>Get the display text for the conditions which apply to every way to catch an item, if they aren't met now or should always be mentioned.</summary>
    /// <param name="ways">The ways to catch the item which are used for the odds.</param>
    /// <param name="setup">The fishing setup.</param>
    private static IEnumerable<string> GetConditionText(CatchWay[] ways, FishingSetup setup)
    {
        return ways
            .SelectMany(p => p.GetConditions(setup))
            .Where(condition => (condition.ShowAlways || !condition.IsMet) && ways.All(way => way.GetConditions(setup).Any(p => p.Text == condition.Text)))
            .OrderBy(p => p.IsOnce)
            .Select(p => p.Text)
            .Distinct();
    }

    /// <summary>Get whether an item is caught with the fishing minigame, which some baits need to catch more than one.</summary>
    /// <param name="itemId">The qualified item ID.</param>
    private static bool UsesMinigame(string itemId)
    {
        return !FishingLines.CaughtWithoutMinigame.Contains(itemId) && FishRequirements.Read(itemId) != null;
    }
}
