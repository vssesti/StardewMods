using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Microsoft.Xna.Framework;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;
using StardewValley;
using StardewValley.Extensions;
using StardewValley.Locations;
using StardewValley.Monsters;
using StardewValley.Objects;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Tests for <see cref="MonsterSource"/> which compare it with the game's own code.</summary>
[TestFixture]
internal class MonsterSourceTests
{
    /*********
    ** Fields
    *********/
    /// <summary>The lines for every item, by the player state for which they were calculated.</summary>
    private static readonly Dictionary<string, Dictionary<string, FindLine[]>> LineCache = [];


    /*********
    ** Unit tests
    *********/
    [SetUp]
    public void SetUp()
    {
        GameSetup.Reset();
        Game1.player.combatLevel.Value = 10;
    }

    [TearDown]
    public void TearDown()
    {
        GameSetup.LoadData();
    }

    /// <summary>Get a test for every monster in every place where it appears.</summary>
    public static IEnumerable<TestCaseData> GetHabitats()
    {
        const int groups = 10;
        int count = 95;
        for (int i = 0; i < count; i++)
            yield return new TestCaseData(i).SetCategory($"Monsters{i % groups}");
    }

    /// <summary>Test that every habitat in the table is tested.</summary>
    [Test]
    public void AllHabitatsTested()
    {
        MonsterSourceTests.GetHabitats().Count().Should().BeGreaterThanOrEqualTo(MonsterHabitats.GetAll(Game1.player.CombatLevel).Count());
    }

    /// <summary>Test that the odds match the game's code in spring, with a Slime Hutch.</summary>
    [TestCaseSource(nameof(GetHabitats))]
    public void MatchesGame(int index)
    {
        Game1.season = Season.Spring;
        Game1.player.mailReceived.Add("slimeHutchBuilt");

        this.AssertMatchesGame(index);
    }

    /// <summary>Test that the odds match the game's code in winter with the Burglar's Ring, during every special order which affects monster drops.</summary>
    [TestCaseSource(nameof(GetHabitats))]
    public void MatchesGame_BurglarRing(int index)
    {
        Game1.season = Season.Winter;
        Game1.player.mailReceived.Add("slimeHutchBuilt");
        Game1.player.mailReceived.Add("ccVault");
        Game1.player.leftRing.Value = new Ring("526");
        RowData.StartSpecialOrder("Wizard");
        RowData.StartSpecialOrder("Wizard2");
        RowData.StartSpecialOrder(DataLoader.SpecialOrders(Game1.content).First(p => p.Value.SpecialRule?.Contains("SC_NO_FOOD") == true).Key);

        this.AssertMatchesGame(index);
    }

    /// <summary>Test that the odds and amounts match the game's code after reading the Monster Compendium.</summary>
    [TestCaseSource(nameof(GetHabitats))]
    public void MatchesGame_MonsterCompendium(int index)
    {
        Game1.season = Season.Fall;
        Game1.player.stats.Set("Book_Void", 1u);

        this.AssertMatchesGame(index);
    }

