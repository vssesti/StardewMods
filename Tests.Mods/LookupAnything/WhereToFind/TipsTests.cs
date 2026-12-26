using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Microsoft.Xna.Framework;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;
using StardewValley;
using StardewValley.Enchantments;
using StardewValley.GameData.Locations;
using StardewValley.GameData.Machines;
using StardewValley.GameData.Objects;
using StardewValley.Objects;
using StardewValley.Tools;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Tests for the tips which show how to raise the odds or amount.</summary>
[TestFixture]
internal class TipsTests
{
    /*********
    ** Unit tests
    *********/
    /// <summary>Prepare the player from the approved spec's example rows.</summary>
    [SetUp]
    public void SetUp()
    {
        GameSetup.Reset();
        GameWorld.Load("Riverland");
        Game1.player.fishingLevel.Value = 5;
        Game1.player.combatLevel.Value = 10;
        Game1.player.deepestMineLevel = 120;
        Game1.player.timesReachedMineBottom = 1;
        Game1.player.stats.Set("GeodesCracked", 100u);
        Game1.player.team.sharedDailyLuck.Value = 0;
        GameWorld.HoldRod();
    }

    [TearDown]
    public void TearDown()
    {
        GameSetup.LoadData();
    }

    /****
    ** Example rows
    ****/
    /// <summary>Test the example rows in the approved spec, except those with a part that's left out there.</summary>
    [Test]
    public void Show_SpecExamples()
    {
        // Ghostfish
        TipsTests.Show("(O)156").Should().Equal(
            "Fishing, mine floors 20 and 60: 24% per cast",
            "    with Ghostfish Bait: up to 76%",
            "    at fishing level 10: 26%",
            "    after eating Seafoam Pudding (+4 fishing): 26%",
            "Ghost, mine floors 51 to 79: 8.0% (1 in 13) per kill",
            "    with the Burglar's Ring: 15%, 1 to 2",
            "More per kill: 3% chance of a second one after reading the Monster Compendium",
            "More per cast: 25% chance of a second one with Wild Bait",
            "More per cast: up to 3 at once with Challenge Bait"
        );

        // Cave Jelly
        TipsTests.Show("(O)CaveJelly").Should().Equal(
            "Fishing, mine floor 60: 5.2% (1 in 19) per cast",
            "    after eating Magic Rock Candy (+5 luck): 18%",
            "    after drinking Ginger Ale (+1 luck): 7.8% (1 in 13)",
            "    with a Lucky Ring (+1 luck): 7.8% (1 in 13)",
            "Fishing, mine floor 20: 5.1% (1 in 19) per cast",
            "    after eating Magic Rock Candy (+5 luck): 18%",
            "    after drinking Ginger Ale (+1 luck): 7.7% (1 in 13)",
            "    with a Lucky Ring (+1 luck): 7.7% (1 in 13)",
            "Fishing, mine floor 100: 4.8% (1 in 21) per cast",
            "    after eating Magic Rock Candy (+5 luck): 29%",
            "    after drinking Ginger Ale (+1 luck): 9.6% (1 in 10)",
            "    with a Lucky Ring (+1 luck): 9.6% (1 in 10)"
        );

        // Catfish
        TipsTests.Show("(O)143").Should().Equal(
            "Fishing, Sunny Farm (east), Pelican Town (river) or Cindersap Forest (river): up to 29% per cast, in Spring, Fall or Winter, in rain, 6:00 am to 12:00 am",
            "    with Catfish Bait: up to 99%",
            "    at fishing level 10: up to 31%",
            "    after eating Seafoam Pudding (+4 fishing): up to 30%",
            "    with Magic Bait: up to 8.0% (1 in 13) now",
            "Fishing, Secret Woods: 26% per cast, in rain, 6:00 am to 12:00 am",
            "    with Catfish Bait: 85%",
            "    at fishing level 10: 28%",
            "    after eating Seafoam Pudding (+4 fishing): 27%",
            "    with Magic Bait: 26% now",
            "Fishing, Witch's Swamp: 25% per cast, in rain, 6:00 am to 12:00 am",
            "    with Catfish Bait: 86%",
            "    at fishing level 10: 26%",
            "    after eating Seafoam Pudding (+4 fishing): 26%",
            "    with the Master enchantment on your rod (+1 fishing): 26%",
            "    with Magic Bait: 25% now",
            "More per cast: 25% chance of a second one with Wild Bait",
            "More per cast: up to 3 at once with Challenge Bait"
        );

        // Stonefish
        TipsTests.Show("(O)158").Should().Equal(
            "Fishing, mine floor 20: 5.5% (1 in 18) per cast",
            "    with Stonefish Bait: 16%",
            "    with a Curiosity Lure: 11%",
            "    at fishing level 10: 7.5% (1 in 13)",
            "    after eating Seafoam Pudding (+4 fishing): 7.1% (1 in 14)",
            "    with the Master enchantment on your rod (+1 fishing): 5.9% (1 in 17)",
            "More per cast: 25% chance of a second one with Wild Bait",
            "More per cast: up to 3 at once with Challenge Bait"
        );

        // Legend
        TipsTests.Show("(O)163").Should().Equal(
            "Fishing, Mountains: 10% per cast, in Spring, in rain, once, fishing level 10",
            "    with a Curiosity Lure: 20%",
            "    with Legend Bait: up to 19%", // the approved spec says 18%, which the user corrected on 2026-12-26: the bait gives 18% or 19% depending on the time
            "    with Magic Bait: 10% now",
            "More per cast: up to 3 at once with Challenge Bait"
        );

        // Dwarf Gadget
        TipsTests.Show("(O)122").Should().Equal(
            "Magma Geode: 3.8% (1 in 26) per geode",
            "Artifact Trove: 3.6% (1 in 28) per trove",
            "Omni Geode: 1.1% (1 in 89) per geode",
            "Digging, mine floors 41 to 79: 0.1% (1 in 1,016) per dig",
            "More per dig: 25% chance of a second one with the Generous enchantment on your hoe"
        );

        // Alamite
        FindRow alamite = TipsTests.GetRow("(O)538");
        alamite.Lines.Should().NotBeEmpty();
        alamite.HasTips.Should().BeFalse(because: "only geodes give it");
    }

