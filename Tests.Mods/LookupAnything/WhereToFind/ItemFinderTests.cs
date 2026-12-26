using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using FluentAssertions;
using Newtonsoft.Json;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.Fields;
using Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;
using StardewValley;
using StardewValley.GameData.Locations;
using StardewValley.GameData.Objects;
using StardewValley.Locations;
using StardewValley.Monsters;
using StardewValley.Objects;
using StardewValley.Tools;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Tests for the whole 'where to find' row.</summary>
[TestFixture]
internal class ItemFinderTests
{
    /*********
    ** Unit tests
    *********/
    [SetUp]
    public void SetUp()
    {
        GameSetup.Reset();

        Game1.player.fishingLevel.Value = 5;
        Game1.player.combatLevel.Value = 10;
        Game1.player.deepestMineLevel = 120;
        Game1.player.timesReachedMineBottom = 1;
        Game1.player.stats.Set("GeodesCracked", 100u);
        Game1.player.Items.Add(ItemRegistry.Create("(T)IridiumRod"));
    }

    [TearDown]
    public void TearDown()
    {
        GameSetup.LoadData();
    }

    /****
    ** Rows
    ****/
    /// <summary>Test the example rows in the approved spec.</summary>
    [Test]
    public void Show_SpecExamples()
    {
        // Dwarf Gadget
        RowData.Show("(O)122").Should().Equal(
            "Magma Geode: 3.8% (1 in 26) per geode",
            "Artifact Trove: 3.6% (1 in 28) per trove",
            "Omni Geode: 1.1% (1 in 89) per geode",
            "Digging, mine floors 41 to 79: 0.1% (1 in 1,016) per dig"
        );

        // Ghostfish
        RowData.Show("(O)156").Should().Equal(
            "Fishing, mine floors 20 and 60: 24% per cast",
            "Ghost, mine floors 51 to 79: 8.0% (1 in 13) per kill"
        );

        // Bone Sword
        RowData.Show("(W)5").Should().Equal("Skeleton, mine floors 71 to 79 or Quarry Mine: 4.0% (1 in 25) per kill");

        // Iridium Ore
        RowData.Show("(O)386").Should().Equal(
            "Iridium Bat, Skull Cavern from floor 51 or farm at night: 97% per kill, 1 to 4",
            "Iridium Crab, Skull Cavern from floor 26: 88% per kill, 1 to 3",
            "Iridium Golem, wilderness farm at night: 22% per kill, 1 or more",
            "Sludge, dangerous Skull Cavern: 19% per kill, 1 or more",
            "Golden Coconut: 14% per coconut, 5",
            "Sludge, Skull Cavern or farm at night: 11% per kill, 1 or more",
            "Magma Geode: 5.0% (1 in 20) per geode, 1 to 11",
            "Omni Geode: 5.0% (1 in 20) per geode, 1 to 11",
            "Wilderness Golem, farm at night: 2.0% (1 in 50) per kill, 1 to 2",
            "Digging, Skull Cavern floor 100: 0.1% (1 in 1,258) per dig"
        );
    }

    /// <summary>Test that the bonus gems have one line, with the odds from the game's code.</summary>
    [Test]
    public void Show_BonusGems()
    {
        RowData.Show("(O)72").Should().Contain("Any mine monster, after mine floor 120 is reached: 0.1% (1 in 2,000) per kill");
        RowData.Show("(O)74").Should().Contain("Any mine monster, after mine floor 120 is reached: 0.1% (1 in 2,000) per kill");
    }

    /// <summary>Test that sources which only exist in the normal mines say so while the mines are dangerous.</summary>
    [Test]
    public void Show_DangerousMines()
    {
        Game1.netWorldState.Value.MinesDifficulty = 1;
        RowData.Show("(O)156").Should().Contain("Ghost, normal mine floors 51 to 79: 8.0% (1 in 13) per kill");
        RowData.Show("(O)72").Should().Contain("Any mine monster, after mine floor 120 is reached: up to 0.1% (1 in 1,000) per kill");
        RowData.Show("(O)386").Should().Contain("Sludge, Skull Cavern or farm at night: 11% per kill, 1 or more", because: "Skull Cavern isn't dangerous");

        Game1.netWorldState.Value.SkullCavesDifficulty = 1;
        RowData.Show("(O)72").Should().Contain("Any mine monster, after mine floor 120 is reached: 0.1% (1 in 1,000) per kill");
        RowData.Show("(O)386").Should().Contain("Sludge, normal Skull Cavern or farm at night: 11% per kill, 1 or more");
    }