    /// <summary>Test that the Monster Compendium copies everything 3% of the time, but only one item from a pile.</summary>
    /// <param name="drop">The drop in the monster data, where a negative number is a pile of one to three items.</param>
    /// <param name="itemId">The item that it gives.</param>
    /// <param name="hasRing">Whether the player wears the Burglar's Ring.</param>
    /// <param name="expected">The expected line.</param>
    [TestCase("-4", "(O)382", false, "Ghost, mine floors 51 to 79: 100% per kill, 1 to 4")]
    [TestCase("-4", "(O)382", true, "Ghost, mine floors 51 to 79: 100% per kill, 2 to 8")]
    [TestCase("766", "(O)766", false, "Ghost, mine floors 51 to 79: 100% per kill, 1 to 2")]
    [TestCase("766", "(O)766", true, "Ghost, mine floors 51 to 79: 100% per kill, 2 to 4")]
    public void MatchesGame_MonsterCompendium_Amount(string drop, string itemId, bool hasRing, string expected)
    {
        DataLoader.Monsters(Game1.content)["Ghost"] = $"24/5/0/0/false/1000/{drop} 1/1/.01/4/2/.00/true/3/Ghost";
        Game1.player.stats.Set("Book_Void", 1u);
        if (hasRing)
            Game1.player.leftRing.Value = new Ring("526");
        RowData.Show(itemId).Should().Contain(expected);

        const int kills = 60_000;
        GameLocation location = new();
        Game1.random = new Random(3);
        List<int> amounts = [];
        for (int i = 0; i < kills; i++)
        {
            if (i % 200 == 0)
                location = new GameLocation();
            Ghost ghost = new(Vector2.Zero);
            amounts.Add(MonsterSourceTests.Kill(ghost, location).Where(p => p.ItemId == itemId).Sum(p => p.Count));
        }

        string[] range = expected.Split(", ")[^1].Split(" to ");
        amounts.Min().Should().Be(int.Parse(range[0]));
        amounts.Max().Should().Be(int.Parse(range[1]));
        if (drop == "766")
        {
            double copied = amounts.Count(p => p > int.Parse(range[0])) / (double)kills;
            TestContext.Out.WriteLine($"GAME Monster Compendium: {copied:P2}");
            copied.Should().BeApproximately(0.03, 0.003);
        }
    }

