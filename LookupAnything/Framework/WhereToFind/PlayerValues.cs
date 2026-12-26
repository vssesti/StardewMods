using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.Buffs;
using StardewValley.Enchantments;
using StardewValley.Tools;
using SObject = StardewValley.Object;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>A bonus to the player's skill levels.</summary>
/// <param name="Fishing">The bonus to the fishing level.</param>
/// <param name="Luck">The bonus to the luck level.</param>
internal readonly record struct LevelBonus(float Fishing, float Luck)
{
    public static LevelBonus operator +(LevelBonus a, LevelBonus b) => new(LevelBonus.Round(a.Fishing + b.Fishing), LevelBonus.Round(a.Luck + b.Luck));
    public static LevelBonus operator -(LevelBonus a, LevelBonus b) => new(LevelBonus.Round(a.Fishing - b.Fishing), LevelBonus.Round(a.Luck - b.Luck));

    /// <summary>Remove leftovers from rounding, since the game drops any fraction of a level.</summary>
    /// <param name="value">The value to round.</param>
    private static float Round(float value)
    {
        return MathF.Round(value, 3);
    }
}

/// <summary>Everything about the player which affects the odds or amount from any kind of source. Conditions which the row names, like a letter received or a special order, aren't part of it.</summary>
/// <remarks>Sources should only read these values from this record, so the row can also work out the odds for a changed copy. To support a new value, add it here and in <see cref="FromPlayer"/>.</remarks>
internal record PlayerValues
{
    /*********
    ** Accessors
    *********/
    /****
    ** Skills
    ****/
    /// <summary>The fishing skill, without any bonus.</summary>
    public int FishingSkill { get; init; }

    /// <summary>The luck skill, without any bonus.</summary>
    public int LuckSkill { get; init; }

    /// <summary>The total bonus from food, drinks, other buffs, and equipment.</summary>
    public LevelBonus Bonus { get; init; }

    /// <summary>The part of the <see cref="Bonus"/> from each buff, by buff ID. A food or drink replaces the buff with the same ID.</summary>
    public IReadOnlyDictionary<string, LevelBonus> Buffs { get; init; } = new Dictionary<string, LevelBonus>();

    /// <summary>The lowest fishing level to use, for a line which already says that the player needs it.</summary>
    public int MinFishingLevel { get; init; }

    /// <summary>The fishing level, including any bonus.</summary>
    public int FishingLevel => Math.Max(this.FishingSkill + (int)this.Bonus.Fishing, this.MinFishingLevel);

    /// <summary>The luck level, including any bonus.</summary>
    public int LuckLevel => Math.Max(this.LuckSkill + (int)this.Bonus.Luck, 0);

    /// <summary>The combat level, including any bonus.</summary>
    public int CombatLevel { get; init; }

    /****
    ** Daily luck
    ****/
    /// <summary>The luck for today, which is the same for every player.</summary>
    public double SharedDailyLuck { get; init; }

    /// <summary>Whether the player has the Special Charm.</summary>
    public bool HasSpecialCharm { get; init; }

    /// <summary>The player's luck for today.</summary>
    /// <remarks>Derived from <see cref="Farmer.DailyLuck"/>.</remarks>
    public double DailyLuck => Math.Min(Math.Max(this.SharedDailyLuck + (this.HasSpecialCharm ? 0.025f : 0f), -0.20000000298023224), 0.20000000298023224);

    /****
    ** Equipment and progress
    ****/
    /// <summary>The fishing rod in the player's hand.</summary>
    public RodValues Rod { get; init; } = new();

    /// <summary>Whether the player is wearing the Burglar's Ring.</summary>
    public bool HasBurglarRing { get; init; }

    /// <summary>Whether the player is wearing a Lucky Ring, whose luck is part of the <see cref="Bonus"/>.</summary>
    public bool HasLuckyRing { get; init; }

    /// <summary>Whether the player read the Monster Compendium.</summary>
    public bool HasMonsterCompendium { get; init; }

    /// <summary>Whether the player carries a hoe with the Generous enchantment.</summary>
    public bool HasGenerousHoe { get; init; }

    /// <summary>The deepest mine floor reached by the player.</summary>
    public int DeepestMineLevel { get; init; }


    /*********
    ** Public methods
    *********/
    /// <summary>Get the values for a player.</summary>
    /// <param name="player">The player.</param>
    public static PlayerValues FromPlayer(Farmer player)
    {
        BuffEffects bonus = player.buffs.GetValues();
        return new PlayerValues
        {
            FishingSkill = player.fishingLevel.Value,
            LuckSkill = player.luckLevel.Value,
            Bonus = new LevelBonus(bonus.FishingLevel.Value, bonus.LuckLevel.Value),
            Buffs = player.buffs.AppliedBuffs.ToDictionary(p => p.Key, p => new LevelBonus(p.Value.effects.FishingLevel.Value, p.Value.effects.LuckLevel.Value)),
            CombatLevel = player.CombatLevel,

            SharedDailyLuck = player.team.sharedDailyLuck.Value,
            HasSpecialCharm = player.hasSpecialCharm,

            Rod = player.CurrentTool is FishingRod rod
                ? RodValues.FromRod(rod)
                : new RodValues(),
            HasBurglarRing = player.isWearingRing("526"),
            HasLuckyRing = player.isWearingRing("859"),
            HasMonsterCompendium = player.stats.Get("Book_Void") != 0,
            HasGenerousHoe = player.Items.OfType<Hoe>().Any(hoe => hoe.hasEnchantmentOfType<GenerousEnchantment>()),
            DeepestMineLevel = player.deepestMineLevel
        };
    }