    /// <summary>Test that a line names what the player still needs, and shows the odds for when they have it.</summary>
    [Test]
    public void Show_Needs()
    {
        // now available
        Game1.season = Season.Winter;
        RowData.Show("(O)749").Should().Contain(line => line.StartsWith("Wilderness Golem, farm at night: 5.0%") && !line.Contains("level"));

        // not yet available
        Game1.player.combatLevel.Value = 3;
        RowData.Show("(O)749").Should().Contain("Wilderness Golem, farm at night: 5.0% (1 in 20) per kill, combat level 5");
        RowData.Show("(O)386").Should().Contain("Iridium Bat, Skull Cavern from floor 51 or farm at night (combat level 10): 97% per kill, 1 to 4");
        RowData.Show("(O)337").Should().Contain(line => line.StartsWith("Iridium Golem, wilderness farm at night (combat level 9): "));
        RowData.Show("(O)680").Should().Contain(line => line.StartsWith("Green Slime, ") && line.Contains("farm at night") && line.EndsWith(", after a Slime Hutch is built"));
        RowData.Show("(O)875").Should().OnlyContain(line => line.Contains("during the special order \""));
        RowData.Show("(O)876").Should().OnlyContain(line => line.Contains("during the special order \""));
        RowData.Show("(O)273").Should().Contain(line => line.StartsWith("Wilderness Golem, ") && line.EndsWith(", in Spring"));

        // no longer available
        Game1.player.combatLevel.Value = 10;
        RowData.Show("(O)680").Should().NotContain(line => line.Contains("farm at night"));
        RowData.StartSpecialOrder("Wizard");
        RowData.Show("(O)875").Should().NotBeEmpty().And.NotContain(line => line.Contains("special order"));
        Game1.MasterPlayer.mailReceived.Add("ectoplasmDrop");
        RowData.Show("(O)875").Should().BeEmpty(because: "ghosts only drop it once");
    }

    /// <summary>Test that the player's worn ring is used.</summary>
    [Test]
    public void Show_BurglarRing()
    {
        Game1.player.leftRing.Value = new Ring("526");
        RowData.Show("(W)5").Should().Equal("Skeleton, mine floors 71 to 79 or Quarry Mine: 7.8% (1 in 13) per kill, 1 to 2");
    }

    /// <summary>Test that an item without a source has no row.</summary>
    [Test]
    public void Show_NoSource()
    {
        WhereToFindField field = new("Where to find", FindRow.Create(RowData.Find("(O)24")), new ModCollapseLargeFieldsConfig());
        field.HasValue.Should().BeFalse();
    }

    /// <summary>Test that a long list is replaced with a link, which shows the list when it's clicked.</summary>
    [Test]
    public void Field_Collapse()
    {
        FindRow row = FindRow.Create(RowData.Find("(O)99"));
        row.Lines.Length.Should().BeGreaterThan(10);

        WhereToFindField field = new("Where to find", row, new ModCollapseLargeFieldsConfig());
        field.HasValue.Should().BeTrue();
        field.ExpandLink.Should().NotBeNull();
        field.ExpandLink!.Value!.Single().Text.Should().Be($"show {row.Lines.Length} sources");

        field.TryGetLinkAt(0, 0, out _);
        field.ExpandLink.Should().BeNull();

        new WhereToFindField("Where to find", row, new ModCollapseLargeFieldsConfig { Enabled = false }).ExpandLink.Should().BeNull();
    }

