using System;
using System.Collections.Generic;
using System.Linq;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>The text which lists where to find an item.</summary>
/// <param name="Entries">Each source, from the best to the worst.</param>
/// <param name="AmountTips">The display text for each change which only raises the amount.</param>
internal record FindRow(FindEntry[] Entries, string[] AmountTips)
{
    /*********
    ** Accessors
    *********/
    /// <summary>The display text for each source, from the best to the worst.</summary>
    public string[] Lines { get; } = Entries.Select(p => p.Text).ToArray();

    /// <summary>Whether there's any change which helps the player.</summary>
    public bool HasTips => this.AmountTips.Length > 0 || this.Entries.Any(p => p.Tips.Length > 0);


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
    /// <param name="tips">Finds the changes which help the player, or <c>null</c> to leave them out.</param>
    public static FindRow Create(IEnumerable<FindLine> sources, TipFinder? tips = null)
    {
        FindLine[] all = sources.ToArray();
        FindEntry[] entries = all
            .Select(source => (Source: source, Details: FindRow.GetDetails(source)))
            .GroupBy(p => (p.Source.Name, p.Details))
            .Select(group => (
                Rank: group.Max(p => FindRow.GetRank(p.Source.Odds)),
                group.Key.Name,
                group.Key.Details,
                Places: FindPlace.Format(group.SelectMany(p => p.Source.Places).ToArray()),
                Sources: group.Select(p => p.Source).ToArray()
            ))
            .OrderByDescending(p => p.Rank)
            .ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(p => p.Places, StringComparer.CurrentCultureIgnoreCase)
            .Select(p =>
            {
                string name = p.Places != ""
                    ? I18n.Item_WhereToFind_SourceInPlace(source: p.Name, place: p.Places)
                    : p.Name;
                return new FindEntry(
                    Text: p.Details != ""
                        ? I18n.Item_WhereToFind_Entry(source: name, details: p.Details)
                        : name,
                    Tips: tips?.GetTips(p.Sources) ?? []
                );
            })
            .ToArray();

        return new FindRow(entries, tips?.GetAmountLines(all) ?? []);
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
            FindOdds.Chance { IsHighest: true } chance => I18n.Item_WhereToFind_OddsUpTo(odds: FindRow.GetOdds(chance.Value), attempt: chance.Attempt),
            FindOdds.Chance chance => I18n.Item_WhereToFind_Odds(odds: FindRow.GetOdds(chance.Value), attempt: chance.Attempt),
            FindOdds.AlreadyCaught => I18n.Item_WhereToFind_AlreadyCaught(),
            FindOdds.Unknown unknown => I18n.Item_WhereToFind_UnknownOdds(attempt: unknown.Attempt),
            _ => throw new NotSupportedException($"Unknown odds type '{source.Odds.GetType()}'.")
        };

        return I18n.List(
            new[] { odds, source.Amount != FindAmount.One ? FindRow.GetAmount(source.Amount) : null }
                .Concat(source.Conditions)
                .Where(text => !string.IsNullOrEmpty(text))!
        );
    }

    /// <summary>Get the display text for a chance, without the attempt.</summary>
    /// <param name="chance">The chance to describe, as a value between 0 and 1.</param>
    public static string GetOdds(double chance)
    {
        decimal percent = (decimal)Math.Min(chance, 1) * 100; // decimal so a value like 0.05% isn't rounded down due to a binary fraction
        if (percent >= 10)
            return FindRow.GetPercent(chance);

        string count = Math.Round(1 / chance, MidpointRounding.AwayFromZero).ToString("N0");
        decimal rounded = Math.Round(percent, 1, MidpointRounding.AwayFromZero);
        return rounded > 0
            ? I18n.Item_WhereToFind_LowOdds(percent: rounded.ToString("0.0"), count: count)
            : I18n.Item_WhereToFind_TinyOdds(count: count);
    }

    /// <summary>Get the display text for a chance as a whole percentage.</summary>
    /// <param name="chance">The chance to describe, as a value between 0 and 1.</param>
    public static string GetPercent(double chance)
    {
        return I18n.Generic_Percent(percent: Math.Round((decimal)Math.Clamp(chance, 0, 1) * 100, MidpointRounding.AwayFromZero).ToString("0"));
    }

    /// <summary>Get the display text for the number of items received.</summary>
    /// <param name="amount">The amount to describe.</param>
    public static string GetAmount(FindAmount amount)
    {
        return amount switch
        {
            (var min, null) => I18n.Item_WhereToFind_AmountOrMore(count: min),
            (var min, { } max) => min == max
                ? min.ToString()
                : I18n.Generic_Range(min: min, max: max).ToString()
        };
    }
}

/// <summary>A source shown in the row.</summary>
/// <param name="Text">The display text.</param>
/// <param name="Tips">The display text for each change which raises the odds, from the best to the worst.</param>
internal record FindEntry(string Text, string[] Tips);
