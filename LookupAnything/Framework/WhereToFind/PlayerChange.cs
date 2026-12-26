using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.Enchantments;
using StardewValley.Extensions;
using StardewValley.GameData.Machines;
using SObject = StardewValley.Object;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>One thing the player can change to raise the odds or amount from a kind of source.</summary>
/// <param name="Kind">The kind of source that it affects.</param>
/// <param name="Text">The display text, like "with a Curiosity Lure".</param>
/// <param name="Apply">Get a copy of the player's values with this change.</param>
/// <param name="IsDone">Get whether a player with the given values already has it.</param>
/// <remarks>To support a new change, add it to <see cref="GetAll"/>.</remarks>
internal record PlayerChange(SourceKind Kind, string Text, Func<PlayerValues, PlayerValues> Apply, Func<PlayerValues, bool> IsDone)
{
    /*********
    ** Fields
    *********/
    /// <summary>The highest fishing skill.</summary>
    private const int MaxFishingSkill = 10;

    /// <summary>The highest daily luck that a day can have.</summary>
    /// <remarks>Derived from <c>Game1._newDayAfterFade</c>.</remarks>
    private const double MaxDailyLuck = 0.1;

    /// <summary>The chance that the Generous enchantment gives a second item.</summary>
    /// <remarks>Derived from <see cref="StardewValley.Locations.MineShaft.checkForBuriedItem"/>.</remarks>
    private const double GenerousChance = 0.25;

    /// <summary>The chance that the Monster Compendium copies the drops from a monster.</summary>
    /// <remarks>Derived from <see cref="GameLocation.monsterDrop"/>.</remarks>
    private const double CompendiumChance = 0.03;

    /// <summary>The number of fish which the player gets with Challenge Bait if none escape.</summary>
    private const int ChallengeBaitFish = 3;


    /*********
    ** Accessors
    *********/
    /// <summary>Whether this can never lower the odds of the kind of source, so it helps even if the odds can't be calculated.</summary>
    public bool NeverLowersOdds { get; init; }

    /// <summary>If this only raises the amount, the display text for what the player gets, like "25% chance of a second one".</summary>
    public string? Extra { get; init; }

    /// <summary>The display text for what the player needs before they can make this change, if anything.</summary>
    public string? Needs { get; init; }