    /****
    ** Other mods
    ****/
    /// <summary>Test that each kind of source added by another mod is listed.</summary>
    [Test]
    public void OtherMods()
    {
        Game1.objectData["Example.Mod_Gem"] = new ObjectData { Name = "Example.Mod_Gem", DisplayName = "Example Gem", Type = "Minerals" };
        Game1.objectData["Example.Mod_Geode"] = new ObjectData { Name = "Example.Mod_Geode", DisplayName = "Example Geode", Type = "Basic", GeodeDrops = [new() { Id = "a", ItemId = "(O)Example.Mod_Gem", Chance = 0.5 }, new() { Id = "b", ItemId = "(O)390" }] };
        Game1.objectData["Example.Mod_QueryGeode"] = new ObjectData { Name = "Example.Mod_QueryGeode", DisplayName = "Query Geode", Type = "Basic", GeodeDrops = [new() { Id = "a", ItemId = "ALL_ITEMS (O)", PerItemCondition = "ITEM_ID Target (O)Example.Mod_Gem (O)390" }] };
        Game1.locationData["UndergroundMine"].Fish.Add(new SpawnFishData { Id = "Example", ItemId = "(O)Example.Mod_Gem", Precedence = -100, Chance = 0.5f });
        DataLoader.Monsters(Game1.content)["Example.Mod_Monster"] = ItemFinderTests.GetMonsterData("Example Monster", "Example.Mod_Gem .3 390 .5");
        ItemRegistry.ResetCache(); // the game does this when a mod changes the object data

        RowData.Show("(O)Example.Mod_Gem").Should().BeEquivalentTo(
            "Example Geode: 50% per geode",
            "Query Geode: 50% per geode",
            "Example Monster: 30% per kill",
            "Fishing, mine floor 20: 47% per cast",
            "Fishing, mine floor 60: 48% per cast"
        );
    }

    /// <summary>Test that changes to the game's own sources are used.</summary>
    [Test]
    public void OtherMods_ChangedData()
    {
        DataLoader.Monsters(Game1.content)["Ghost"] = ItemFinderTests.GetMonsterData("Spooky Ghost", "156 .25");

        RowData.Show("(O)156").Should().Contain("Spooky Ghost, mine floors 51 to 79: 25% per kill");
    }

    /// <summary>Test that a source which can't be read is skipped with one message, and the other sources are still listed.</summary>
    [Test]
    public void UnreadableSources()
    {
        DataLoader.Monsters(Game1.content)["Skeleton"] = ItemFinderTests.GetMonsterData("Skeleton", "122 lots");
        Game1.objectData["275"].GeodeDrops.First().Condition = "NOT_A_QUERY";
        Game1.locationData["UndergroundMine"].Fish.First().Condition = "NOT_A_QUERY";

        List<string> log = [];
        ItemFinder finder = new(new TestMonitor(log));
        for (int i = 0; i < 3; i++)
        {
            FindRow.Create(finder.Find(ItemRegistry.Create("(O)122"), true)).Lines.Should().Equal(
                "Magma Geode: 3.8% (1 in 26) per geode",
                "Omni Geode: 1.1% (1 in 89) per geode",
                "Digging, mine floors 41 to 79: 0.1% (1 in 1,016) per dig"
            );
        }

        log.Should().HaveCount(3);
        log.Should().ContainSingle(p => p.Contains("monster 'Skeleton'"));
        log.Should().ContainSingle(p => p.Contains("geode '275'"));
        log.Should().ContainSingle(p => p.Contains("fish '(O)153'"));
    }