    /// <summary>Test the example row for Carp, whose other three places aren't listed in the approved spec.</summary>
    [Test]
    public void Show_SpecExamples_Carp()
    {
        string[] lines = TipsTests.Show("(O)142");
        lines.Count(line => line.StartsWith("Fishing, ")).Should().Be(4);
        TipsTests.GetTips(lines, "Fishing, Secret Woods: 41% per cast").Should().Equal(
            "with Carp Bait: 98%",
            "with a Training Rod: 53%",
            "at fishing level 10: 46%",
            "after eating Seafoam Pudding (+4 fishing): 45%",
            "with the Master enchantment on your rod (+1 fishing): 42%"
        );
        foreach (string line in lines.Where(line => line.StartsWith("Fishing, ")))
            TipsTests.GetTips(lines, line).Should().NotBeEmpty();
        lines[^2..].Should().Equal(
            "More per cast: 25% chance of a second one with Wild Bait",
            "More per cast: up to 3 at once with Challenge Bait"
        );
    }

    /// <summary>Test the example row for Woodskip on the forest farm, whose tips for the Secret Woods aren't listed in the approved spec.</summary>
    [Test]
    public void Show_SpecExamples_Woodskip()
    {
        GameWorld.Load("Forest");

        string[] lines = TipsTests.Show("(O)734");
        TipsTests.GetTips(lines, "Fishing, Secret Woods: 19% per cast").Should().HaveCount(4);
        TipsTests.GetTips(lines, "Fishing, Sunny Farm: 1.5% (1 in 67) per cast").Should().Equal(
            "with Woodskip Bait: 8.1% (1 in 12)",
            "on a day with the best luck: 6.0% (1 in 17)",
            "with the Special Charm: 2.4% (1 in 41)",
            "at fishing level 10: 2.0% (1 in 50)",
            "after eating Seafoam Pudding (+4 fishing): 1.9% (1 in 53)",
            "with the Master enchantment on your rod (+1 fishing): 1.6% (1 in 63)"
        );
        lines[^2..].Should().Equal(
            "More per cast: 25% chance of a second one with Wild Bait",
            "More per cast: up to 3 at once with Challenge Bait"
        );
    }

    /****
    ** Changes the player already has
    ****/
    /// <summary>Test that a change which lowers the odds, or which doesn't change the shown text, isn't listed.</summary>
    [Test]
    public void OnlyWhatHelps()
    {
        // lower odds
        string[] ghostfish = TipsTests.Show("(O)156");
        ghostfish.Should().NotContain(line => line.Contains("Curiosity Lure"), because: "it lowers the odds from 24% to 22%");
        GameWorld.HoldRod("curiosity lure");
        RowData.Show("(O)156").Should().Contain(line => line.StartsWith("Fishing, mine floor 20: 22% per cast"), because: "the reason above must stay true");

        // same text
        GameWorld.HoldRod();
        ghostfish.Should().NotContain(line => line.Contains("Master enchantment"));
        ((FishingRod)Game1.player.CurrentTool).enchantments.Add(new MasterEnchantment());
        Game1.player.buffs.Dirty = true;
        Game1.player.FishingLevel.Should().Be(6);
        RowData.Show("(O)156").Should().Contain("Fishing, mine floors 20 and 60: 24% per cast", because: "the reason above must stay true");

        // one line but not the other: a luck food helps a jelly, and lowers the odds for a fish
        TipsTests.Show("(O)143").Should().NotContain(line => line.Contains("luck"));
    }

    /// <summary>Test that a change which the player already has isn't listed.</summary>
    [Test]
    public void AlreadyDone_Rings()
    {
        // alone
        TipsTests.Wear(new Ring("526"));
        TipsTests.Show("(W)5").Should().Equal(
            "Skeleton, mine floors 71 to 79 or Quarry Mine: 7.8% (1 in 13) per kill, 1 to 2",
            "More per kill: 3% chance of a second one after reading the Monster Compendium"
        );
        TipsTests.Wear(new Ring("859"));
        TipsTests.Show("(O)CaveJelly").Should().Contain("Fishing, mine floor 20: 7.7% (1 in 13) per cast").And.NotContain(line => line.Contains("Lucky Ring"));

        // combined
        CombinedRing combined = new();
        combined.combinedRings.Add(new Ring("526"));
        combined.combinedRings.Add(new Ring("859"));
        TipsTests.Wear(combined);
        TipsTests.Show("(W)5").Should().NotContain(line => line.Contains("Burglar"));
        TipsTests.Show("(O)CaveJelly").Should().NotContain(line => line.Contains("Lucky Ring"));
    }

