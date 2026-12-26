using System;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>One way to get an item.</summary>
/// <param name="Name">The display name for the source, like a monster or geode name.</param>
/// <param name="Places">Where the source is, or empty if it has no specific place.</param>
/// <param name="Odds">How likely the source is to give the item.</param>
/// <param name="Amount">The number of items received at once.</param>
/// <param name="Conditions">The display text for each condition to mention, like "in winter" or "once".</param>
internal record FindLine(string Name, FindPlace[] Places, FindOdds Odds, FindAmount Amount, params string[] Conditions)
{
    /// <summary>How to get the odds and amount for other values of the player: one for each place on the line, or none if nothing about the player affects them.</summary>
    public FindRecount[] Recounts { get; init; } = [];
}

/// <summary>A kind of source which the same changes to the player can affect.</summary>
internal enum SourceKind
{
    /// <summary>Opening a geode, Artifact Trove, or Golden Coconut.</summary>
    Geode,

    /// <summary>Killing a monster.</summary>
    Monster,

    /// <summary>Digging.</summary>
    Digging,

    /// <summary>Fishing.</summary>
    Fishing
}

/// <summary>Gets the odds and amount of a source again for a changed copy of the player's values.</summary>
/// <param name="Kind">The kind of source.</param>
/// <param name="Player">The values for which the line shows the odds, including anything which the line says that the player needs.</param>
/// <param name="GetOdds">Get the odds for the same place, time, and conditions as the line (the highest ones if several times have the odds that the line shows), or <c>null</c> if the source wouldn't give the item.</param>
/// <param name="GetAmount">Get the amount, or <c>null</c> if the source wouldn't give the item.</param>
internal record FindRecount(SourceKind Kind, PlayerValues Player, Func<PlayerValues, FindOdds?> GetOdds, Func<PlayerValues, FindAmount?> GetAmount)
{
    /// <summary>Whether the line shows the odds for now, instead of for another time.</summary>
    public bool IsNow { get; init; } = true;

    /// <summary>If the line shows the odds for another time, get the odds now. This is <c>null</c> if that doesn't apply.</summary>
    public Func<PlayerValues, FindOdds?>? GetOddsNow { get; init; }
}

/// <summary>The number of items received at once.</summary>
/// <param name="Min">The minimum number.</param>
/// <param name="Max">The maximum number, or <c>null</c> if there's no fixed maximum.</param>
internal record FindAmount(int Min, int? Max)
{
    /// <summary>Exactly one item.</summary>
    public static readonly FindAmount One = new(1, 1);
}

/// <summary>How likely a source is to give an item.</summary>
internal abstract record FindOdds
{
    /// <summary>The source always gives the item.</summary>
    /// <param name="Needs">The display text for what the player needs, like a price.</param>
    internal sealed record Certain(string? Needs = null) : FindOdds;

    /// <summary>The source sometimes gives the item.</summary>
    /// <param name="Value">The chance that one attempt gives at least one of the item, as a value between 0 and 1.</param>
    /// <param name="Attempt">The display text for one attempt, like "per kill".</param>
    /// <param name="IsHighest">Whether the odds vary, and this is the highest value.</param>
    internal sealed record Chance(double Value, string Attempt, bool IsHighest = false) : FindOdds;

    /// <summary>The source sometimes gives the item, but the odds can't be calculated.</summary>
    /// <param name="Attempt">The display text for one attempt, like "per kill".</param>
    internal sealed record Unknown(string Attempt) : FindOdds;

    /// <summary>The source gives the item only once, and the player already got it.</summary>
    internal sealed record AlreadyCaught : FindOdds;
}