    /****
    ** Quality
    ****/
    /// <summary>Test how many of the game's items have an answer, and that no item is missing.</summary>
    [Test]
    public void Coverage([Values("Standard", "Riverland", "Forest", "Hilltop", "Wilderness", "FourCorners", "Beach", "MeadowlandsFarm")] string farmType)
    {
        GameWorld.Load(farmType);
        string[] all = RowData.GetAllItemIds();
        Dictionary<string, FindLine[]> found = RowData.FindAll();

        // report
        string path = Path.Combine(Environment.GetEnvironmentVariable("WHERE_TO_FIND_OUTPUT") ?? TestContext.CurrentContext.WorkDirectory, $"where-to-find-{farmType}");
        File.WriteAllLines($"{path}-items-found.txt", all.Where(found.ContainsKey).Select(id => $"{id}\t{ItemRegistry.GetData(id).DisplayName}\t{string.Join(" | ", FindRow.Create(found[id]).Lines)}"));
        File.WriteAllLines($"{path}-items-missing.txt", all.Except(found.Keys).Select(id => $"{id}\t{ItemRegistry.GetData(id).DisplayName}"));
        TestContext.Out.WriteLine($"COVERAGE {found.Count} of {all.Length} items have an answer. See {path}-items-missing.txt for the others.");
        foreach (var group in found.SelectMany(p => p.Value.Select(line => (Kind: ItemFinderTests.GetKind(line), Id: p.Key))).Distinct().GroupBy(p => p.Kind))
            TestContext.Out.WriteLine($"COVERAGE {group.Key}: {group.Count()} items");

        // every item in the data for these sources
        all.Should().HaveCount(2211);
        HashSet<string> expected = [];
        foreach ((string name, string data) in DataLoader.Monsters(Game1.content).Where(p => p.Key is not ("Cat" or "Crow" or "Fireball" or "Frog" or "Skeleton Mage" or "Skeleton Warrior" or "Spiker")))
        {
            string[] drops = data.Split('/')[Monster.index_drops].Split(' ');
            for (int i = 0; i < drops.Length; i += 2)
            {
                if (double.Parse(drops[i + 1]) > 0)
                    expected.Add(drops[i] switch { "-4" => "(O)382", "-6" => "(O)384", _ => "(O)" + drops[i] });
            }
        }
        foreach (ObjectGeodeDropData drop in Game1.objectData.Where(p => !p.Key.Contains("MysteryBox")).SelectMany(p => p.Value.GeodeDrops ?? []))
            expected.UnionWith(drop.RandomItemId ?? [drop.ItemId]);
        foreach ((string locationId, LocationData data) in Game1.locationData)
        {
            if (locationId is "Temp" or "fishingGame" or "Backwoods" || (locationId.StartsWith("Farm_") && locationId != $"Farm_{farmType}"))
                continue; // festivals where the player can't keep the fish, a location without water, and other farm types
            foreach (SpawnFishData fish in data.Fish ?? [])
                expected.UnionWith((fish.RandomItemId ?? [fish.ItemId]).Where(id => !id.Contains(' ') && id != "SECRET_NOTE_OR_ITEM").Select(id => ItemRegistry.QualifyItemId(id)));
        }

        // items which are only in the game's code
        expected.UnionWith([
            "(O)82", "(O)84", "(O)86", "(O)330", "(O)378", "(O)380", "(O)382", "(O)384", "(O)386", "(O)390", // geodes
            "(H)40", "(H)51", "(H)91", "(M)CursedMannequinFemale", "(M)CursedMannequinMale", "(P)10", "(P)12", "(S)1004", "(S)1014", "(S)1262", "(S)1263", "(W)2", "(W)5", // equipment from monsters
            "(O)107", "(O)221", "(O)273", "(O)275", "(O)279", "(O)288", "(O)394", "(O)413", "(O)437", "(O)439", "(O)456", "(O)485", "(O)527", "(O)531", "(O)534", "(O)580", "(O)581", "(O)582", "(O)583", "(O)584", "(O)680", "(O)725", "(O)797", "(O)829", "(O)831", "(O)833", "(O)835", "(O)857", "(O)858", "(O)874", "(O)875", "(O)876", "(O)896", "(O)930", "(O)GoldCoin", // other monster drops
            "(O)CarrotSeeds", "(O)SummerSquashSeeds", "(O)BroccoliSeeds", "(O)PowdermelonSeeds", "(O)SkillBook_0", "(O)SkillBook_1", "(O)SkillBook_2", "(O)SkillBook_3", "(O)SkillBook_4", // Iridium Golem
            "(O)78", "(O)96", "(O)97", "(O)99", "(O)102", "(O)110", "(O)112", "(O)121", "(O)122", "(O)126", "(O)127", "(O)336", "(O)535", "(O)536", "(O)537", "(O)585", "(O)749", "(O)770", // digging
            "(O)158", "(O)161", "(O)162", "(O)CaveJelly", "(O)73", "(O)79", "(O)191", "(O)842", "(O)TroutDerbyTag" // fishing
        ]);
        found.Keys.Should().Contain(expected);
        found.Should().HaveCount(farmType == "Beach" ? 300 : 295); // only the beach farm gives a Cockle, Coral, Mussel, Oyster, and 'Boat'
    }