    /// <summary>Test that the bait and tackle in the rod aren't listed, and that other bait replaces it.</summary>
    [Test]
    public void AlreadyDone_Rod()
    {
        GameWorld.HoldRod("target 143", "curiosity lure");
        TipsTests.Show("(O)143").Should().NotContain(line => line.Contains("Catfish Bait") || line.Contains("Curiosity Lure"));
        TipsTests.Show("(O)142").Should().Contain(line => line.StartsWith("    with Carp Bait: "));

        GameWorld.HoldRod("magic bait");
        TipsTests.Show("(O)143").Should().NotContain(line => line.Contains("Magic Bait"));

        GameWorld.HoldRod("training rod");
        TipsTests.Show("(O)142").Should().NotContain(line => line.Contains("with a Training Rod"));

        // the rod's own enchantment
        FishingRod rod = GameWorld.HoldRod();
        rod.enchantments.Add(new MasterEnchantment());
        Game1.player.buffs.Dirty = true;
        TipsTests.Show("(O)158").Should().NotContain(line => line.Contains("Master"));

        // bait which catches more fish
        GameWorld.HoldRod("bait 774");
        string[] withWildBait = TipsTests.Show("(O)156");
        withWildBait[0].Should().Be("Fishing, mine floors 20 and 60: 24% per cast, 1 to 2");
        withWildBait.Should().Contain("    with Ghostfish Bait: up to 76%, 1", because: "the other bait only gives one at a time");
        withWildBait.Should().NotContain(line => line.Contains("Wild Bait")).And.Contain("More per cast: up to 3 at once with Challenge Bait");

        GameWorld.HoldRod("bait ChallengeBait");
        TipsTests.Show("(O)156").Should().NotContain(line => line.StartsWith("More per cast"), because: "Wild Bait gives fewer fish than Challenge Bait");
    }

    /// <summary>Test that skills, food, and luck aren't listed once the player has them.</summary>
    [Test]
    public void AlreadyDone_LevelsAndLuck()
    {
        // skill, even if a debuff lowers the level
        Game1.player.fishingLevel.Value = 10;
        TipsTests.Show("(O)158").Should().NotContain(line => line.Contains("at fishing level")).And.Contain(line => line.Contains("Seafoam Pudding"));

        // a bonus isn't a skill
        Game1.player.fishingLevel.Value = 9;
        TipsTests.Eat("(O)265");
        Game1.player.FishingLevel.Should().Be(13);
        TipsTests.Show("(O)158").Should().Contain(line => line.Contains("at fishing level 10")).And.NotContain(line => line.Contains("Seafoam Pudding"));

        // luck
        TipsTests.Eat("(O)279");
        TipsTests.Eat("(O)903");
        TipsTests.Show("(O)CaveJelly").Should().NotContain(line => line.Contains("after eating Magic") || line.Contains("Ginger Ale")).And.Contain(line => line.Contains("with a Lucky Ring"));

        // daily luck
        GameWorld.Load("Forest");
        Game1.player.team.sharedDailyLuck.Value = 0.1;
        Game1.player.hasSpecialCharm = true;
        TipsTests.Show("(O)734").Should().NotContain(line => line.Contains("best luck") || line.Contains("Special Charm"));
    }

    /// <summary>Test that a food replaces the current food, but not the current drink.</summary>
    [Test]
    public void ReplacesFood()
    {
        TipsTests.Eat("(O)204"); // Lucky Lunch: +3 luck
        TipsTests.Eat("(O)903"); // Ginger Ale: +1 luck
        Game1.player.LuckLevel.Should().Be(4);

        PlayerValues player = PlayerValues.FromPlayer(Game1.player);
        PlayerValues pudding = PlayerChange.GetAll(new HashSet<SourceKind> { SourceKind.Fishing }, ItemRegistry.Create("(O)143"), player, new SourceReader(new TestMonitor(null))).Single(p => p.Text.Contains("Seafoam Pudding")).Apply(player);
        (pudding.FishingLevel, pudding.LuckLevel).Should().Be((9, 1));
        (player.FishingLevel, player.LuckLevel).Should().Be((5, 4), because: "the original isn't changed");
    }

    /****
    ** Lines which need something
    ****/
    /// <summary>Test that the tips for a line are for a player who has what it needs.</summary>
    [Test]
    public void LineNeeds()
    {
        // fishing level
        Game1.locationData["Woods"].Fish.Add(new SpawnFishData { Id = "level", ItemId = "(O)128", MinFishingLevel = 8, Chance = 0.5f }); // Pufferfish, only from 12:00 to 16:00
        string[] pufferfish = TipsTests.Show("(O)128");
        string line = pufferfish.Single(p => p.StartsWith("Fishing, Secret Woods: ") && p.EndsWith("fishing level 8"));
        double before = TipsTests.GetPercent(line);
        string[] tips = TipsTests.GetTips(pufferfish, line);
        TipsTests.GetPercent(tips.Single(p => p.StartsWith("at fishing level 10: "))).Should().BeGreaterThan(before);
        TipsTests.GetPercent(tips.Single(p => p.StartsWith("after eating Seafoam Pudding"))).Should().BeGreaterThan(before);

        // a level which the line names isn't a tip, even if part of it comes from food
        Game1.player.fishingLevel.Value = 3;
        TipsTests.Eat("(O)265");
        Game1.locationData["Woods"].Fish.Add(new SpawnFishData { Id = "highest level", ItemId = "(O)129", MinFishingLevel = 10, Chance = 0.5f });
        string[] anchovy = TipsTests.Show("(O)129");
        TipsTests.GetTips(anchovy, anchovy.Single(p => p.StartsWith("Fishing, Secret Woods: ") && p.EndsWith("fishing level 10"))).Should().NotBeEmpty().And.NotContain(p => p.StartsWith("at fishing level"));

        // Magic Bait
        string[] midnightSquid = TipsTests.Show("(O)799"); // Spook Fish
        line = midnightSquid.Single(p => p.EndsWith("with Magic Bait") && !p.StartsWith(" "));
        TipsTests.GetTips(midnightSquid, line).Should().NotBeEmpty().And.NotContain(p => p.Contains("Bait"), because: "other bait would replace the one that the line needs");
    }

