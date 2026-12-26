using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.GameData.Buffs;
using StardewValley.GameData.Objects;
using SObject = StardewValley.Object;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>A food or drink which raises the fishing or luck level.</summary>
/// <param name="Name">The display name.</param>
/// <param name="IsDrink">Whether the player drinks it.</param>
/// <param name="Duration">How long the bonus lasts in milliseconds.</param>
/// <param name="Buffs">The bonus from each buff that it applies, by buff ID.</param>
/// <remarks>Derived from <see cref="SObject.GetFoodOrDrinkBuffs"/>.</remarks>
internal record Meal(string Name, bool IsDrink, int Duration, IReadOnlyDictionary<string, LevelBonus> Buffs)
{
    /*********
    ** Accessors
    *********/
    /// <summary>The total bonus.</summary>
    public LevelBonus Bonus { get; } = Buffs.Values.Aggregate(new LevelBonus(), (sum, bonus) => sum + bonus);


    /*********
    ** Public methods
    *********/
    /// <summary>Get every food and drink in the game data which raises the fishing or luck level.</summary>
    public static IEnumerable<Meal> GetAll()
    {
        foreach ((string id, ObjectData data) in Game1.objectData)
        {
            if (data?.Buffs is not { Count: > 0 } || data.Edibility <= SObject.inedible)
                continue;

            int duration = 0;
            Dictionary<string, LevelBonus> buffs = [];
            foreach (ObjectBuffData? buff in data.Buffs)
            {
                if (buff != null && Meal.TryReadBuff(buff, data.IsDrink, out string buffId, out LevelBonus bonus, out int buffDuration))
                {
                    buffs[buffId] = bonus;
                    duration = Math.Max(duration, buffDuration);
                }
            }

            if (buffs.Count > 0)
                yield return new Meal(ItemRegistry.GetDataOrErrorItem(ItemRegistry.type_object + id).DisplayName, data.IsDrink, duration, buffs);
        }
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Read a buff, if it changes the fishing or luck level.</summary>
    /// <param name="data">The raw data.</param>
    /// <param name="isDrink">Whether the player drinks the item.</param>
    /// <param name="id">The buff ID. A buff replaces another one with the same ID.</param>
    /// <param name="bonus">The bonus to each level.</param>
    /// <param name="duration">How long it lasts in milliseconds.</param>
    private static bool TryReadBuff(ObjectBuffData data, bool isDrink, out string id, out LevelBonus bonus, out int duration)
    {
        BuffData? shared = null;
        id = isDrink ? "drink" : "food";
        if (!string.IsNullOrWhiteSpace(data.BuffId))
        {
            id = data.BuffId;
            DataLoader.Buffs(Game1.content).TryGetValue(id, out shared);
        }

        bonus =
            new LevelBonus(data.CustomAttributes?.FishingLevel ?? 0, data.CustomAttributes?.LuckLevel ?? 0)
            + new LevelBonus(shared?.Effects?.FishingLevel ?? 0, shared?.Effects?.LuckLevel ?? 0);
        duration = data.Duration switch
        {
            Buff.ENDLESS => int.MaxValue,
            0 => shared?.Duration == Buff.ENDLESS ? int.MaxValue : shared?.Duration ?? 0,
            _ => data.Duration * Game1.realMilliSecondsPerGameMinute
        };
        return duration > 0 && bonus != new LevelBonus();
    }
}