    /// <summary>Test that lookups don't change the game state, its random numbers, or the loaded data.</summary>
    [Test]
    public void ReadOnly()
    {
        GameWorld.Load("Beach");
        GameWorld.FindIslandWalnuts(2);
        Game1.player.fishingLevel.Value = 5;
        _ = GameWorld.HoldRod("bait 774").ItemId; // the game sets the ID when it's first read
        Game1.player.leftRing.Value = new Ring("527");
        foreach (Buff buff in ItemRegistry.Create("(O)204").GetFoodOrDrinkBuffs())
            Game1.player.buffs.Apply(buff);
        Game1.player.buffs.GetValues(); // the game updates the total before the player can open the lookup menu
        Game1.player.secretNotesSeen.Add(25);
        RowData.StartSpecialOrder("QiChallenge2");
        Item[] items = RowData.GetAllItemIds().Select(id => ItemRegistry.Create(id)).ToArray(); // creating an item can use random numbers, but a lookup is for an existing item
        Random random = new(5);
        Game1.random = random;
        string before = ItemFinderTests.GetState();

        ItemFinder finder = new(new TestMonitor(null));
        int tips = 0;
        foreach (Item item in items)
            tips += finder.GetRow(item, showUncaughtFish: true).Entries.Sum(p => p.Tips.Length);
        tips.Should().BeGreaterThan(100);

        string after = ItemFinderTests.GetState();
        int changed = Enumerable.Range(0, Math.Min(before.Length, after.Length)).FirstOrDefault(i => before[i] != after[i], -1);
        if (before != after)
            Assert.Fail($"The game state changed from:\n{before.Substring(Math.Max(0, changed - 100), 200)}\nto:\n{after.Substring(Math.Max(0, changed - 100), 200)}");
        Game1.random.Should().BeSameAs(random);
        Random expected = new(5);
        Enumerable.Range(0, 10).Select(_ => random.Next()).Should().Equal(Enumerable.Range(0, 10).Select(_ => expected.Next()));
    }

    /// <summary>Test that the row is fast enough for every item.</summary>
    /// <param name="farmType">The player's farm type.</param>
    /// <param name="bait">The bait in the player's rod.</param>
    [Test, Pairwise]
    public void Speed([Values("Standard", "Riverland", "Forest", "Hilltop", "Wilderness", "FourCorners", "Beach", "MeadowlandsFarm")] string farmType, [Values("bait 685", "target 143", "curiosity lure")] string bait)
    {
        GameWorld.Load(farmType);
        GameWorld.HoldRod(bait);
        GameWorld.FindIslandWalnuts(0);

        // the mod prepares when a day starts
        ItemFinder finder = new(new TestMonitor(null));
        Stopwatch timer = Stopwatch.StartNew();
        finder.Prepare();
        TestContext.Out.WriteLine($"SPEED at day start: {timer.Elapsed.TotalMilliseconds:N1} ms");

        // then the player's first lookup should be fast
        Item firstItem = ItemRegistry.Create("(O)168");
        timer.Restart();
        finder.GetRow(firstItem, true);
        TestContext.Out.WriteLine($"SPEED first lookup: {timer.Elapsed.TotalMilliseconds:N1} ms");
        timer.Elapsed.TotalMilliseconds.Should().BeLessThan(100);

        // time each item, using the best of three for slow ones to ignore other programs
        (string Id, double Time)[] times = RowData.GetAllItemIds()
            .Select(id =>
            {
                Item item = ItemRegistry.Create(id);
                double best = double.MaxValue;
                for (int i = 0; i < 3 && best > 10; i++)
                {
                    Stopwatch itemTimer = Stopwatch.StartNew();
                    finder.GetRow(item, true);
                    best = Math.Min(best, itemTimer.Elapsed.TotalMilliseconds);
                }
                return (id, best);
            })
            .OrderByDescending(p => p.best)
            .ToArray();
        TestContext.Out.WriteLine($"SPEED slowest: {string.Join(", ", times.Take(3).Select(p => $"{p.Id} {p.Time:N1} ms"))}; average {times.Average(p => p.Time):N2} ms");

        times.First().Time.Should().BeLessThan(100);
    }