    /// <summary>Test the tips for a player whose Training Rod can't catch the item, or can't hold bait and tackle.</summary>
    [Test]
    public void RodSlots()
    {
        GameWorld.HoldRod("training rod");

        // can't catch it
        string[] pufferfish = TipsTests.Show("(O)158");
        pufferfish[0].Should().EndWith(", not with the Training Rod");
        pufferfish.Should().Contain("    with Stonefish Bait: 16%, needs a rod that holds bait");
        pufferfish.Should().Contain("    with a Curiosity Lure: 11%, needs a rod that holds tackle");
        pufferfish.Should().NotContain(line => line.Contains("with a Training Rod"));
        pufferfish.Should().Contain("More per cast: 25% chance of a second one with Wild Bait, needs a rod that holds bait");

        // can catch it, but another rod loses the Training Rod's bonus
        string[] carp = TipsTests.Show("(O)142");
        TipsTests.GetTips(carp, "Fishing, Secret Woods: 53% per cast").Should().Contain("with Carp Bait: 98%, needs a rod that holds bait");

        // no rod
        Game1.player.Items.Clear();
        TipsTests.Show("(O)158").Should().Contain("    with Stonefish Bait: 16%").And.NotContain(line => line.Contains("needs a rod"));

        // a rod which holds bait but no tackle
        Game1.player.Items.Add(ItemRegistry.Create("(T)FiberglassRod"));
        TipsTests.Show("(O)158").Should().Contain("    with Stonefish Bait: 16%").And.Contain("    with a Curiosity Lure: 11%, needs a rod that holds tackle");
    }

    /// <summary>Test that lines with nothing left to catch, or with a fixed result, have no tips.</summary>
    [Test]
    public void NoTips()
    {
        // already caught
        Game1.player.fishCaught["(O)163"] = [1, 1, 1];
        TipsTests.Show("(O)163").Should().Equal("Fishing, Mountains: already caught, once");

        // not found
        TipsTests.GetRow("(O)24").HasTips.Should().BeFalse();
        TipsTests.GetRow("(O)24").Lines.Should().BeEmpty();

        // hidden
        TipsTests.GetRow("(O)162", showUncaughtFish: false).HasTips.Should().BeFalse();
        new ItemFinder(new TestMonitor(null)).GetRow(ItemRegistry.Create("(O)156"), showUncaughtFish: false).Entries.Should().ContainSingle().Which.Text.Should().StartWith("Ghost, ");
    }

    /****
    ** Places and times
    ****/
    /// <summary>Test that a line for several places has one tip with the highest odds.</summary>
    [Test]
    public void SeveralPlaces()
    {
        // anywhere
        string[] jelly = TipsTests.Show("(O)169"); // Driftwood
        string line = jelly.Single(p => p.StartsWith("Fishing, anywhere outside the mines: up to "));
        string[] tips = TipsTests.GetTips(jelly, line);
        tips.Should().OnlyHaveUniqueItems();
        tips.Select(p => p.Split(": ")[0]).Should().OnlyHaveUniqueItems();
        tips.Should().OnlyContain(p => p.Contains(": up to ") || p.Contains("better odds"));

        // the whole farm
        GameWorld.Load("Wilderness");
        string[] bass = TipsTests.Show("(O)702"); // Chub
        line = bass.Single(p => p.StartsWith("Fishing, Sunny Farm: "));
        TipsTests.GetTips(bass, line).Should().Contain(p => p.StartsWith("with Chub Bait: ")).And.NotContain(p => p.Contains("up to"), because: "every pond has the same odds");
    }

    /// <summary>Test that a festival line gets its own tips, and that nothing is available 'now' on another day.</summary>
    [Test]
    public void DuringFestival()
    {
        // on another day
        string[] squid = TipsTests.Show("(O)151");
        string line = squid.Single(p => p.Contains("during SquidFest"));
        TipsTests.GetTips(squid, line).Should().Contain(p => p.StartsWith("with Squid Bait: up to ")).And.NotContain(p => p.EndsWith(" now"));

        // during the festival
        GameWorld.SetDate(Season.Winter, 12, 1500);
        squid = TipsTests.Show("(O)151");
        line = squid.Single(p => p.Contains("during SquidFest"));
        TipsTests.GetTips(squid, line).Should().Contain(p => p.StartsWith("with Squid Bait: ") && !p.Contains("up to"));
        TipsTests.GetTips(squid, squid.Single(p => p.Contains("in Winter, 6:00 pm"))).Should().NotContain(p => p.EndsWith(" now"), because: "the festival line already has the odds for now");
    }

