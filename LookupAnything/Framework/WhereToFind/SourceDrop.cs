using System;
using System.Collections.Generic;
using System.Linq;
using Pathoschild.Stardew.LookupAnything.Framework.OwnedItems;
using StardewValley;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>Something that must be true before a source gives an item.</summary>
/// <param name="Text">The display text for the condition.</param>
/// <param name="IsMet">Whether the condition is true now.</param>
/// <param name="IsPossible">Whether the condition is true now or can still become true.</param>
/// <param name="ShowAlways">Whether to mention the condition even if it's true now, e.g. because it's a season.</param>
internal record SourceCondition(string Text, bool IsMet, bool IsPossible = true, bool ShowAlways = false)
{
    /*********
    ** Accessors
    *********/
    /// <summary>What the condition checks, without any negation. Conditions with the same value depend on the same thing.</summary>
    public string? Query { get; init; }

    /// <summary>Whether the <see cref="Query"/> must be false.</summary>
    public bool IsNegated { get; init; }

    /// <summary>Whether this only checks which part of a place the player is in, so it's met if they go there.</summary>
    public bool IsPlace { get; init; }

    /// <summary>Whether this is only met until the player gets the item once.</summary>
    public bool IsOnce { get; init; }


    /*********
    ** Public methods
    *********/
    /// <summary>Get whether the condition would be true.</summary>
    /// <param name="assume">Whether to assume that queries are true or false, instead of checking them now.</param>
    public bool IsMetIf(IReadOnlyDictionary<string, bool>? assume)
    {
        return assume != null && this.Query != null && assume.TryGetValue(this.Query, out bool value)
            ? value != this.IsNegated
            : this.IsMet;
    }
}

/// <summary>An item which a source can give.</summary>
/// <param name="ItemId">The qualified item ID.</param>
/// <param name="Chance">The chance to get the item from one attempt if the <paramref name="Conditions"/> are met, or <c>null</c> if it can't be calculated.</param>
/// <param name="Amount">The number of items received.</param>
/// <param name="Conditions">Everything that must be true to get the item.</param>
internal record SourceDrop(string ItemId, double? Chance, FindAmount Amount, params SourceCondition[] Conditions)
{
    /*********
    ** Accessors
    *********/
    /// <summary>The item's flavor, like the fruit in a wine, or <c>null</c> for any flavor.</summary>
    public string? FlavorId { get; init; }


    /*********
    ** Public methods
    *********/
    /// <summary>Get whether this gives an item.</summary>
    /// <param name="item">The item to check.</param>
    public bool Gives(Item item)
    {
        return
            this.ItemId == item.QualifiedItemId
            && (this.FlavorId is null || OwnedItemLocator.GetFlavorId(item) is not { } flavor || flavor == this.FlavorId);
    }

    /// <summary>Combine every way in which one source can give the same item into one, preferring those which are available now.</summary>
    /// <param name="drops">The ways to get the item.</param>
    /// <param name="onlyOnePerAttempt">Whether an attempt can give at most one of these drops. If false, each one is rolled separately.</param>
    /// <returns>Returns the combined drop with the conditions to show, or <c>null</c> if the source can't give the item.</returns>
    public static SourceDrop? Combine(IEnumerable<SourceDrop> drops, bool onlyOnePerAttempt)
    {
        SourceDrop[] possible = drops
            .Where(drop => drop.Chance is not <= 0 && drop.Conditions.All(p => p.IsMet || p.IsPossible))
            .ToArray();
        if (possible.Length == 0)
            return null;

        // get the drops which are available now, else the first ones which can become available
        SourceDrop[] combine = possible.Where(drop => drop.Conditions.All(p => p.IsMet)).ToArray();
        if (combine.Length == 0)
        {
            string[] needs = SourceDrop.GetUnmet(possible[0]);
            combine = possible.Where(drop => SourceDrop.GetUnmet(drop).All(needs.Contains)).ToArray();
        }

        // combine odds
        double? chance;
        if (combine.Any(p => p.Chance is null))
            chance = null;
        else if (onlyOnePerAttempt)
            chance = combine.Sum(p => p.Chance);
        else
            chance = 1 - combine.Aggregate(1d, (none, p) => none * (1 - p.Chance!.Value));

        // combine amount
        int? max = null;
        if (combine.All(p => p.Amount.Max.HasValue))
        {
            max = onlyOnePerAttempt
                ? combine.Max(p => p.Amount.Max)
                : combine.Sum(p => p.Amount.Max);
        }

        // combine conditions
        SourceCondition[] conditions = combine[0].Conditions
            .Where(p => (!p.IsMet || p.ShowAlways) && combine.All(drop => drop.Conditions.Any(other => other.Text == p.Text)))
            .DistinctBy(p => p.Text)
            .ToArray();

        return combine[0] with { Chance = chance, Amount = new FindAmount(combine.Min(p => p.Amount.Min), max), Conditions = conditions };
    }

    /// <summary>Get the line to show for this drop.</summary>
    /// <param name="name">The display name for the source.</param>
    /// <param name="attempt">The display text for one attempt, like "per kill".</param>
    /// <param name="recount">Get this drop again for other values of the player, or <c>null</c> if the source wouldn't give the item.</param>
    /// <param name="kind">The kind of source.</param>
    /// <param name="player">The player's values.</param>
    /// <param name="places">Where the source is.</param>
    public FindLine ToLine(string name, string attempt, Func<PlayerValues, SourceDrop?> recount, SourceKind kind, PlayerValues player, params FindPlace[] places)
    {
        return new FindLine(
            Name: name,
            Places: places,
            Odds: this.GetOdds(attempt),
            Amount: this.Amount,
            Conditions: this.Conditions.Select(p => p.Text).ToArray()
        )
        {
            Recounts = [new FindRecount(kind, player, changed => recount(changed)?.GetOdds(attempt), changed => recount(changed)?.Amount)]
        };
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the odds to show for this drop.</summary>
    /// <param name="attempt">The display text for one attempt, like "per kill".</param>
    private FindOdds GetOdds(string attempt)
    {
        return this.Chance.HasValue
            ? new FindOdds.Chance(this.Chance.Value, attempt)
            : new FindOdds.Unknown(attempt);
    }

    /// <summary>Get the display text for each condition which isn't met yet.</summary>
    /// <param name="drop">The drop to check.</param>
    private static string[] GetUnmet(SourceDrop drop)
    {
        return drop.Conditions.Where(p => !p.IsMet).Select(p => p.Text).ToArray();
    }
}
