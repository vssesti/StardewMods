using System;
using System.Collections.Generic;
using System.Linq;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>The text which lists where to find an item.</summary>
/// <param name="Lines">The display text for each source, from the best to the worst.</param>
internal record FindRow(string[] Lines)
{
    /*********
    ** Public methods
    *********/
    /// <summary>Get whether there are too many sources to list by default.</summary>
    /// <param name="config">When to collapse large fields.</param>
    public bool ShouldCollapse(ModCollapseLargeFieldsConfig config)
    {
        return config.Enabled && this.Lines.Length > config.ItemFindSources;
    }

    /// <summary>Build the row for a set of sources.</summary>
    /// <param name="sources">The sources which can give the item.</param>
    public static FindRow Create(IEnumerable<FindLine> sources)
    {
        string[] lines = sources
            .Select(source => (Source: source, Details: FindRow.GetDetails(source)))
            .GroupBy(p => (p.Source.Name, p.Details))
            .Select(group => (
                Rank: group.Max(p => FindRow.GetRank(p.Source.Odds)),
                group.Key.Name,
                group.Key.Details,
                Places: FindPlace.Format(group.SelectMany(p => p.Source.Places).ToArray())
            ))
            .OrderByDescending(p => p.Rank)
            .ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(p => p.Places, StringComparer.CurrentCultureIgnoreCase)
            .Select(p =>
            {
                string name = p.Places != ""
                    ? I18n.Item_WhereToFind_SourceInPlace(source: p.Name, place: p.Places)
                    : p.Name;
                return p.Details != ""
                    ? I18n.Item_WhereToFind_Entry(source: name, details: p.Details)
                    : name;
            })
            .ToArray();

        return new FindRow(lines);
    }

    /// <summary>Get a value to sort by, where a higher value is a better source.</summary>
    /// <param name="odds">The odds for the source.</param>
    public static double GetRank(FindOdds odds)
    {
        return odds switch
        {
            FindOdds.Certain => 2,
            FindOdds.Chance chance => Math.Round(chance.Value, 9), // ignore floating-point differences between equal odds
            FindOdds.AlreadyCaught => -2,
            _ => -1
        };
    }

    /// <summary>Get the display text for everything after the source's name and place.</summary>
    /// <param name="source">The source to describe.</param>
    public static string GetDetails(FindLine source)
    {
        string? odds = source.Odds switch
        {
            FindOdds.Certain certain => certain.Needs,
            FindOdds.Chance chance => FindRow.GetOdds(chance),
            FindOdds.AlreadyCaught => I18n.Item_WhereToFind_AlreadyCaught(),
            FindOdds.Unknown unknown => I18n.Item_WhereToFind_UnknownOdds(attempt: unknown.Attempt),
            _ => throw new NotSupportedException($"Unknown odds type '{source.Odds.GetType()}'.")
        };

        return I18n.List(
            new[] { odds, FindRow.GetAmount(source.Amount) }
                .Concat(source.Conditions)
                .Where(text => !string.IsNullOrEmpty(text))!
        );
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the display text for a chance.</summary>
    /// <param name="chance">The chance to describe.</param>
    private static string GetOdds(FindOdds.Chance chance)
    {
        decimal percent = (decimal)Math.Min(chance.Value, 1) * 100; // decimal so a value like 0.05% isn't rounded down due to a binary fraction
        string count = Math.Round(1 / chance.Value, MidpointRounding.AwayFromZero).ToString("N0");

        string text;
        if (percent >= 10)
            text = I18n.Generic_Percent(percent: Math.Round(percent, MidpointRounding.AwayFromZero).ToString("0"));
        else
        {
            decimal rounded = Math.Round(percent, 1, MidpointRounding.AwayFromZero);
            text = rounded > 0
                ? I18n.Item_WhereToFind_LowOdds(percent: rounded.ToString("0.0"), count: count)
                : I18n.Item_WhereToFind_TinyOdds(count: count);
        }

        return chance.IsHighest
            ? I18n.Item_WhereToFind_OddsUpTo(odds: text, attempt: chance.Attempt)
            : I18n.Item_WhereToFind_Odds(odds: text, attempt: chance.Attempt);
    }

    /// <summary>Get the display text for the number of items received, if it should be shown.</summary>
    /// <param name="amount">The amount to describe.</param>
    private static string? GetAmount(FindAmount amount)
    {
        return amount switch
        {
            (1, 1) => null,
            (var min, null) => I18n.Item_WhereToFind_AmountOrMore(count: min),
            (var min, { } max) => min == max
                ? min.ToString()
                : I18n.Generic_Range(min: min, max: max)
        };
    }
}