    /// <summary>Test that the row is fast enough for a fish which another mod adds to every place, and which has the same odds at many times.</summary>
    /// <param name="bait">The bait in the player's rod.</param>
    [Test]
    public void Speed_OtherMods([Values("bait 685", "bait 774", "target 143", "training rod")] string bait)
    {
        GameWorld.Load("Riverland");
        GameWorld.HoldRod(bait);
        GameWorld.FindIslandWalnuts(0);
        Game1.locationData["Default"].Fish.Add(new SpawnFishData { Id = "Example", ItemId = "(O)128", IgnoreFishDataRequirements = true, Precedence = -1000, Chance = 0.3f, Condition = "SEASON Spring Fall" });

        ItemFinder finder = new(new TestMonitor(null));
        finder.Prepare();

        // use the best of three for a slow one to ignore other programs
        Item item = ItemRegistry.Create("(O)128");
        double first = 0;
        double best = double.MaxValue;
        for (int i = 0; i < 3; i++)
        {
            Stopwatch timer = Stopwatch.StartNew();
            finder.GetRow(item, true);
            double time = timer.Elapsed.TotalMilliseconds;
            first = i == 0 ? time : first;
            best = Math.Min(best, time);
        }
        TestContext.Out.WriteLine($"SPEED other mods, {bait}: first {first:N1} ms, best {best:N1} ms");

        // This extreme case is only fast enough in an optimized build, which is the one to install. The game also turns off tiered compilation, so set DOTNET_TieredCompilation=0 to measure it.
        if (typeof(ItemFinder).Assembly.GetCustomAttribute<DebuggableAttribute>()?.IsJITOptimizerDisabled == true)
            Assert.Ignore("This only applies to an optimized build.");
        best.Should().BeLessThan(100);
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the raw data for a monster.</summary>
    private static string GetMonsterData(string displayName, string drops)
    {
        return $"24/5/0/0/false/1000/{drops}/1/.01/4/2/.00/true/3/{displayName}";
    }

    /// <summary>Get the kind of source for a line.</summary>
    private static string GetKind(FindLine line)
    {
        return line.Odds is FindOdds.Chance chance ? chance.Attempt : line.Name;
    }

    /// <summary>Get a text version of the game state which a lookup could change.</summary>
    private static string GetState()
    {
        Farmer player = Game1.player;
        using StringWriter farmer = new();
        SaveGame.farmerSerializer.Serialize(farmer, player);

        return string.Join("\n",
            farmer,
            JsonConvert.SerializeObject(player.stats.Values.OrderBy(p => p.Key)),
            string.Join(",", player.buffs.AppliedBuffs.Select(p => $"{p.Key} {p.Value.effects.FishingLevel.Value} {p.Value.effects.LuckLevel.Value} {p.Value.millisecondsDuration}")),
            $"{player.buffs.Dirty} {player.FishingLevel} {player.LuckLevel} {player.DailyLuck} {player.CurrentToolIndex} {player.leftRing.Value?.ItemId} {player.rightRing.Value?.ItemId}",
            string.Join(",", player.Items.OfType<FishingRod>().SelectMany(p => p.attachments).Select(p => $"{p?.QualifiedItemId} {p?.Stack}")),
            JsonConvert.SerializeObject(player.fishCaught.Pairs.OrderBy(p => p.Key)),
            string.Join(",", player.team.specialOrders.Select(p => $"{p.questKey.Value} {p.questState.Value}")),
            Game1.netWorldState.Value.LostBooksFound,
            JsonConvert.SerializeObject(Game1.objectData),
            JsonConvert.SerializeObject(Game1.locationData),
            JsonConvert.SerializeObject(DataLoader.Monsters(Game1.content)),
            $"{Game1.season} {Game1.dayOfMonth} {Game1.timeOfDay} {Game1.isRaining} {Game1.currentLocation?.Name}",
            string.Join(",", player.team.limitedNutDrops.Pairs.Select(p => $"{p.Key} {p.Value}")),
            string.Join(",", player.team.collectedNutTracker),
            string.Join(",", player.mailForTomorrow),
            string.Join(",", player.questLog.Select(p => p.id.Value)),
            string.Join(",", Game1.locations.Select(p => $"{p.Name} {p.IsRainingHere()} {p.GetSeason()} {p.map?.Properties.Count} {p.debris.Count}")),
            (Game1.getLocationFromName("IslandSouthEast") as IslandSouthEast)?.fishedWalnut.Value
        );
    }
}