    /// <summary>Test the order of the tips, and that this works for any kind of line which can get its odds again.</summary>
    [Test]
    public void Order()
    {
        // The odds only depend on which change was made. This line is for another time.
        PlayerValues player = PlayerValues.FromPlayer(Game1.player);
        FindLine line = new("Example", [], new FindOdds.Chance(0.2, "per cast"), FindAmount.One)
        {
            Recounts = [
                new FindRecount(SourceKind.Fishing, player, GetOdds, _ => FindAmount.One)
                {
                    IsNow = false,
                    GetOddsNow = changed => changed.Rod.BaitId == RodValues.MagicBaitId ? new FindOdds.Chance(0.9, "per cast") : null
                }
            ]
        };

        TipFinder tips = new(new SourceReader(new TestMonitor(null)), [line], ItemRegistry.Create("(O)143"), player);
        tips.GetTips([line]).Should().Equal(
            "with Catfish Bait: 50%",
            "with a Curiosity Lure: 40%",
            "with the Special Charm: 40%",
            "with Magic Bait: 30%",
            "with Magic Bait: 90% now"
        );

        static FindOdds GetOdds(PlayerValues changed)
        {
            double chance = changed switch
            {
                { Rod.TargetId: not null } => 0.5,
                { Rod.HasCuriosityLure: true } or { HasSpecialCharm: true } => 0.4,
                { Rod.BaitId: not null } => 0.3,
                _ => 0.1
            };
            return new FindOdds.Chance(chance, "per cast");
        }
    }

    /// <summary>Test that the tips for a line whose times all have the same odds show the best time after the change.</summary>
    [Test]
    public void TiedTimes()
    {
        // With Magic Bait, Squid has the same odds at any time of the Night Market. Other bait only catches it in the evening.
        GameWorld.SetDate(Season.Winter, 12, 2200);
        GameWorld.HoldRod("magic bait", "curiosity lure");
        string[] squid = TipsTests.Show("(O)151");
        string line = squid.Single(p => p.Contains("during the Night Market"));
        line.Should().NotContain("up to", because: "every time has the same odds");
        string tip = TipsTests.GetTips(squid, line).Should().ContainSingle(p => p.StartsWith("with Squid Bait: up to ")).Which;

        GameWorld.HoldRod("target 151", "curiosity lure");
        TipsTests.GetPercent(RowData.Show("(O)151").Single(p => p.Contains("during the Night Market"))).Should().Be(TipsTests.GetPercent(tip));
    }

    /// <summary>Test that only times which can have the best or worst odds are used: those with the fewest or most other catches, if nothing else is different.</summary>
    [Test]
    public void TiedTimes_Extremes()
    {
        Get("y00", "y01", "y11").Should().Equal(["y00", "y11"], because: "the one in the middle can't be the best or worst");
        Get("y01", "y10").Should().Equal(["y01", "y10"], because: "different catches can't be compared");
        Get("y00", "y01", "n11").Should().Equal(["y00", "y01", "n11"], because: "the item's own requirements are different");
        Get("y01").Should().Equal("y01");

        static string[] Get(params string[] keys)
        {
            FishingMoment[] moments = LocationCatches.GetExtremes(keys.Select((key, i) => (new FishingMoment(Season.Spring, false, i, []), key)).ToArray());
            return moments.Select(p => keys[p.Time]).ToArray();
        }
    }

    /// <summary>Test that every tied time is used if the player has bait for another fish, since fewer other catches can then be worse.</summary>
    [Test]
    public void TiedTimes_OtherBait()
    {
        GameWorld.SetDate(Season.Winter, 10, 1200);
        GameWorld.HoldRod("target 143");
        AddFish("Woods", "(O)129", -103, 1, "SEASON Spring Summer", minLevel: 10);
        AddFish("Woods", "(O)130", -102, 1, "SEASON Spring Summer", minLevel: 10);
        AddFish("Woods", "(O)131", -101, 1, "SEASON Summer", minLevel: 10);
        AddFish("Woods", "(O)128", -100, 0.3f, "SEASON Spring Summer Fall");

        string[] pufferfish = TipsTests.Show("(O)128");
        TipsTests.GetTips(pufferfish, "Fishing, Secret Woods: up to 12% per cast, in Spring, Summer or Fall").Should().Contain("at fishing level 10: up to 30%");
    }

    /// <summary>Test that every tied time is used if a location borrows fish from another one, since fewer other catches there can be worse here.</summary>
    [Test]
    public void TiedTimes_BorrowedFish()
    {
        GameWorld.SetDate(Season.Winter, 10, 1200);
        Game1.locationData["Farm_Riverland"].Fish.Clear();
        Game1.locationData["Woods"].Fish.Clear();
        Game1.locationData["Farm_Riverland"].Fish.Add(new SpawnFishData { Id = "borrow", ItemId = "LOCATION_FISH Woods BOBBER_X BOBBER_Y WATER_DEPTH", Chance = 0.5f });
        AddFish("Farm_Riverland", "(O)128", 10, 0.3f, "SEASON Spring Summer Fall");
        AddFish("Woods", "(O)136", -10, 1, "SEASON Spring Summer", minLevel: 10);
        AddFish("Woods", "(O)390", -20, 1, "SEASON Summer", minLevel: 10);

        string[] pufferfish = TipsTests.Show("(O)128");
        TipsTests.GetTips(pufferfish, "Fishing, Sunny Farm: 15% per cast, in Spring, Summer or Fall").Should().Contain("at fishing level 10: up to 21%");
    }

