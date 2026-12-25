using System;
using System.Collections.Generic;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>A place where a monster appears, and the drops which only exist in the game's code.</summary>
/// <param name="Monster">The monster's name in <c>Data/Monsters</c>, or a unique name if it isn't in the data.</param>
/// <param name="Place">The place where the monster appears.</param>
/// <param name="GetRolls">Get the drops which only exist in the game's code, if any.</param>
internal record MonsterHabitat(string Monster, FindPlace Place, Func<IEnumerable<MonsterRoll>>? GetRolls = null)
{
    /// <summary>The display name, or <c>null</c> to use the one from the data.</summary>
    public string? DisplayName { get; init; }

    /// <summary>Whether the game removes the drops from the data when it creates the monster.</summary>
    public bool ClearsDataDrops { get; init; }

    /// <summary>The share of these monsters which drop a special item instead of their usual drops.</summary>
    public double SpecialItemShare { get; init; }

    /// <summary>The lowest combat level at which the monster appears here.</summary>
    public int MinCombatLevel { get; init; }

    /// <summary>The highest combat level at which the monster appears here.</summary>
    public int MaxCombatLevel { get; init; } = int.MaxValue;
}
