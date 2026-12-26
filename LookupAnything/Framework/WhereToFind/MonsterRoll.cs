using System;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>When the game rolls for a monster drop.</summary>
internal enum MonsterRollTime
{
    /// <summary>When the monster is created, based on <c>Data/Monsters</c>. The Burglar's Ring rolls again when it's killed.</summary>
    Data,

    /// <summary>When the monster is created, based on the game's code. The Burglar's Ring doesn't affect it.</summary>
    Created,

    /// <summary>When the monster is killed. The Burglar's Ring rolls again.</summary>
    Killed
}

/// <summary>One roll for an item when the player kills a monster.</summary>
/// <param name="ItemId">The qualified or unqualified item ID.</param>
/// <param name="Chance">The chance that the roll succeeds.</param>
/// <param name="Time">When the game rolls.</param>
/// <param name="Conditions">Everything that must be true for the roll to happen.</param>
internal record MonsterRoll(string ItemId, double Chance, MonsterRollTime Time, params SourceCondition[] Conditions)
{
    /*********
    ** Accessors
    *********/
    /// <summary>The number of items received if the roll succeeds.</summary>
    public FindAmount Amount { get; init; } = FindAmount.One;

    /// <summary>Whether the amount is a single pile. The Monster Compendium copies each pile as one item.</summary>
    public bool IsPile { get; init; }

    /// <summary>The share of monsters which can drop the item at all, like slimes with the right color. The Burglar's Ring doesn't change this.</summary>
    public double MonsterShare { get; init; } = 1;


    /*********
    ** Public methods
    *********/
    /// <summary>Get the resulting drop.</summary>
    /// <param name="itemId">The qualified item ID.</param>
    /// <param name="rollTwice">Whether the game rolls twice.</param>
    /// <param name="canCopy">Whether the game can copy everything that the monster drops.</param>
    public SourceDrop ToDrop(string itemId, bool rollTwice, bool canCopy)
    {
        double chance = Math.Clamp(this.Chance, 0, 1);
        int? max = this.Amount.Max;
        if (canCopy)
            max += this.IsPile ? 1 : max;

        if (!rollTwice)
            return new SourceDrop(itemId, this.MonsterShare * chance, this.Amount with { Max = max }, this.Conditions);

        return new SourceDrop(
            ItemId: itemId,
            Chance: this.MonsterShare * (1 - (1 - chance) * (1 - chance)),
            Amount: new FindAmount(chance >= 1 ? this.Amount.Min * 2 : this.Amount.Min, max * 2),
            Conditions: this.Conditions
        );
    }
}