    /// <summary>Test that nothing is available 'now' while a condition on the line isn't met, unless the change ignores it.</summary>
    [Test]
    public void NotNow()
    {
        Game1.locationData["Woods"].Fish.Add(new SpawnFishData { Id = "mail", ItemId = "(O)128", IgnoreFishDataRequirements = true, Precedence = -100, Chance = 0.3f, Condition = "SEASON Spring, PLAYER_HAS_MAIL Current Example.Mod_Mail" });
        string[] pufferfish = TipsTests.Show("(O)128");
        TipsTests.GetTips(pufferfish, pufferfish.Single(p => p.StartsWith("Fishing, Secret Woods: "))).Should().NotBeEmpty().And.NotContain(p => p.EndsWith(" now"));

        Game1.player.mailReceived.Add("Example.Mod_Mail");
        pufferfish = TipsTests.Show("(O)128");
        TipsTests.GetTips(pufferfish, "Fishing, Secret Woods: 30% per cast, in Spring").Should().Contain("with Magic Bait: 30% now");

        // Magic Bait ignores the date
        Game1.locationData["Woods"].Fish.Add(new SpawnFishData { Id = "date", ItemId = "(O)129", IgnoreFishDataRequirements = true, Precedence = -101, Chance = 0.4f, Condition = "DAY_OF_MONTH 20" });
        string[] anchovy = TipsTests.Show("(O)129");
        TipsTests.GetTips(anchovy, anchovy.Single(p => p.StartsWith("Fishing, Secret Woods: "))).Should().Contain(p => p.StartsWith("with Magic Bait: ") && p.EndsWith(" now"));
    }

    /// <summary>Test the tips for a fish from another mod which is only in one part of a mine floor.</summary>
    [Test]
    public void PartOfMineFloor()
    {
        Game1.locationData["UndergroundMine"].Fish.Add(new SpawnFishData { Id = "part", ItemId = "(O)128", IgnoreFishDataRequirements = true, Precedence = -100, Chance = 0.3f, Condition = "SEASON Spring", BobberPosition = new Rectangle(0, 0, 10, 10) });

        // in another season
        string[] pufferfish = TipsTests.Show("(O)128");
        TipsTests.GetTips(pufferfish, "Fishing, mine floor 60: 29% per cast, in Spring").Should().Contain("with Magic Bait: 29% now").And.Contain("with Pufferfish Bait: 62%");
        GameWorld.HoldRod("magic bait");
        RowData.Show("(O)128").Should().Contain("Fishing, mine floor 60: 29% per cast", because: "the tip must be true");

        // now
        GameWorld.HoldRod();
        Game1.season = Season.Spring;
        pufferfish = TipsTests.Show("(O)128");
        TipsTests.GetTips(pufferfish, "Fishing, mine floor 60: 29% per cast, in Spring").Should().Contain("with Pufferfish Bait: 62%").And.NotContain(p => p.EndsWith(" now"), because: "the line already has the odds for now");

        // with a condition which isn't met
        Game1.season = Season.Summer;
        Game1.locationData["UndergroundMine"].Fish[^1].Condition = "SEASON Spring, PLAYER_HAS_MAIL Current Example.Mod_Mail";
        TipsTests.Show("(O)128").Should().Contain(p => p.StartsWith("    with Pufferfish Bait: ")).And.NotContain(p => p.EndsWith(" now"));
    }

    /****
    ** Amounts
    ****/
    /// <summary>Test when the changes which only raise the amount are listed.</summary>
    [Test]
    public void AmountLines()
    {
        const string hoe = "More per dig: 25% chance of a second one with the Generous enchantment on your hoe";
        const string book = "More per kill: 3% chance of a second one after reading the Monster Compendium";

        // digging
        TipsTests.Show("(O)330").Should().Contain(hoe);
        TipsTests.Show("(O)156").Should().NotContain(hoe);
        Hoe enchanted = new();
        enchanted.enchantments.Add(new GenerousEnchantment());
        Game1.player.Items.Add(enchanted);
        TipsTests.Show("(O)330").Should().NotContain(hoe);

        // monsters
        TipsTests.Show("(O)766").Should().Contain(book);
        TipsTests.Show("(O)386").Should().Contain(book, because: "it helps even if a line has no highest amount");
        TipsTests.Show("(O)143").Should().NotContain(book);
        Game1.player.stats.Set("Book_Void", 1u);
        TipsTests.Show("(O)766").Should().NotContain(book);

        // fishing
        Game1.player.team.sharedDailyLuck.Value = 0.07;
        Game1.player.hasSpecialCharm = true;
        TipsTests.Show("(O)143").Should().Contain("More per cast: 30% chance of a second one with Wild Bait"); // 25% + 9.5% / 2
        TipsTests.Show("(O)168").Should().NotContain(line => line.StartsWith("More per cast"), because: "trash is caught without the minigame");
        TipsTests.Show("(O)CaveJelly").Should().NotContain(line => line.StartsWith("More per cast"));

        // order
        Game1.player.stats.Set("Book_Void", 0u);
        Game1.player.Items.Remove(enchanted);
        Game1.locationData["Woods"].Fish.Add(new SpawnFishData { Id = "a", ItemId = "(O)78", Chance = 0.2f });
        DataLoader.Monsters(Game1.content)["Ghost"] = DataLoader.Monsters(Game1.content)["Ghost"].Replace("768 .95", "78 .95");
        DataLoader.Fish(Game1.content)["78"] = DataLoader.Fish(Game1.content)["142"];
        TipsTests.Show("(O)78").Where(line => line.StartsWith("More ")).Select(line => line.Split(':')[0]).Should().Equal("More per dig", "More per kill", "More per cast", "More per cast");
    }

