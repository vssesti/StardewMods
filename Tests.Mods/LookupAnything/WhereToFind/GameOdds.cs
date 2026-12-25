using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>The items which the game's own code gave over many attempts.</summary>
internal class GameOdds
{
    /*********
    ** Fields
    *********/
    /// <summary>The number of attempts.</summary>
    private readonly int Attempts;

    /// <summary>How often each item was received, and the lowest and highest amount.</summary>
    private readonly Dictionary<string, (int Count, int Min, int Max)> Items = [];

    /// <summary>How many times more attempts to run than usual.</summary>
    private static readonly double Effort = double.TryParse(Environment.GetEnvironmentVariable("WHERE_TO_FIND_EFFORT"), out double effort) ? effort : 1;


    /*********
    ** Public methods
    *********/
    /// <summary>Run the game's own code.</summary>
    /// <param name="attempts">The number of attempts.</param>
    /// <param name="attempt">Run one attempt, and get the items it gave.</param>
    public GameOdds(int attempts, Func<int, IEnumerable<(string ItemId, int Count)>> attempt)
    {
        this.Attempts = (int)(attempts * GameOdds.Effort);
        for (int i = 0; i < this.Attempts; i++)
        {
            foreach (var group in attempt(i).GroupBy(p => p.ItemId))
            {
                int count = group.Sum(p => p.Count);
                (int hits, int min, int max) = this.Items.GetValueOrDefault(group.Key, (0, int.MaxValue, 0));
                this.Items[group.Key] = (hits + 1, Math.Min(min, count), Math.Max(max, count));
            }
        }
    }

    /// <summary>Check that the row shows the same items, odds, and amounts.</summary>
    /// <param name="source">A name for the source in the test output.</param>
    /// <param name="lines">The lines for this source which are available now, by item ID.</param>
    /// <remarks>Odds agree if they're within 0.5 percentage points, or within 10% of the value for odds below 5%. If there aren't enough attempts to measure that precisely, the odds are only checked for a difference that can't be random, and reported separately. Set the <c>WHERE_TO_FIND_EFFORT</c> environment variable to a higher number for more attempts.</remarks>
    public void ShouldMatch(string source, IReadOnlyDictionary<string, FindLine> lines)
    {
        int agree = 0;
        int imprecise = 0;
        List<string> errors = [];
        StringBuilder details = new();

        foreach (string id in this.Items.Keys.Union(lines.Keys).OrderBy(p => p))
        {
            (int count, int min, int max) = this.Items.GetValueOrDefault(id);
            double measured = count / (double)this.Attempts;
            if (!lines.TryGetValue(id, out FindLine? line))
            {
                errors.Add($"{id}: the game gives it {measured:P3} of the time, but the row doesn't list it");
                continue;
            }
            if (line.Odds is not FindOdds.Chance { Value: var shown })
            {
                errors.Add($"{id}: the game gives it {measured:P3} of the time, but the row has no number");
                continue;
            }

            // odds
            if (shown < 0.0000001)
                errors.Add($"{id}: the row lists it, but its odds are practically zero ({shown})");
            double tolerance = shown < 0.05 ? shown * 0.1 : 0.005;
            double noise = Math.Sqrt(shown * (1 - Math.Min(shown, 1)) / this.Attempts);
            bool isMeasurable = tolerance >= 4.5 * noise;
            string result;
            if (isMeasurable && Math.Abs(shown - measured) <= tolerance)
            {
                agree++;
                result = "agrees";
            }
            else if (!isMeasurable && Math.Abs(shown - measured) <= Math.Max(4.5 * noise, 2.5 / this.Attempts))
            {
                imprecise++;
                result = "consistent, but not measured precisely";
            }
            else
            {
                result = "DIFFERENT";
                errors.Add($"{id}: the game gives it {measured:P3} of the time, but the row shows {shown:P3}");
            }
            details.AppendLine($"ODDS\t{source}\t{id}\t{shown:P4}\t{measured:P4}\t{result}");

            // amount
            if (count > 0 && (min < line.Amount.Min || max > (line.Amount.Max ?? int.MaxValue)))
                errors.Add($"{id}: the game gives {min} to {max}, but the row shows {line.Amount.Min} to {line.Amount.Max?.ToString() ?? "any"}");
            if (count > 5000 && line.Amount.Max is <= 2 && (min != line.Amount.Min || max != line.Amount.Max))
                errors.Add($"{id}: the game only gives {min} to {max}, but the row shows {line.Amount.Min} to {line.Amount.Max}");
        }

        GameOdds.Report(details.ToString());
        GameOdds.Report($"TOTAL\t{source}\t{agree} agree\t{imprecise} not measured precisely\t{errors.Count} different\n");
        if (errors.Count > 0)
            Assert.Fail($"{source}:\n- {string.Join("\n- ", errors)}");
        Assert.That(agree + imprecise, Is.GreaterThan(0), $"{source}: no odds were compared");
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Add text to the test output, and to the report file if one is set.</summary>
    /// <param name="text">The text to add.</param>
    private static void Report(string text)
    {
        TestContext.Out.Write(text);
        if (Environment.GetEnvironmentVariable("WHERE_TO_FIND_REPORT") is { Length: > 0 } path)
            File.AppendAllText(path, text);
    }
}