    /// <summary>Get the bonus which the player has from some buffs.</summary>
    /// <param name="buffIds">The buff IDs.</param>
    public LevelBonus GetBonus(IEnumerable<string> buffIds)
    {
        return buffIds.Aggregate(new LevelBonus(), (sum, id) => sum + this.Buffs.GetValueOrDefault(id));
    }

    /// <summary>Get a copy with other buffs, which replace those with the same ID.</summary>
    /// <param name="buffs">The bonus from each buff to add, by buff ID.</param>
    public PlayerValues WithBuffs(IReadOnlyDictionary<string, LevelBonus> buffs)
    {
        Dictionary<string, LevelBonus> all = new(this.Buffs);
        LevelBonus bonus = this.Bonus;
        foreach ((string id, LevelBonus value) in buffs)
        {
            bonus = bonus - all.GetValueOrDefault(id) + value;
            all[id] = value;
        }
        return this with { Buffs = all, Bonus = bonus };
    }

    /// <summary>Get a copy with another fishing rod in the player's hand, including the bonus from its enchantment.</summary>
    /// <param name="rod">The fishing rod.</param>
    public PlayerValues WithRod(RodValues rod)
    {
        return this with { Rod = rod, Bonus = this.Bonus - this.Rod.Bonus + rod.Bonus };
    }

    /// <summary>Get a copy for a player who has the fishing level that a source needs.</summary>
    /// <param name="level">The fishing level, including any bonus.</param>
    public PlayerValues WithFishingLevel(int level)
    {
        return this with
        {
            FishingSkill = level - (int)this.Bonus.Fishing,
            MinFishingLevel = level
        };
    }
}

/// <summary>Everything about a fishing rod which affects the odds or amount. By default, this is a normal rod without bait or tackle.</summary>
internal record RodValues
{
    /*********
    ** Fields
    *********/
    /// <summary>The qualified ID for Magic Bait.</summary>
    public const string MagicBaitId = "(O)908";

    /// <summary>The qualified ID for Wild Bait.</summary>
    public const string WildBaitId = "(O)774";

    /// <summary>The qualified ID for Challenge Bait.</summary>
    public const string ChallengeBaitId = "(O)ChallengeBait";


    /*********
    ** Accessors
    *********/
    /// <summary>Whether this is a Training Rod.</summary>
    public bool IsTrainingRod { get; init; }

    /// <summary>Whether the rod can hold bait.</summary>
    public bool CanHoldBait { get; init; } = true;

    /// <summary>Whether the rod can hold tackle.</summary>
    public bool CanHoldTackle { get; init; } = true;

    /// <summary>Whether the rod has the Master enchantment.</summary>
    public bool HasMasterEnchantment { get; init; }

    /// <summary>The bonus which the player gets while holding the rod.</summary>
    /// <remarks>Derived from <see cref="Tool.AddEquipmentEffects"/>.</remarks>
    public LevelBonus Bonus => new(Fishing: this.HasMasterEnchantment ? 1 : 0, Luck: 0);

    /// <summary>Whether the rod has a Curiosity Lure.</summary>
    public bool HasCuriosityLure { get; init; }

    /// <summary>The qualified item ID for the bait, if any.</summary>
    public string? BaitId { get; init; }

    /// <summary>The bait's internal name, or an empty string if there's no bait.</summary>
    public string BaitName { get; init; } = "";

    /// <summary>The qualified ID of the fish which the bait targets, if any.</summary>
    public string? TargetId { get; init; }


    /*********
    ** Public methods
    *********/
    /// <summary>Get the values for a fishing rod.</summary>
    /// <param name="rod">The fishing rod.</param>
    public static RodValues FromRod(FishingRod rod)
    {
        RodValues values = new()
        {
            IsTrainingRod = rod.QualifiedItemId.Contains("TrainingRod"),
            CanHoldBait = rod.CanUseBait(),
            CanHoldTackle = rod.CanUseTackle(),
            HasMasterEnchantment = rod.hasEnchantmentOfType<MasterEnchantment>(),
            HasCuriosityLure = rod.HasCuriosityLure()
        };
        return values.WithBait(rod.GetBait());
    }

    /// <summary>Get a copy with other bait.</summary>
    /// <param name="bait">The bait, or <c>null</c> for no bait.</param>
    public RodValues WithBait(SObject? bait)
    {
        return this with
        {
            BaitId = bait?.QualifiedItemId,
            BaitName = bait?.Name ?? "",
            TargetId = bait is { QualifiedItemId: "(O)SpecificBait", preservedParentSheetIndex.Value: { } fishId } ? ItemRegistry.type_object + fishId : null
        };
    }

    /// <summary>Get this rod if it can hold bait, else another one with the same attachments which can.</summary>
    public RodValues ForBait()
    {
        return this.CanHoldBait ? this : this.ToBetterRod();
    }

    /// <summary>Get this rod if it can hold tackle, else another one with the same attachments which can.</summary>
    public RodValues ForTackle()
    {
        return this.CanHoldTackle ? this : this.ToBetterRod();
    }

    /// <summary>Get a copy which isn't a Training Rod, and which has no bait or tackle.</summary>
    public RodValues WithoutAttachments()
    {
        return this.WithBait(null) with { IsTrainingRod = false, HasCuriosityLure = false };
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get a normal rod which can hold bait and tackle, and has the same ones as this rod.</summary>
    private RodValues ToBetterRod()
    {
        return this with { IsTrainingRod = false, HasMasterEnchantment = false, CanHoldBait = true, CanHoldTackle = true };
    }
}