    /// <summary>Test the amounts for a player who read the Monster Compendium.</summary>
    [Test]
    public void MonsterCompendium()
    {
        RowData.Show("(O)156").Should().Contain("Ghost, mine floors 51 to 79: 8.0% (1 in 13) per kill");
        RowData.Show("(O)384").Should().Contain(line => line.StartsWith("Ghost, ") && line.EndsWith("20% per kill, 1 to 3"));

        Game1.player.stats.Set("Book_Void", 1u);
        RowData.Show("(O)156").Should().Contain("Ghost, mine floors 51 to 79: 8.0% (1 in 13) per kill, 1 to 2");
        RowData.Show("(O)384").Should().Contain(line => line.StartsWith("Ghost, ") && line.EndsWith("20% per kill, 1 to 4"), because: "the book copies a pile as one item");
        RowData.Show("(O)72").Should().Contain("Any mine monster, after mine floor 120 is reached: 0.1% (1 in 2,000) per kill, 1 to 2");
        TipsTests.Show("(O)156").Should().Contain("    with the Burglar's Ring: 15%, 1 to 4");

        TipsTests.Wear(new Ring("526"));
        RowData.Show("(O)384").Should().Contain(line => line.StartsWith("Ghost, ") && line.EndsWith("36% per kill, 1 to 8"));
    }

    /****
    ** Other mods
    ****/
    /// <summary>Test that food and drink from another mod is listed if it's the best one.</summary>
    [Test]
    public void OtherMods_Food()
    {
        Add("Stew", 6, 0, isDrink: false, 60);
        TipsTests.Show("(O)158").Should().Contain(line => line.StartsWith("    after eating Example Stew (+6 fishing): ")).And.NotContain(line => line.Contains("Seafoam"));

        Add("Tea", 2, 0, isDrink: true, 60);
        TipsTests.Show("(O)158").Should().Contain(line => line.StartsWith("    after drinking Example Tea (+2 fishing): "));

        // lasts longer, then by name
        Add("Roast", 6, 0, isDrink: false, 90);
        TipsTests.Show("(O)158").Should().Contain(line => line.Contains("Example Roast")).And.NotContain(line => line.Contains("Example Stew"));
        Add("Bread", 6, 0, isDrink: false, 90);
        TipsTests.Show("(O)158").Should().Contain(line => line.Contains("Example Bread")).And.NotContain(line => line.Contains("Example Roast"));

        // best for both skills
        Add("Feast", 7, 8, isDrink: false, 60);
        TipsTests.Show("(O)CaveJelly").Where(line => line.Contains("after eating")).Should().HaveCount(3).And.OnlyContain(line => line.StartsWith("    after eating Example Feast (+7 fishing, +8 luck): "));

        // a buff from the game's shared buffs, which doesn't replace the current food
        DataLoader.Buffs(Game1.content)["Example.Mod_Buff"] = new() { DisplayName = "Example", Duration = 60_000, Effects = new() { FishingLevel = 9 } };
        Game1.objectData["Example.Mod_Soup"] = new ObjectData { Name = "Soup", DisplayName = "Example Soup", Type = "Cooking", Edibility = 10, Buffs = [new() { BuffId = "Example.Mod_Buff" }] };
        ItemRegistry.ResetCache();
        TipsTests.Eat("(O)265");
        PlayerValues player = PlayerValues.FromPlayer(Game1.player);
        PlayerChange soup = PlayerChange.GetAll(new HashSet<SourceKind> { SourceKind.Fishing }, ItemRegistry.Create("(O)143"), player, new SourceReader(new TestMonitor(null))).Single(p => p.Text.Contains("Example Soup"));
        soup.Apply(player).FishingLevel.Should().Be(5 + 4 + 9);
        soup.IsDone(player).Should().BeFalse();
        soup.IsDone(soup.Apply(player)).Should().BeTrue();

        // not edible
        Game1.objectData["Example.Mod_Soup"].Edibility = -300;
        TipsTests.Show("(O)158").Should().NotContain(line => line.Contains("Example Soup"));

        static void Add(string name, int fishing, int luck, bool isDrink, int duration)
        {
            Game1.objectData[$"Example.Mod_{name}"] = new ObjectData
            {
                Name = name,
                DisplayName = $"Example {name}",
                Type = "Cooking",
                Edibility = 10,
                IsDrink = isDrink,
                Buffs = [new() { Duration = duration, CustomAttributes = new() { FishingLevel = fishing, LuckLevel = luck } }]
            };
            ItemRegistry.ResetCache();
        }
    }

    /// <summary>Test that monsters and fish from another mod get tips.</summary>
    [Test]
    public void OtherMods_Sources()
    {
        Game1.objectData["Example.Mod_Fish"] = new ObjectData { Name = "Example.Mod_Fish", DisplayName = "Example Fish", Type = "Fish", Category = -4 };
        DataLoader.Fish(Game1.content)["Example.Mod_Fish"] = "Example.Mod_Fish/20/dart/10/20/600 2600/spring summer fall winter/both/1/1/.1/.1/0/false";
        ItemRegistry.ResetCache();
        DataLoader.Monsters(Game1.content)["Example.Mod_Monster"] = "24/5/0/0/false/1000/Example.Mod_Fish .3/1/.01/4/2/.00/true/3/Example Monster";
        Game1.locationData["Woods"].Fish.Add(new SpawnFishData { Id = "a", ItemId = "(O)Example.Mod_Fish", Precedence = -100, ApplyDailyLuck = true });
        Game1.locationData["UndergroundMine"].Fish.Add(new SpawnFishData { Id = "b", ItemId = "(O)Example.Mod_Fish", Precedence = -100, IgnoreFishDataRequirements = true, Condition = "RANDOM 0.2 @addDailyLuck" });

        string[] lines = TipsTests.Show("(O)Example.Mod_Fish");
        TipsTests.GetTips(lines, "Example Monster: 30% per kill").Should().Equal("with the Burglar's Ring: 51%, 1 to 2");
        TipsTests.GetTips(lines, lines.Single(p => p.StartsWith("Fishing, Secret Woods: 20%"))).Should().Contain("on a day with the best luck: 30%").And.Contain("with the Special Charm: 23%").And.Contain(p => p.StartsWith("with Example Fish Bait: "));
        TipsTests.GetTips(lines, lines.Single(p => p.StartsWith("Fishing, mine floors 20 and 60: "))).Should().Contain(p => p.StartsWith("on a day with the best luck: ")).And.Contain(p => p.StartsWith("with the Special Charm: "));
    }