    /*********
    ** Public methods
    *********/
    /// <summary>Get every change which could help the player.</summary>
    /// <param name="kinds">The kinds of source which can give the item.</param>
    /// <param name="item">The item to find.</param>
    /// <param name="player">The player's current values.</param>
    /// <param name="reader">Reads sources, and skips the ones which can't be read.</param>
    public static IEnumerable<PlayerChange> GetAll(ISet<SourceKind> kinds, Item item, PlayerValues player, SourceReader reader)
    {
        string? needsBaitSlot = player.Rod.CanHoldBait ? null : I18n.Item_WhereToFind_Change_NeedsBaitSlot();
        string? needsTackleSlot = player.Rod.CanHoldTackle ? null : I18n.Item_WhereToFind_Change_NeedsTackleSlot();

        // changes which raise the odds
        if (kinds.Contains(SourceKind.Monster))
        {
            yield return new(SourceKind.Monster, I18n.Item_WhereToFind_Change_WithThe(name: GetName("(O)526")), p => p with { HasBurglarRing = true }, p => p.HasBurglarRing)
            {
                NeverLowersOdds = true
            };
        }
        if (kinds.Contains(SourceKind.Fishing))
        {
            // rod, bait, and tackle
            if (reader.TryRead("the data for the Bait Maker", () => PlayerChange.GetTargetedBait(item)) is { } bait)
            {
                yield return new(SourceKind.Fishing, I18n.Item_WhereToFind_Condition_WithBait(name: bait.DisplayName), WithBait(bait), p => p.Rod.TargetId == item.QualifiedItemId)
                {
                    NeverLowersOdds = true,
                    Needs = needsBaitSlot
                };
            }
            yield return new(SourceKind.Fishing, I18n.Item_WhereToFind_Change_WithA(name: GetName("(O)856")), p => p.WithRod(p.Rod.ForTackle() with { HasCuriosityLure = true }), p => p.Rod.HasCuriosityLure)
            {
                Needs = needsTackleSlot
            };
            yield return WithBaitId(RodValues.MagicBaitId);
            yield return new(SourceKind.Fishing, I18n.Item_WhereToFind_Change_WithA(name: GetName("(T)TrainingRod")), p => p.WithRod(new RodValues { IsTrainingRod = true, CanHoldBait = false, CanHoldTackle = false }), p => p.Rod.IsTrainingRod);

            // levels
            yield return new(SourceKind.Fishing, I18n.Item_WhereToFind_Change_FishingSkill(level: PlayerChange.MaxFishingSkill), p => p with { FishingSkill = PlayerChange.MaxFishingSkill }, p => Math.Max(p.FishingSkill, p.MinFishingLevel) >= PlayerChange.MaxFishingSkill);
            foreach (PlayerChange change in reader.TryRead("the data for food and drinks", () => PlayerChange.GetMeals().ToArray()) ?? [])
                yield return change;
            yield return new(
                SourceKind.Fishing,
                I18n.Item_WhereToFind_Change_RodEnchantment(name: new MasterEnchantment().GetDisplayName(), bonus: I18n.Item_WhereToFind_Change_FishingBonus(count: 1)),
                p => p.WithRod(p.Rod with { HasMasterEnchantment = true }),
                p => p.Rod.HasMasterEnchantment
            );
            yield return new(
                SourceKind.Fishing,
                I18n.Item_WhereToFind_Change_WithABonus(name: GetName("(O)859"), bonus: I18n.Item_WhereToFind_Change_LuckBonus(count: 1)),
                p => p with { HasLuckyRing = true, Bonus = p.Bonus + new LevelBonus(Fishing: 0, Luck: 1) },
                p => p.HasLuckyRing
            );

            // daily luck
            yield return new(SourceKind.Fishing, I18n.Item_WhereToFind_Change_BestDailyLuck(), p => p with { SharedDailyLuck = PlayerChange.MaxDailyLuck }, p => p.SharedDailyLuck >= PlayerChange.MaxDailyLuck);
            yield return new(SourceKind.Fishing, I18n.Item_WhereToFind_Change_WithThe(name: Game1.content.LoadString("Strings\\Objects:SpecialCharm")), p => p with { HasSpecialCharm = true }, p => p.HasSpecialCharm);
        }

        // changes which only raise the amount
        if (kinds.Contains(SourceKind.Digging))
        {
            yield return new(SourceKind.Digging, I18n.Item_WhereToFind_Change_HoeEnchantment(name: new GenerousEnchantment().GetDisplayName()), p => p with { HasGenerousHoe = true }, p => p.HasGenerousHoe)
            {
                Extra = GetSecondOne(PlayerChange.GenerousChance)
            };
        }
        if (kinds.Contains(SourceKind.Monster))
        {
            yield return new(SourceKind.Monster, I18n.Item_WhereToFind_Change_AfterReading(name: GetName("(O)Book_Void")), p => p with { HasMonsterCompendium = true }, p => p.HasMonsterCompendium)
            {
                Extra = GetSecondOne(PlayerChange.CompendiumChance)
            };
        }
        if (kinds.Contains(SourceKind.Fishing))
        {
            yield return WithBaitId(RodValues.WildBaitId) with { Extra = GetSecondOne(0.25 + player.DailyLuck / 2) }; // derived from BobberBar.update
            yield return WithBaitId(RodValues.ChallengeBaitId) with { Extra = I18n.Item_WhereToFind_Change_ExtraUpTo(count: PlayerChange.ChallengeBaitFish) };
        }

        PlayerChange WithBaitId(string baitId)
        {
            SObject bait = ItemRegistry.Create<SObject>(baitId);
            return new PlayerChange(SourceKind.Fishing, I18n.Item_WhereToFind_Condition_WithBait(name: bait.DisplayName), WithBait(bait), p => p.Rod.BaitId == baitId)
            {
                Needs = needsBaitSlot
            };
        }

        static Func<PlayerValues, PlayerValues> WithBait(SObject bait)
        {
            return p => p.WithRod(p.Rod.ForBait().WithBait(bait));
        }

        static string GetSecondOne(double chance)
        {
            return I18n.Item_WhereToFind_Change_ExtraSecondOne(chance: FindRow.GetPercent(chance));
        }

        static string GetName(string itemId)
        {
            return ItemRegistry.GetDataOrErrorItem(itemId).DisplayName;
        }
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the changes for the best food and drink for each skill. If one of them is the best for both skills, it's only listed once.</summary>
    private static IEnumerable<PlayerChange> GetMeals()
    {
        (Func<LevelBonus, int> GetBonus, Func<object, string> GetText)[] skills =
        [
            (bonus => (int)bonus.Fishing, count => I18n.Item_WhereToFind_Change_FishingBonus(count: count)),
            (bonus => (int)bonus.Luck, count => I18n.Item_WhereToFind_Change_LuckBonus(count: count))
        ];

        Meal[] meals = Meal.GetAll().ToArray();
        foreach (bool isDrink in new[] { false, true })
        {
            var best = skills
                .Select(skill => (
                    Skill: skill,
                    Meal: meals
                        .Where(meal => meal.IsDrink == isDrink && skill.GetBonus(meal.Bonus) > 0)
                        .OrderByDescending(meal => skill.GetBonus(meal.Bonus))
                        .ThenByDescending(meal => meal.Duration)
                        .ThenBy(meal => meal.Name, StringComparer.CurrentCultureIgnoreCase)
                        .FirstOrDefault()
                ))
                .Where(p => p.Meal != null)
                .GroupBy(p => p.Meal!, p => p.Skill);

            foreach (var group in best)
            {
                Meal meal = group.Key;
                string bonus = I18n.List(group.Select(skill => skill.GetText(skill.GetBonus(meal.Bonus))));
                yield return new PlayerChange(
                    SourceKind.Fishing,
                    isDrink
                        ? I18n.Item_WhereToFind_Change_AfterDrinking(name: meal.Name, bonus: bonus)
                        : I18n.Item_WhereToFind_Change_AfterEating(name: meal.Name, bonus: bonus),
                    player => player.WithBuffs(meal.Buffs),
                    player => group.All(skill => skill.GetBonus(player.GetBonus(meal.Buffs.Keys)) >= skill.GetBonus(meal.Bonus))
                );
            }
        }
    }

    /// <summary>Get the targeted bait for an item, if the Bait Maker can make it.</summary>
    /// <param name="item">The item which the bait would target.</param>
    private static SObject? GetTargetedBait(Item item)
    {
        if (item is not SObject fish || !DataLoader.Machines(Game1.content).TryGetValue("(BC)BaitMaker", out MachineData? machine))
            return null;

        MachineDataUtility.TryGetMachineOutputRule(null, machine, MachineOutputTrigger.ItemPlacedInMachine, item, Game1.player, Game1.currentLocation, out MachineOutputRule? rule, out _, out MachineOutputRule? ruleForMore, out _);
        rule ??= ruleForMore; // the item would be accepted if the player had more of them
        return rule?.OutputItem?.Any(output => output.ItemId?.StartsWithIgnoreCase("FLAVORED_ITEM Bait ") == true) == true
            ? ItemRegistry.GetObjectTypeDefinition().CreateFlavoredBait(fish)
            : null;
    }
}