    /// <summary>Test that the odds for the bonus gems match the game's code.</summary>
    [TestCase(0)]
    [TestCase(1)]
    public void MatchesGame_BonusGems(int difficulty)
    {
        MineShaft mine = MineFloor.Create(12, isDangerous: difficulty > 0);
        Game1.player.timesReachedMineBottom = 1;
        Game1.random = new Random(difficulty);

        // get lines
        Dictionary<string, FindLine> lines = new[] { "(O)72", "(O)74" }.ToDictionary(id => id, id => RowData.Find(id).Single(line => line.Name == "Any mine monster"));

        // compare
        Bug bug = new(Vector2.Zero, 0, mine);
        new GameOdds(5_000_000, _ =>
            {
                if (bug.objectsToDrop.Count > 0)
                    bug.objectsToDrop.Clear();
                GameSetup.Set(typeof(Monster), bug, "initializedForLocation", false);
                bug.InitializeForLocation(mine);
                return bug.objectsToDrop.Count > 0
                    ? bug.objectsToDrop.Select(id => ("(O)" + id, 1))
                    : [];
            })
            .ShouldMatch($"Any mine monster, difficulty {difficulty}", lines);
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Assert that the row matches the game's code for one monster in one place.</summary>
    /// <param name="index">The index in the habitat table.</param>
    private void AssertMatchesGame(int index)
    {
        // get habitat
        MonsterHabitat? habitat = MonsterHabitats.GetAll(Game1.player.CombatLevel).ElementAtOrDefault(index);
        if (habitat is null)
            Assert.Ignore("There are fewer habitats than test cases.");
        Game1.player.combatLevel.Value = Math.Clamp(10, habitat.MinCombatLevel, habitat.MaxCombatLevel);
        habitat = MonsterHabitats.GetAll(Game1.player.CombatLevel).ElementAt(index); // update for the new combat level

        // get lines
        string name = habitat.DisplayName ?? DataLoader.Monsters(Game1.content)[habitat.Monster].Split('/')[Monster.index_displayName];
        string season = $"in {Utility.getSeasonNameFromNumber((int)Game1.season)}";
        string cacheKey = $"{Game1.season} {Game1.player.CombatLevel}";
        if (!MonsterSourceTests.LineCache.TryGetValue(cacheKey, out Dictionary<string, FindLine[]>? allLines))
            MonsterSourceTests.LineCache[cacheKey] = allLines = RowData.FindAll(reader => new MonsterSource(reader));
        Dictionary<string, FindLine> lines = allLines
            .Select(p => (Id: p.Key, Line: p.Value.SingleOrDefault(line =>
                line.Name == name
                && line.Places.Contains(habitat.Place)
                && (line.Conditions.All(text => text.StartsWith(season)) || habitat.Monster == "Prismatic Slime" || (habitat.Monster.Contains("Ghost") && p.Key == "(O)875" && Game1.season == Season.Winter) || (p.Key == "(O)930" && Game1.season == Season.Winter))
            )))
            .Where(p => p.Line != null)
            .ToDictionary(p => p.Id, p => p.Line!);

        // compare
        Func<Monster> create = this.GetFactory(habitat);
        GameLocation location = new();
        Game1.random = new Random(1000 + index * 2 + (Game1.player.isWearingRing("526") ? 1 : 0)); // use independent samples
        new GameOdds(30_000, i =>
            {
                if (i % 200 == 0)
                    location = new GameLocation(); // the game tracks every change to a location's debris, so reusing it gets slower
                Monster monster = create();
                if (monster.hasSpecialItem.Value)
                    return [];
                Game1.stats.specificMonstersKilled[monster.Name] = i;
                return MonsterSourceTests.Kill(monster, location);
            })
            .ShouldMatch($"{name}, {FindPlace.Format([habitat.Place])}{(Game1.player.isWearingRing("526") ? " (Burglar's Ring)" : "")}", lines);
    }

    /// <summary>Kill a monster, and get the items it drops.</summary>
    /// <param name="monster">The monster to kill.</param>
    /// <param name="location">The location in which to drop the items.</param>
    private static IEnumerable<(string ItemId, int Count)> Kill(Monster monster, GameLocation location)
    {
        location.debris.Clear();
        location.monsterDrop(monster, 0, 0, Game1.player);
        return location.debris
            .Select(debris => debris.item != null
                ? (debris.item.QualifiedItemId, debris.item.Stack)
                : (ItemRegistry.QualifyItemId(debris.itemId.Value) ?? debris.itemId.Value, debris.Chunks.Count)
            )
            .ToArray();
    }

    /// <summary>Get a method which creates monsters like the game does in a place.</summary>
    /// <param name="habitat">The monster and place.</param>
    private Func<Monster> GetFactory(MonsterHabitat habitat)
    {
        Vector2 pos = new(64, 64);
        int combatLevel = Game1.player.CombatLevel;

        // on mine floors
        if (habitat.Place is MineFloors { Area: not MineArea.QuarryFloors } floors)
        {
            int offset = floors.Area == MineArea.SkullCavern ? MineFloor.SkullCavernOffset : 0;
            MineShaft[] mines = Enumerable.Range(floors.From, (floors.To ?? floors.From + 60) - floors.From + 1)
                .Where(floor => offset > 0 || floor % 10 != 0)
                .Select(floor => MineFloor.Create(floor + offset, floors.Version == MineVersion.Dangerous))
                .ToArray();
            return () =>
            {
                MineShaft mine = Game1.random.ChooseFrom(mines);
                Game1.currentLocation = mine;
                return mine.BuffMonsterIfNecessary(this.CreateOnMineFloor(habitat.Monster, pos, mine));
            };
        }

        // on quarry floors
        bool isQuarryFloor = habitat.Place is MineFloors;
        if ((isQuarryFloor || ((NamedPlace)habitat.Place).Name == "Quarry Mine") && habitat.Monster == "Sludge")
        {
            MineShaft[] mines = MonsterSourceTests.GetQuarryFloors(isQuarryFloor, (habitat.Place as MineFloors)?.Version == MineVersion.Dangerous, 200).ToArray();
            Point[][] tiles = mines.Select(MineFloor.GetOpenTiles).ToArray();
            return () =>
            {
                while (true)
                {
                    int index = Game1.random.Next(mines.Length);
                    Point tile = Game1.random.ChooseFrom(tiles[index]);
                    Monster monster = mines[index].BuffMonsterIfNecessary(mines[index].getMonsterForThisLevel(mines[index].mineLevel, tile.X, tile.Y));
                    if (monster is GreenSlime)
                        return monster;
                }
            };
        }

        // elsewhere
        return (habitat.Monster, (habitat.Place as NamedPlace)?.Name, habitat.MinCombatLevel) switch
        {
            ("Green Slime", "farm at night", _) => () => new GreenSlime(pos, 1),
            ("Green Slime", _, _) => () => new GreenSlime(pos, 0),
            ("Frost Jelly", "farm at night", _) => () => new GreenSlime(pos, 41),
            ("Frost Jelly", _, _) => () => new GreenSlime(pos, 40),
            ("Sludge", "farm at night", 8) => () => new GreenSlime(pos, 100),
            ("Sludge", "farm at night", 10) => () => new GreenSlime(pos, 140),
            ("Sludge", "hidden slime area on Ginger Island", _) => () => new GreenSlime(pos, 9999899),
            ("Tiger Slime", "hidden slime area on Ginger Island", _) => () => MonsterSourceTests.With(new GreenSlime(pos), slime => slime.makeTigerSlime()),
            ("Tiger Slime", _, _) => () => MonsterSourceTests.With(new GreenSlime(pos, 0), slime => slime.makeTigerSlime()),
            ("Prismatic Slime", _, _) => () => MonsterSourceTests.With(new GreenSlime(pos, 12), slime =>
            {
                slime.makePrismatic();
                slime.objectsToDrop.Clear(); // it also drops the usual items for the slime it replaces, which aren't listed separately
            }),
            ("Bat", _, _) => () => new Bat(pos, 1),
            ("Frost Bat", _, _) => () => new Bat(pos, 41),
            ("Lava Bat", _, _) => () => new Bat(pos, 81),
            ("Iridium Bat", _, _) => () => new Bat(pos, 172),
            ("Haunted Skull", _, _) => () => new Bat(pos, MineFloor.QuarryMineLevel),
            ("Magma Sprite", _, _) => () => new Bat(pos, -555),
            ("Magma Sparker", _, _) => () => new Bat(pos, -556),
            ("Skeleton", _, _) => () => new Skeleton(pos, Game1.random.NextBool()),
            ("Grub", _, _) => () => new Grub(pos, hard: true),
            ("Fly", _, _) => () => new Fly(pos, hard: true),
            ("Truffle Crab", _, _) => () => new RockCrab(pos, "Truffle Crab"),
            ("False Magma Cap", _, _) => () => new RockCrab(pos, "False Magma Cap"),
            ("Magma Duggy", _, _) => () => new Duggy(pos, magmaDuggy: true),
            ("Wilderness Golem", _, _) => () => new RockGolem(pos, combatLevel),
            ("Iridium Golem", _, _) => () =>
            {
                Game1.whichFarm = Farm.combat_layout;
                RockGolem golem;
                do
                    golem = new RockGolem(pos, combatLevel);
                while (golem.Name != "Iridium Golem");
                return golem;
            },
            ("Shadow Brute", _, _) => () => new ShadowBrute(pos),
            ("Shadow Guy", _, _) => () => new ShadowGuy(pos),
            ("Hot Head", _, _) => () => new HotHead(pos),
            ("Lava Lurk", _, _) => () => new LavaLurk(pos),
            ("Dwarvish Sentry", _, _) => () => new DwarvishSentry(pos),
            ("Serpent", _, _) => () => new Serpent(pos),
            _ => throw new NotSupportedException($"No test creates {habitat.Monster} in {FindPlace.Format([habitat.Place])}.")
        };
    }

    /// <summary>Create a monster like the game does on a mine floor.</summary>
    /// <param name="name">The monster name.</param>
    /// <param name="pos">The pixel position.</param>
    /// <param name="mine">The mine floor.</param>
    private Monster CreateOnMineFloor(string name, Vector2 pos, MineShaft mine)
    {
        int level = mine.mineLevel;
        return name switch
        {
            "Green Slime" or "Frost Jelly" => new GreenSlime(pos, level),
            "Sludge" => new GreenSlime(pos, level < MineFloor.SkullCavernOffset ? mine.getMineArea() : level),
            "Big Slime" => new BigSlime(pos, mine),
            "Bug" => new Bug(pos, 0, mine),
            "Rock Crab" => new RockCrab(pos),
            "Lava Crab" or "Iridium Crab" => new RockCrab(pos, name),
            "Stick Bug" => MonsterSourceTests.With(new RockCrab(pos), crab => crab.makeStickBug()),
            "Duggy" => new Duggy(pos),
            "Grub" => new Grub(pos),
            "Fly" => new Fly(pos),
            "Spider" => new Leaper(pos),
            "Bat" or "Frost Bat" or "Lava Bat" or "Iridium Bat" => new Bat(pos, level),
            "Haunted Skull" => new Bat(pos, MineFloor.QuarryMineLevel),
            "Stone Golem" => new RockGolem(pos, mine),
            "Ghost" => new Ghost(pos),
            "Putrid Ghost" or "Carbon Ghost" => new Ghost(pos, name),
            "Skeleton" => new Skeleton(pos, Game1.random.NextBool()),
            "Mummy" => new Mummy(pos),
            "Shadow Brute" => new ShadowBrute(pos),
            "Shadow Shaman" => new ShadowShaman(pos),
            "Shadow Sniper" => new Shooter(pos, name),
            "Dust Spirit" => new DustSpirit(pos),
            "Blue Squid" => new BlueSquid(pos),
            "Squid Kid" => new SquidKid(pos),
            "Metal Head" => new MetalHead(pos, mine.getMineArea()),
            "Serpent" => new Serpent(pos),
            "Royal Serpent" => new Serpent(pos, name),
            "Pepper Rex" => new DinoMonster(pos),
            _ => throw new NotSupportedException($"No test creates {name} on a mine floor.")
        };
    }

    /// <summary>Change a monster and return it.</summary>
    private static T With<T>(T monster, Action<T> change)
    {
        change(monster);
        return monster;
    }

    /// <summary>Generate quarry floors.</summary>
    /// <param name="inMines">Whether to get quarry floors in the mines, instead of the Quarry Mine.</param>
    /// <param name="isDangerous">Whether to get dangerous floors.</param>
    /// <param name="count">The number of floors to get.</param>
    private static IEnumerable<MineShaft> GetQuarryFloors(bool inMines, bool isDangerous, int count)
    {
        if (!inMines)
        {
            for (int i = 0; i < count; i++)
                yield return MineFloor.Generate(MineFloor.QuarryMineLevel, false, i);
            yield break;
        }

        // quarry floors appear on random days
        Game1.player.mailReceived.Add("ccCraftsRoom");
        Game1.player.mailReceived.Add("VisitedQuarryMine");
        int found = 0;
        for (uint day = 1; ; day++)
        {
            Game1.stats.DaysPlayed = day;
            foreach (int level in new[] { 14, 28, 46, 64, 68, 86, 96, 108 })
            {
                Random random = Utility.CreateDaySaveRandom(level * 100);
                if (random.NextDouble() < 0.044 || random.NextDouble() >= 0.044)
                    continue; // this floor will have a different layout

                MineShaft mine = MineFloor.Generate(level, isDangerous, (int)day);
                if (mine.isQuarryArea)
                {
                    yield return mine;
                    if (++found >= count)
                    {
                        Game1.stats.DaysPlayed = 1; // avoid drops which any monster can give
                        yield break;
                    }
                }
            }
        }
    }
}
