using System;
using System.Collections.Generic;
using System.Linq;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>An entry in a location's fish data.</summary>
/// <param name="Precedence">The order in which the game tries the entry. Entries with the same value are tried in a random order.</param>
/// <param name="Items">The chance that the entry catches each item if the game tries it.</param>
/// <param name="SeededChance">If set, a chance to try the entry which uses a random number based on the number of fish caught. That number is the same for every entry and every time the entry is tried in one cast.</param>
internal record CatchEntry(int Precedence, Dictionary<string, double> Items, double? SeededChance = null);

/// <summary>Calculates the exact odds of each catch.</summary>
/// <remarks>Derived from <see cref="StardewValley.GameLocation.GetFishFromLocationData(string, Microsoft.Xna.Framework.Vector2, int, StardewValley.Farmer, bool, bool, StardewValley.GameLocation)"/>.</remarks>
internal static class CatchOdds
{
    /*********
    ** Fields
    *********/
    /// <summary>The number of other catches which the game skips when the player uses bait for a specific fish.</summary>
    private const int MaxSkips = 2;

    /// <summary>The number of steps with which to average over the random order.</summary>
    private const int Steps = 100;


    /*********
    ** Public methods
    *********/
    /// <summary>Get the chance that one cast catches each item. If the chances add up to less than one, the game doesn't find any match in the remaining cases.</summary>
    /// <param name="entries">The entries to try.</param>
    /// <param name="targetId">The qualified ID of the fish which the bait targets, if any.</param>
    /// <param name="tries">The number of times to try each entry if nothing was caught.</param>
    public static Dictionary<string, double> Calculate(IReadOnlyCollection<CatchEntry> entries, string? targetId, int tries)
    {
        Dictionary<string, double> odds = [];

        // handle each possible outcome for the shared random number
        double[] thresholds = entries
            .Select(p => Math.Clamp(p.SeededChance ?? 1, 0, 1))
            .Append(1)
            .Where(p => p > 0)
            .Distinct()
            .OrderBy(p => p)
            .ToArray();
        double previous = 0;
        foreach (double threshold in thresholds)
        {
            CatchOdds.AddOdds(
                odds,
                entries.Where(p => p.SeededChance is null || p.SeededChance >= threshold),
                targetId,
                tries,
                weight: threshold - previous
            );
            previous = threshold;
        }

        return odds;
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Add the odds for a set of entries whose chances are independent.</summary>
    /// <param name="odds">The odds to update.</param>
    /// <param name="entries">The entries to try.</param>
    /// <param name="targetId">The qualified ID of the fish which the bait targets, if any.</param>
    /// <param name="tries">The number of times to try each entry if nothing was caught.</param>
    /// <param name="weight">The chance that this set applies.</param>
    private static void AddOdds(Dictionary<string, double> odds, IEnumerable<CatchEntry> entries, string? targetId, int tries, double weight)
    {
        CatchEntry[][] groups = entries.GroupBy(p => p.Precedence).OrderBy(p => p.Key).Select(p => p.ToArray()).ToArray();

        // The chance to reach the current entry with nothing caught, for each number of skipped catches. Without a target, nothing is skipped.
        double[] reached = new double[CatchOdds.MaxSkips + 1];
        reached[targetId is null ? CatchOdds.MaxSkips : 0] = weight;

        // The same chance split by the first skipped catch, which the game uses if it finds nothing else.
        Dictionary<string, double>[] firstSkipped = Enumerable.Range(0, CatchOdds.MaxSkips + 1).Select(_ => new Dictionary<string, double>()).ToArray();

        for (int i = 0; i < tries; i++)
        {
            foreach (CatchEntry[] group in groups)
                CatchOdds.TryGroup(odds, group, targetId, ref reached, ref firstSkipped);
        }

        foreach ((string id, double chance) in firstSkipped.SelectMany(p => p))
            CatchOdds.Add(odds, id, chance);
    }

    /// <summary>Try a group of entries in a random order.</summary>
    /// <param name="odds">The odds to update.</param>
    /// <param name="group">The entries to try.</param>
    /// <param name="targetId">The qualified ID of the fish which the bait targets, if any.</param>
    /// <param name="reached">The chance to reach the group, for each number of skipped catches.</param>
    /// <param name="firstSkipped">The chance to reach the group, for each number of skipped catches and the first skipped catch.</param>
    /// <remarks>
    ///   A random order is the same as giving each entry a random time between 0 and 1. For an entry at time x, each other
    ///   entry comes earlier with chance x, so the other entries are independent of each other. Averaging over x gives the
    ///   exact odds. The number of skipped catches is tracked with a polynomial, where the factor for zⁿ is the chance of n skips.
    /// </remarks>
    private static void TryGroup(Dictionary<string, double> odds, CatchEntry[] group, string? targetId, ref double[] reached, ref Dictionary<string, double>[] firstSkipped)
    {
        // get the chance that each entry catches the target or something else
        double[] target = group.Select(entry => targetId != null ? entry.Items.GetValueOrDefault(targetId) : 0).ToArray();
        double[] other = group.Select((entry, i) => Math.Max(0, entry.Items.Values.Sum() - target[i])).ToArray();

        double[] nextReached = new double[reached.Length];
        Dictionary<string, double>[] nextFirstSkipped = reached.Select(_ => new Dictionary<string, double>()).ToArray();

        for (int i = 0; i < group.Length; i++)
        {
            // average over the time when this entry is tried
            double[] skippedBefore = new double[reached.Length];
            double[] skippedAfter = new double[reached.Length];
            for (int step = 0; step < CatchOdds.Steps; step++)
            {
                double time = (step + 0.5) / CatchOdds.Steps;
                double[] before = CatchOdds.GetSkips(group.Length, i, j => 1 - (target[j] + other[j]) * time, j => other[j] * time);
                double[] after = CatchOdds.GetSkips(group.Length, i, j => 1 - target[j] - other[j], j => other[j] * (1 - time));
                for (int skips = 0; skips < reached.Length; skips++)
                {
                    skippedBefore[skips] += before[skips] / CatchOdds.Steps;
                    skippedAfter[skips] += after[skips] / CatchOdds.Steps;
                }
            }

            // get the chance to catch something
            double catchTarget = 0;
            double catchOther = 0;
            for (int skipped = 0; skipped <= CatchOdds.MaxSkips; skipped++)
            {
                int left = CatchOdds.MaxSkips - skipped;
                catchTarget += reached[skipped] * skippedBefore.Take(left + 1).Sum();
                catchOther += reached[skipped] * skippedBefore[left];
            }
            foreach ((string id, double chance) in group[i].Items)
                CatchOdds.Add(odds, id, chance * (id == targetId ? catchTarget : catchOther));

            // get the chance that this is the first of the skipped catches
            for (int skips = 1; skips <= CatchOdds.MaxSkips; skips++)
            {
                foreach ((string id, double chance) in group[i].Items)
                {
                    if (id != targetId)
                        CatchOdds.Add(nextFirstSkipped[skips], id, reached[0] * chance * skippedAfter[skips - 1]);
                }
            }
        }

        // get the chance to continue
        double[] skipsInGroup = CatchOdds.GetSkips(group.Length, -1, j => 1 - target[j] - other[j], j => other[j]);
        for (int skipped = 0; skipped <= CatchOdds.MaxSkips; skipped++)
        {
            for (int skips = 0; skipped + skips <= CatchOdds.MaxSkips; skips++)
            {
                nextReached[skipped + skips] += reached[skipped] * skipsInGroup[skips];
                foreach ((string id, double chance) in firstSkipped[skipped])
                    CatchOdds.Add(nextFirstSkipped[skipped + skips], id, chance * skipsInGroup[skips]);
            }
        }

        reached = nextReached;
        firstSkipped = nextFirstSkipped;
    }

    /// <summary>Get the chance of each number of skipped catches among a group of entries.</summary>
    /// <param name="count">The number of entries.</param>
    /// <param name="except">The index of the entry to ignore.</param>
    /// <param name="getNothing">Get the chance that an entry does nothing.</param>
    /// <param name="getSkip">Get the chance that an entry's catch is skipped.</param>
    private static double[] GetSkips(int count, int except, Func<int, double> getNothing, Func<int, double> getSkip)
    {
        double[] chances = new double[CatchOdds.MaxSkips + 1];
        chances[0] = 1;

        for (int i = 0; i < count; i++)
        {
            if (i == except)
                continue;

            double nothing = Math.Max(0, getNothing(i));
            double skip = getSkip(i);
            for (int skips = CatchOdds.MaxSkips; skips >= 0; skips--)
                chances[skips] = chances[skips] * nothing + (skips > 0 ? chances[skips - 1] * skip : 0);
        }

        return chances;
    }

    /// <summary>Add a chance to a set of odds.</summary>
    /// <param name="odds">The odds to update.</param>
    /// <param name="id">The qualified item ID.</param>
    /// <param name="chance">The chance to add.</param>
    private static void Add(Dictionary<string, double> odds, string id, double chance)
    {
        odds[id] = odds.GetValueOrDefault(id) + chance;
    }
}
