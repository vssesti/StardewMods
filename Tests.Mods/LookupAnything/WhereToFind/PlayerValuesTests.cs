using System.Collections.Generic;
using FluentAssertions;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;
using StardewValley;
using StardewValley.Buffs;
using StardewValley.Enchantments;
using StardewValley.Objects;
using StardewValley.Tools;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Unit tests for <see cref="PlayerValues"/>.</summary>
[TestFixture]
internal class PlayerValuesTests
{
    /*********
    ** Unit tests
    *********/
    [SetUp]
    public void SetUp()
    {
        GameSetup.Reset();
        Game1.player.fishingLevel.Value = 5;
    }

    /// <summary>Test that the levels and luck are the same as those which the game calculates.</summary>
    /// <param name="sharedLuck">The luck for the day.</param>
    /// <param name="hasCharm">Whether the player has the Special Charm.</param>
    /// <param name="fishingBuff">The bonus or penalty to the fishing level.</param>
    /// <param name="luckBuff">The bonus or penalty to the luck level.</param>
    [Test, Combinatorial]
    public void MatchesGame([Values(-0.1, 0, 0.1, 0.19)] double sharedLuck, [Values] bool hasCharm, [Values(-9, -0.5f, 0, 1.6f, 4)] float fishingBuff, [Values(-2, 0, 0.9f, 3)] float luckBuff)
    {
        Farmer player = Game1.player;
        player.team.sharedDailyLuck.Value = sharedLuck;
        player.hasSpecialCharm = hasCharm;
        player.buffs.Apply(new Buff("food", duration: 1000, effects: new BuffEffects { FishingLevel = { Value = fishingBuff }, LuckLevel = { Value = luckBuff } }, iconTexture: Game1.smallFont.Texture, iconSheetIndex: 0));
        player.leftRing.Value = new Ring("859");
        GameWorld.HoldRod().enchantments.Add(new MasterEnchantment());

        PlayerValues values = PlayerValues.FromPlayer(player);
        values.DailyLuck.Should().Be(player.DailyLuck);
        values.FishingLevel.Should().Be(player.FishingLevel);
        values.LuckLevel.Should().Be(player.LuckLevel);
    }

    /// <summary>Test that a player who has the level that a source needs keeps their bonus, and never has less than that level.</summary>
    [Test]
    public void WithFishingLevel()
    {
        PlayerValues values = new PlayerValues { FishingSkill = 5 }.WithFishingLevel(8);
        values.FishingLevel.Should().Be(8);

        PlayerValues withFood = values.WithBuffs(new Dictionary<string, LevelBonus> { ["food"] = new(Fishing: 4, Luck: 0) });
        withFood.FishingLevel.Should().Be(12);

        PlayerValues withOtherFood = withFood.WithFishingLevel(14).WithBuffs(new Dictionary<string, LevelBonus> { ["food"] = new(Fishing: 0, Luck: 5) });
        withOtherFood.FishingLevel.Should().Be(14, because: "the source still needs it");
        withOtherFood.LuckLevel.Should().Be(5);
    }

    /// <summary>Test that another rod loses the bonus from the enchantment on the current one.</summary>
    [Test]
    public void WithRod()
    {
        FishingRod rod = GameWorld.HoldRod();
        rod.enchantments.Add(new MasterEnchantment());

        PlayerValues values = PlayerValues.FromPlayer(Game1.player);
        values.FishingLevel.Should().Be(6);
        values.WithRod(new RodValues()).FishingLevel.Should().Be(5);
        values.WithRod(values.Rod with { HasCuriosityLure = true }).FishingLevel.Should().Be(6);
    }
}