    /// <summary>Test that a line without a number only gets the change which can't lower its odds.</summary>
    [Test]
    public void OtherMods_UnknownOdds()
    {
        Game1.locationData["UndergroundMine"].Fish.Add(new SpawnFishData { Id = "book", ItemId = "(O)143", Chance = 0.2f, IgnoreFishDataRequirements = true, ChanceModifiers = [new() { Id = "a", Condition = "RANDOM 0.5", Amount = 2, Modification = StardewValley.GameData.QuantityModifier.ModificationType.Multiply }] });

        string[] lines = TipsTests.Show("(O)143");
        TipsTests.GetTips(lines, "Fishing, mine floors 20 and 60: unknown odds per cast").Should().Equal("with Catfish Bait: better odds");
    }

    /// <summary>Test that targeted bait is only listed for items from which the Bait Maker can make it.</summary>
    [Test]
    public void OtherMods_BaitMaker()
    {
        // trash isn't accepted
        TipsTests.Show("(O)168").Should().NotContain(line => line.Contains("Trash Bait"));
        TipsTests.Show("(O)152").Should().NotContain(line => line.Contains("Seaweed Bait"));

        // refused
        MachineData machine = DataLoader.Machines(Game1.content)["(BC)BaitMaker"];
        MachineOutputTriggerRule trigger = machine.OutputRules.Single().Triggers.Single();
        trigger.Condition = "!ITEM_ID Input (O)143";
        TipsTests.Show("(O)143").Should().NotContain(line => line.Contains("Catfish Bait"));
        TipsTests.Show("(O)142").Should().Contain(line => line.Contains("Carp Bait"));

        // accepted, but only if the player has several
        trigger.Condition = null;
        trigger.RequiredCount = 5;
        TipsTests.Show("(O)143").Should().Contain(line => line.Contains("Catfish Bait"));

        // gives something else
        machine.OutputRules.Single().OutputItem = [new() { Id = "a", ItemId = "(O)DeluxeBait" }];
        TipsTests.Show("(O)143").Should().NotContain(line => line.Contains("Catfish Bait"));

        // invalid data, which only affects the bait
        machine.OutputRules.Insert(0, null);
        List<string> log = [];
        FindRow row = new ItemFinder(new TestMonitor(log)).GetRow(ItemRegistry.Create("(O)143"), showUncaughtFish: true);
        row.Entries.Should().OnlyContain(p => p.Tips.Any(tip => tip.StartsWith("at fishing level 10")) && !p.Tips.Any(tip => tip.Contains("Catfish Bait")));
        log.Should().ContainSingle().Which.Should().Contain("the data for the Bait Maker");

        // no machine
        DataLoader.Machines(Game1.content).Remove("(BC)BaitMaker");
        TipsTests.Show("(O)143").Should().NotBeEmpty().And.NotContain(line => line.Contains("Catfish Bait"));
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the row for an item.</summary>
    private static FindRow GetRow(string itemId, bool showUncaughtFish = true)
    {
        return new ItemFinder(new TestMonitor(null)).GetRow(ItemRegistry.Create(itemId), showUncaughtFish);
    }

    /// <summary>Get the text shown for an item with its tips, which are indented by four spaces.</summary>
    private static string[] Show(string itemId)
    {
        FindRow row = TipsTests.GetRow(itemId);
        row.Lines.Should().Equal(RowData.Show(itemId), because: "the tips don't change the lines");
        return row.Entries
            .SelectMany(entry => entry.Tips.Select(tip => $"    {tip}").Prepend(entry.Text))
            .Concat(row.AmountTips)
            .ToArray();
    }

    /// <summary>Get the tips shown below a line.</summary>
    private static string[] GetTips(string[] lines, string line)
    {
        lines.Should().Contain(line);
        return lines
            .SkipWhile(p => p != line)
            .Skip(1)
            .TakeWhile(p => p.StartsWith("    "))
            .Select(p => p.Trim())
            .ToArray();
    }

    /// <summary>Get the first percentage in a text.</summary>
    private static double GetPercent(string text)
    {
        return double.Parse(text[..text.IndexOf('%')].Split(' ')[^1]);
    }

    /// <summary>Add a fish which ignores its usual requirements.</summary>
    private static void AddFish(string locationId, string itemId, int precedence, float chance, string condition, int minLevel = 0)
    {
        Game1.locationData[locationId].Fish.Add(new SpawnFishData { Id = itemId, ItemId = itemId, Precedence = precedence, Chance = chance, Condition = condition, MinFishingLevel = minLevel, IgnoreFishDataRequirements = true });
    }

    /// <summary>Let the player wear a ring.</summary>
    private static void Wear(Ring ring)
    {
        Game1.player.leftRing.Value = ring;
        Game1.player.buffs.Dirty = true;
    }

    /// <summary>Let the player eat or drink an item.</summary>
    private static void Eat(string itemId)
    {
        foreach (Buff buff in ItemRegistry.Create(itemId).GetFoodOrDrinkBuffs())
            Game1.player.buffs.Apply(buff);
    }
}
