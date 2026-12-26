using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>The requirements to catch a fish in <c>Data/Fish</c>.</summary>
/// <param name="Difficulty">How hard the fish is to catch.</param>
/// <param name="Times">The times when the fish can be caught.</param>
/// <param name="InRain">Whether the fish can be caught when it's raining.</param>
/// <param name="InSun">Whether the fish can be caught when it isn't raining.</param>
/// <param name="MinFishingLevel">The minimum fishing level.</param>
/// <param name="MaxDepth">The distance from land at which the chance is highest.</param>
/// <param name="Chance">The base chance.</param>
/// <param name="DepthMultiplier">The share of the chance which is lost for each tile closer to land than <paramref name="MaxDepth"/>.</param>
/// <remarks>Derived from <see cref="GameLocation.CheckGenericFishRequirements"/>.</remarks>
internal record FishRequirements(int Difficulty, TimeRange[] Times, bool InRain, bool InSun, int MinFishingLevel, int MaxDepth, double Chance, double DepthMultiplier)
{
    /*********
    ** Public methods
    *********/
    /// <summary>Read the requirements for an item, or get <c>null</c> if it has none.</summary>
    /// <param name="itemId">The qualified item ID.</param>
    /// <exception cref="FormatException">The data is invalid.</exception>
    public static FishRequirements? Read(string itemId)
    {
        if (!itemId.StartsWith(ItemRegistry.type_object) || !DataLoader.Fish(Game1.content).TryGetValue(itemId[ItemRegistry.type_object.Length..], out string? rawData))
            return null;

        string[] fields = rawData.Split('/');
        if (ArgUtility.Get(fields, 1) == "trap")
            return null;

        // times
        string[] rawTimes = ArgUtility.SplitBySpace(ArgUtility.Get(fields, 5));
        var times = new List<TimeRange>();
        for (int i = 0; i < rawTimes.Length; i += 2)
        {
            if (!ArgUtility.TryGetInt(rawTimes, i, out int from, out string error) || !ArgUtility.TryGetInt(rawTimes, i + 1, out int to, out error))
                throw new FormatException($"Invalid times for fish '{itemId}': {error}.");
            times.Add(new TimeRange(from, to));
        }

        // other fields
        {
            if (
                !ArgUtility.TryGetInt(fields, 1, out int difficulty, out string error)
                || !ArgUtility.TryGetInt(fields, 12, out int minLevel, out error)
                || !ArgUtility.TryGetInt(fields, 9, out int maxDepth, out error)
                || !ArgUtility.TryGetFloat(fields, 10, out float chance, out error)
                || !ArgUtility.TryGetFloat(fields, 11, out float depthMultiplier, out error)
            )
                throw new FormatException($"Invalid requirements for fish '{itemId}': {error}.");

            string weather = ArgUtility.Get(fields, 7);
            return new FishRequirements(difficulty, times.ToArray(), InRain: weather != "sunny", InSun: weather != "rainy", minLevel, maxDepth, chance, depthMultiplier);
        }
    }

    /// <summary>Get whether the fish can be caught with the player's rod.</summary>
    /// <param name="setup">The player's fishing setup.</param>
    /// <param name="canUseTrainingRod">Whether the location data allows a Training Rod, or <c>null</c> if it depends on the difficulty.</param>
    public bool CanUseRod(FishingSetup setup, bool? canUseTrainingRod)
    {
        return !setup.Rod.IsTrainingRod || (canUseTrainingRod ?? this.Difficulty < 50);
    }

    /// <summary>Get the chance for the fish to bite before any changes for the location.</summary>
    /// <param name="setup">The player's fishing setup.</param>
    /// <param name="curiosityLureBonus">The bonus for the Curiosity Lure in this location, or -1 for the default one.</param>
    /// <param name="isTarget">Whether the bait targets this fish.</param>
    public double GetChance(FishingSetup setup, double curiosityLureBonus, bool isTarget)
    {
        double chance = this.Chance;
        chance -= Math.Max(0, this.MaxDepth - setup.Depth) * this.DepthMultiplier * this.Chance;
        chance += setup.FishingLevel / 50d;
        if (setup.Rod.IsTrainingRod)
            chance *= 1.1;
        chance = Math.Min(chance, 0.9);

        if (chance < 0.25 && setup.Rod.HasCuriosityLure)
        {
            const double max = 0.25;
            const double min = 0.08;
            chance = curiosityLureBonus > -1
                ? chance + curiosityLureBonus
                : (max - min) / max * chance + (max - min) / 2;
        }

        return isTarget
            ? chance * 1.66
            : chance;
    }
}
