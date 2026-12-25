using System;
using System.Collections.Generic;
using System.Linq;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>An entry in a location's fish data.</summary>
/// <param name="Precedence">The order in which the game tries the entry. Entries with the same value are tried in a random order.</param>
/// <param name="Items">The chance that the entry catches each item if the game tries it.</param>
internal record CatchEntry(int Precedence, (string Id, double Chance)[] Items);

/// <summary>Calculates the exact odds of each catch.</summary>
/// <remarks>Derived from <see cref="StardewValley.GameLocation.GetFishFromLocationData(string, Microsoft.Xna.Framework.Vector2, int, StardewValley.Farmer, bool, bool, StardewValley.GameLocation)"/>.</remarks>
internal static class CatchOdds
{
    /*********
    ** Fields
    *********/
    /// <summary>The number of other catches which the game skips when the player uses bait for a specific fish.</summary>
    private const int MaxSkips = 2;

    /// <summary>The times and weights with which to average a polynomial over the times between 0 and 1, by the number of times.</summary>
    private static readonly Dictionary<int, (double Time, double Weight)[]> StepsByCount = [];


    /*********
    ** Public methods
    *********/
    /// <summary>Get the chance that one cast catches each item. If the chances add up to less than one, the game doesn't find any match in the remaining cases.</summary>
    /// <param name="entries">The entries to try, whose chances are independent.</param>
    /// <param name="targetId">The qualified ID of the fish which the bait targets, if any.</param>
    /// <param name="tries">The number of times to try each entry if nothing was caught.</param>
    public static Dictionary<string, double> Calculate(IReadOnlyCollection<CatchEntry> entries, string? targetId, int tries)
    {
        // give each item an index
        List<string> ids = [];
        Dictionary<string, int> indexes = [];
        Entry[][] groups = entries
            .GroupBy(p => p.Precedence)
            .OrderBy(p => p.Key)
            .Select(group => group
                .Select(entry => new Entry(Array.ConvertAll(entry.Items, item => GetIndex(item.Id)), Array.ConvertAll(entry.Items, item => item.Chance)))
                .ToArray()
            )
            .ToArray();
        int target = targetId != null ? GetIndex(targetId) : -1;

        // calculate
        State state = new(ids.Count, target);
        Group[] groupChances = Array.ConvertAll(groups, group => CatchOdds.GetGroup(group, target));
        for (int i = 0; i < tries; i++)
        {
            foreach (Group group in groupChances)
                CatchOdds.TryGroup(group, state);
        }

        // get odds
        Dictionary<string, double> odds = new(ids.Count);
        for (int i = 0; i < ids.Count; i++)
        {
            double chance = state.Odds[i];
            for (int skipped = 0; skipped <= CatchOdds.MaxSkips; skipped++)
                chance += state.FirstSkipped[skipped, i];
            if (chance > 0)
                odds[ids[i]] = chance;
        }
        return odds;

        int GetIndex(string id)
        {
            if (!indexes.TryGetValue(id, out int index))
            {
                indexes[id] = index = ids.Count;
                ids.Add(id);
            }
            return index;
        }
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the chances for a group of entries which are tried in a random order.</summary>
    /// <param name="entries">The entries in the group.</param>
    /// <param name="target">The index of the item which the bait targets, or -1 if there's none.</param>
    /// <remarks>
    ///   A random order is the same as giving each entry a random time between 0 and 1. For an entry at time x, each other
    ///   entry comes earlier with chance x, so the other entries are independent of each other. Averaging over x gives the
    ///   exact odds. The number of skipped catches is tracked with a polynomial, where the factor for zⁿ is the chance of n skips.
    /// </remarks>
    private static Group GetGroup(Entry[] entries, int target)
    {
        // get the chance that each entry catches something else than the target, or nothing
        int count = entries.Length;
        double[] other = new double[count];
        double[] nothing = new double[count];
        double[] minusCaught = new double[count];
        double[] skips = [1, 0, 0];
        for (int i = 0; i < count; i++)
        {
            double caught = 0;
            for (int j = 0; j < entries[i].Items.Length; j++)
            {
                caught += entries[i].Chances[j];
                if (entries[i].Items[j] != target)
                    other[i] += entries[i].Chances[j];
            }
            nothing[i] = Math.Max(0, 1 - caught);
            minusCaught[i] = nothing[i] - 1;
            CatchOdds.AddEntry(skips, nothing[i], target >= 0 ? other[i] : 0);
        }

        // get the chances for the other entries
        double[] none = new double[count];
        double[] one = new double[count];
        Array.Fill(one, 1);
        return new Group(
            entries,
            Skips: skips,
            SkipsBefore: CatchOdds.GetAverageSkips(one, minusCaught, none, other),
            SkipsAfter: target >= 0 ? CatchOdds.GetAverageSkips(nothing, none, other, Array.ConvertAll(other, p => -p)) : []
        );
    }

    /// <summary>Try a group of entries.</summary>
    /// <param name="group">The entries to try.</param>
    /// <param name="state">The chances to update.</param>
    private static void TryGroup(Group group, State state)
    {
        const int size = CatchOdds.MaxSkips + 1;
        double[] reached = state.Reached;

        // get the chance to catch something
        for (int i = 0; i < group.Entries.Length; i++)
        {
            double catchTarget = 0;
            double catchOther = 0;
            for (int skipped = 0; skipped <= CatchOdds.MaxSkips; skipped++)
            {
                int left = CatchOdds.MaxSkips - skipped;
                for (int skips = 0; skips <= left; skips++)
                    catchTarget += reached[skipped] * group.SkipsBefore[i * size + skips];
                catchOther += reached[skipped] * group.SkipsBefore[i * size + left];
            }

            (int[] items, double[] chances) = group.Entries[i];
            for (int j = 0; j < items.Length; j++)
                state.Odds[items[j]] += chances[j] * (items[j] == state.Target ? catchTarget : catchOther);
        }

        // get the chance that each catch is the first of the skipped ones
        if (state.Target >= 0)
        {
            double[,] nextFirstSkipped = new double[size, state.Odds.Length];
            for (int skipped = 0; skipped <= CatchOdds.MaxSkips; skipped++)
            {
                for (int skips = 0; skipped + skips <= CatchOdds.MaxSkips; skips++)
                {
                    for (int item = 0; item < state.Odds.Length; item++)
                        nextFirstSkipped[skipped + skips, item] += state.FirstSkipped[skipped, item] * group.Skips[skips];
                }
            }

            for (int i = 0; i < group.Entries.Length; i++)
            {
                (int[] items, double[] chances) = group.Entries[i];
                for (int j = 0; j < items.Length; j++)
                {
                    if (items[j] == state.Target)
                        continue;
                    for (int skips = 1; skips <= CatchOdds.MaxSkips; skips++)
                        nextFirstSkipped[skips, items[j]] += reached[0] * chances[j] * group.SkipsAfter[i * size + skips - 1];
                }
            }

            state.FirstSkipped = nextFirstSkipped;
        }

        // get the chance to continue
        double[] nextReached = new double[size];
        for (int skipped = 0; skipped <= CatchOdds.MaxSkips; skipped++)
        {
            for (int skips = 0; skipped + skips <= CatchOdds.MaxSkips; skips++)
                nextReached[skipped + skips] += reached[skipped] * group.Skips[skips];
        }
        state.Reached = nextReached;
    }

    /// <summary>For each entry, get the chance of each number of skipped catches among the other entries, averaged over the time when the entry is tried.</summary>
    /// <param name="nothing">The chance that each entry does nothing at time 0.</param>
    /// <param name="nothingChange">How much that chance changes until time 1.</param>
    /// <param name="skip">The chance that each entry's catch is skipped at time 0.</param>
    /// <param name="skipChange">How much that chance changes until time 1.</param>
    /// <returns>Returns the chances for no skips, one skip, and two skips for each entry.</returns>
    private static double[] GetAverageSkips(double[] nothing, double[] nothingChange, double[] skip, double[] skipChange)
    {
        int count = nothing.Length;
        double[] average = new double[count * 3];
        double[] before = new double[count * 3]; // the chances among the entries which are listed before each one

        foreach ((double time, double weight) in CatchOdds.GetSteps(count))
        {
            // multiply the entries from first to last
            (double a, double b, double c) = (1, 0, 0);
            for (int i = 0, index = 0; i < count; i++, index += 3)
            {
                before[index] = a;
                before[index + 1] = b;
                before[index + 2] = c;

                double nothingNow = nothing[i] + nothingChange[i] * time;
                double skipNow = skip[i] + skipChange[i] * time;
                c = c * nothingNow + b * skipNow;
                b = b * nothingNow + a * skipNow;
                a *= nothingNow;
            }

            // then from last to first, and combine both sides of each entry
            (a, b, c) = (1, 0, 0);
            for (int i = count - 1, index = i * 3; i >= 0; i--, index -= 3)
            {
                double before0 = before[index];
                double before1 = before[index + 1];
                average[index] += weight * before0 * a;
                average[index + 1] += weight * (before0 * b + before1 * a);
                average[index + 2] += weight * (before0 * c + before1 * b + before[index + 2] * a);

                double nothingNow = nothing[i] + nothingChange[i] * time;
                double skipNow = skip[i] + skipChange[i] * time;
                c = c * nothingNow + b * skipNow;
                b = b * nothingNow + a * skipNow;
                a *= nothingNow;
            }
        }

        return average;
    }

    /// <summary>Add an entry to the chance of each number of skipped catches.</summary>
    /// <param name="chances">The chances to update.</param>
    /// <param name="nothing">The chance that the entry does nothing.</param>
    /// <param name="skip">The chance that the entry's catch is skipped.</param>
    private static void AddEntry(double[] chances, double nothing, double skip)
    {
        chances[2] = chances[2] * nothing + chances[1] * skip;
        chances[1] = chances[1] * nothing + chances[0] * skip;
        chances[0] *= nothing;
    }

    /// <summary>Get the times and weights which give the exact average over the times between 0 and 1 for a group of entries.</summary>
    /// <param name="entries">The number of entries. The value to average is a polynomial with a lower degree than this.</param>
    /// <remarks>This is Gauss-Legendre quadrature, which is exact for polynomials with a degree below twice the number of times.</remarks>
    private static (double Time, double Weight)[] GetSteps(int entries)
    {
        int count = (entries + 1) / 2;
        if (!CatchOdds.StepsByCount.TryGetValue(count, out (double, double)[]? steps))
        {
            steps = new (double, double)[count];
            for (int i = 0; i < count; i++)
            {
                // find a root of the Legendre polynomial with Newton's method
                double x = Math.Cos(Math.PI * (i + 0.75) / (count + 0.5));
                double slope = 0;
                for (int iteration = 0; iteration < 10; iteration++)
                {
                    (double last, double value) = (1, x);
                    for (int degree = 2; degree <= count; degree++)
                        (last, value) = (value, ((2 * degree - 1) * x * value - (degree - 1) * last) / degree);
                    slope = count * (x * value - last) / (x * x - 1);
                    x -= value / slope;
                }

                steps[i] = ((x + 1) / 2, 1 / ((1 - x * x) * slope * slope));
            }
            CatchOdds.StepsByCount[count] = steps;
        }

        return steps;
    }


    /*********
    ** Private types
    *********/
    /// <summary>An entry to try.</summary>
    /// <param name="Items">The index of each item it can catch.</param>
    /// <param name="Chances">The chance to catch each item if the game tries the entry.</param>
    private record Entry(int[] Items, double[] Chances);

    /// <summary>A group of entries which are tried in a random order.</summary>
    /// <param name="Entries">The entries in the group.</param>
    /// <param name="Skips">The chance that nothing is caught, for each number of skipped catches.</param>
    /// <param name="SkipsBefore">For each entry, the chance to reach it for each number of skipped catches.</param>
    /// <param name="SkipsAfter">For each entry, the chance that nothing is caught after it for each number of skipped catches, if none was skipped before it.</param>
    private record Group(Entry[] Entries, double[] Skips, double[] SkipsBefore, double[] SkipsAfter);

    /// <summary>The chances up to a point in the list of entries.</summary>
    private class State
    {
        /// <summary>The index of the item which the bait targets, or -1 if there's none.</summary>
        public int Target { get; }

        /// <summary>The chance that each item was caught.</summary>
        public double[] Odds { get; }

        /// <summary>The chance to reach this point with nothing caught, for each number of skipped catches. Without a target, nothing is skipped.</summary>
        public double[] Reached { get; set; } = new double[CatchOdds.MaxSkips + 1];

        /// <summary>The same chance split by the first skipped catch, which the game uses if it finds nothing else.</summary>
        public double[,] FirstSkipped { get; set; }

        /// <summary>Construct an instance.</summary>
        /// <param name="items">The number of different items.</param>
        /// <param name="target">The index of the item which the bait targets, or -1 if there's none.</param>
        public State(int items, int target)
        {
            this.Target = target;
            this.Odds = new double[items];
            this.FirstSkipped = new double[CatchOdds.MaxSkips + 1, items];
            this.Reached[target >= 0 ? 0 : CatchOdds.MaxSkips] = 1;
        }
    }
}
