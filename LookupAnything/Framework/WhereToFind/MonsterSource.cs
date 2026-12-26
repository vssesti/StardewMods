using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Pathoschild.Stardew.LookupAnything.Framework.Data;
using StardewValley;
using StardewValley.Monsters;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>Finds the monsters which can drop an item.</summary>
/// <remarks>Derived from <see cref="Monster.parseMonsterInfo"/>, <see cref="Monster.InitializeForLocation"/>, and <see cref="GameLocation.monsterDrop"/>. This doesn't include the drops which any monster can give, except the bonus gems.</remarks>
internal class MonsterSource : IItemSource
{
    /*********
    ** Fields
    *********/
    /// <summary>Reads sources, and skips the ones which can't be read.</summary>
    private readonly SourceReader Reader;


    /*********
    ** Public methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="reader">Reads sources, and skips the ones which can't be read.</param>
    public MonsterSource(SourceReader reader)
    {
        this.Reader = reader;
    }

    /// <inheritdoc />
    public IEnumerable<FindLine> GetLines(Item item, bool showUncaughtFish, PlayerValues player)
    {
        Dictionary<string, string> allData = DataLoader.Monsters(Game1.content);

        // monsters which appear in a known place
        HashSet<string> known = [.. MonsterHabitats.Unavailable];
        foreach (IGrouping<string, MonsterHabitat> habitats in MonsterHabitats.GetAll(player.CombatLevel).GroupBy(p => p.Monster))
        {
            string name = habitats.Key;
            string? data = allData.GetValueOrDefault(name);
            known.Add(name);

            foreach (FindLine line in this.Reader.Read($"monster '{name}'", () => habitats.SelectMany(habitat => MonsterSource.GetLines(habitat, data, item, player))))
                yield return line;
        }

        // monsters added by other mods
        foreach ((string name, string? data) in allData)
        {
            if (data is null || known.Contains(name))
                continue;

            foreach (FindLine line in this.Reader.Read($"monster '{name}'", () => MonsterSource.GetLines(data, item, player)))
                yield return line;
        }

        // bonus gems
        foreach (FindLine line in MonsterSource.GetBonusGems(item))
            yield return line;
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the lines for a monster which appears in a known place.</summary>
    /// <param name="habitat">The place where the monster appears.</param>
    /// <param name="data">The monster's raw data, if any.</param>
    /// <param name="item">The item to find.</param>
    /// <param name="player">The player's values.</param>
    private static IEnumerable<FindLine> GetLines(MonsterHabitat habitat, string? data, Item item, PlayerValues player)
    {
        // skip if unavailable
        int combatLevel = player.CombatLevel;
        if (combatLevel > habitat.MaxCombatLevel || (data is null && !habitat.ClearsDataDrops))
            yield break;

        // get rolls
        IEnumerable<SourceDrop> drops = habitat.GetRolls != null
            ? MonsterSource.GetDrops(habitat.GetRolls(), item, player)
            : [];
        if (data != null)
        {
            MonsterRoll[] rolls = MonsterSource.GetDataRolls(data).ToArray();
            if (!habitat.ClearsDataDrops)
                drops = drops.Concat(MonsterSource.GetDrops(rolls, item, player));
            else if (player.HasBurglarRing)
                drops = drops.Concat(MonsterSource.GetDrops(rolls.Select(p => p with { Time = MonsterRollTime.Created }), item, player)); // only gets the second roll
        }

        // combine
        SourceDrop? drop = SourceDrop.Combine(drops, onlyOnePerAttempt: false);
        if (drop is null)
            yield break;

        // get place
        FindPlace place = habitat.Place;
        if (combatLevel < habitat.MinCombatLevel && place is NamedPlace named)
        {
            string level = I18n.Item_WhereToFind_Condition_CombatLevel(level: habitat.MinCombatLevel);
            place = named with { Needs = named.Needs != null ? I18n.List([level, named.Needs]) : level };
        }

        drop = drop with { Chance = drop.Chance * (1 - habitat.SpecialItemShare) };
        yield return drop.ToLine(habitat.DisplayName ?? MonsterSource.GetDisplayName(data!), I18n.Item_WhereToFind_Attempt_Kill(), place);
    }

    /// <summary>Get the lines for a monster whose place isn't known.</summary>
    /// <param name="data">The monster's raw data.</param>
    /// <param name="item">The item to find.</param>
    /// <param name="player">The player's values.</param>
    private static IEnumerable<FindLine> GetLines(string data, Item item, PlayerValues player)
    {
        SourceDrop? drop = SourceDrop.Combine(MonsterSource.GetDrops(MonsterSource.GetDataRolls(data), item, player), onlyOnePerAttempt: false);
        if (drop != null)
            yield return drop.ToLine(MonsterSource.GetDisplayName(data), I18n.Item_WhereToFind_Attempt_Kill());
    }

    /// <summary>Get the line for the gems which nearly any monster can drop after the player reached the bottom of the mines.</summary>
    /// <param name="item">The item to find.</param>
    private static IEnumerable<FindLine> GetBonusGems(Item item)
    {
        if (item.QualifiedItemId is "(O)72" or "(O)74")
        {
            int minesDifficulty = Game1.netWorldState.Value.MinesDifficulty;
            int skullCavernDifficulty = Game1.netWorldState.Value.SkullCavesDifficulty;
            double chance = (0.001 + 0.001 * Math.Max(minesDifficulty, skullCavernDifficulty)) / 2;
            yield return new FindLine(
                Name: I18n.Item_WhereToFind_Monster_AnyInMines(),
                Places: [new NamedPlace(I18n.Item_WhereToFind_Condition_MineFloorReached(floor: 120))],
                Odds: new FindOdds.Chance(chance, I18n.Item_WhereToFind_Attempt_Kill(), IsHighest: minesDifficulty != skullCavernDifficulty),
                Amount: FindAmount.One
            );
        }
    }

    /// <summary>Get the drops from a set of rolls which give an item.</summary>
    /// <param name="rolls">The rolls.</param>
    /// <param name="item">The item to find.</param>
    /// <param name="player">The player's values.</param>
    private static IEnumerable<SourceDrop> GetDrops(IEnumerable<MonsterRoll> rolls, Item item, PlayerValues player)
    {
        return rolls
            .Where(roll => ItemRegistry.QualifyItemId(roll.ItemId) == item.QualifiedItemId)
            .Select(roll => roll.ToDrop(item.QualifiedItemId, rollTwice: player.HasBurglarRing && roll.Time != MonsterRollTime.Created));
    }

    /// <summary>Get the rolls in a monster's data.</summary>
    /// <param name="data">The monster's raw data.</param>
    /// <exception cref="FormatException">The data is invalid.</exception>
    private static IEnumerable<MonsterRoll> GetDataRolls(string data)
    {
        string? rawDrops = ArgUtility.Get(data.Split('/'), Monster.index_drops);

        string[] fields = ArgUtility.SplitBySpace(rawDrops);
        if (fields.Length % 2 != 0 || fields.Where((_, i) => i % 2 == 1).Any(chance => !double.TryParse(chance, NumberStyles.Float, CultureInfo.InvariantCulture, out _)))
            throw new FormatException($"Invalid monster drops '{rawDrops}'.");

        foreach (ItemDropData drop in DataParser.GetMonsterDrops(rawDrops))
            yield return new MonsterRoll(drop.ItemId, drop.Probability, MonsterRollTime.Data) { Amount = new FindAmount(drop.MinDrop, drop.MaxDrop) };
    }

    /// <summary>Get a monster's display name.</summary>
    /// <param name="data">The monster's raw data.</param>
    private static string GetDisplayName(string data)
    {
        return ArgUtility.Get(data.Split('/'), Monster.index_displayName);
    }
}
