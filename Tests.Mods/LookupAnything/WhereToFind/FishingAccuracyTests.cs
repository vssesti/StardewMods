using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;
using StardewValley;
using StardewValley.Enchantments;
using StardewValley.GameData.Locations;
using StardewValley.Internal;
using StardewValley.Locations;
using StardewValley.Objects;
using StardewValley.Tools;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Tests which compare the odds from <see cref="FishingSource"/> with the game's own code in every place.</summary>
[TestFixture]
internal class FishingAccuracyTests
{
    /*********
    ** Fields
    *********/
    /// <summary>The number of groups which can be tested at the same time.</summary>
    private const int Groups = 12;

    /// <summary>The number of combinations to test for each place.</summary>
    private const int CombinationsPerPlace = 26;

    /// <summary>The dates to test, starting with those where every location has its usual map.</summary>
    private static readonly (Season Season, int Day, int Time, bool IsRaining)[] Dates =
    [
        (Season.Spring, 10, 1300, true),
        (Season.Spring, 10, 700, false),
        (Season.Summer, 10, 1200, false),
        (Season.Summer, 10, 2300, true),
        (Season.Summer, 20, 1000, false), // Trout Derby
        (Season.Summer, 21, 1930, true), // Trout Derby
        (Season.Fall, 10, 1930, true),
        (Season.Fall, 10, 1200, false),
        (Season.Winter, 10, 2000, false),
        (Season.Winter, 10, 900, true),
        (Season.Winter, 12, 1500, false), // SquidFest
        (Season.Winter, 13, 1930, true), // SquidFest
        (Season.Fall, 11, 600, true)
    ];

    /// <summary>The dates to test in locations which only exist during a festival.</summary>
    private static readonly Dictionary<string, (Season Season, int Day, int Time, bool IsRaining)[]> FestivalDates = new()
    {
        ["BeachNightMarket"] = [(Season.Winter, 15, 2300, false), (Season.Winter, 17, 1300, false)],
        ["DesertFestival"] = [(Season.Spring, 15, 1200, false), (Season.Spring, 17, 2000, false)],
        ["Submarine"] = [(Season.Winter, 15, 1700, false), (Season.Winter, 16, 2300, false)]
    };

    /// <summary>The fishing setups and other player states to test.</summary>
    private static readonly string[] Setups =
    [
        "level 5", "level 10", "level 0", "level 14, luck 3",
        "level 5, training rod", "level 10, training rod, walnuts",
        "level 10, curiosity lure", "level 3, curiosity lure, target 160",
        "level 7, target 143", "level 5, target 155, walnuts", "level 10, target 138",
        "level 10, magic bait", "level 0, bait 774", "level 6, bait 685",
        "level 5, notes, walnuts", "level 10, Extended Family", "level 5, Qi beans, everything unlocked", "level 10, everything caught"
    ];

    /// <summary>The fishing setups to test with the other ways to raise the levels and luck.</summary>
    private static readonly string[] BonusSetups = ["level 5, best luck, charm", "level 5, food 265, drink 903", "level 5, food 279, ring 859", "level 5, Master enchantment, charm"];


    /*********
    ** Unit tests
    *********/
    [TearDown]
    public void TearDown()
    {
        GameSetup.LoadData();
    }

    /// <summary>Test that the odds match the game's code in every place, on every farm type.</summary>
    /// <param name="group">The group of combinations to test.</param>
    [TestCaseSource(nameof(GetGroups))]
    public void MatchesGame(int group)
    {
        this.CompareAll(group, FishingAccuracyTests.Setups, FishingAccuracyTests.CombinationsPerPlace, firstIndex: 0);
    }

    /// <summary>Test that the odds match the game's code with daily luck, the Special Charm, a food, a drink, a Lucky Ring, and the Master enchantment.</summary>
    /// <param name="group">The group of combinations to test.</param>
    [TestCaseSource(nameof(GetGroups))]
    public void MatchesGame_Bonuses(int group)
    {
        this.CompareAll(group, FishingAccuracyTests.BonusSetups, FishingAccuracyTests.BonusSetups.Length, firstIndex: 100_000);
    }

    /// <summary>Test that the odds match the game's code for locations and a farm type added by another mod.</summary>
    [Test, Category("PlacesOtherMods")]
    public void MatchesGame_OtherMods([Values("Example.Mod_Lake", "Example.Mod_Island", "Example.Mod_FestivalMountain", "Farm", "Mountain", "Town")] string locationName)
    {
        int seed = 1000 + locationName.Length * 100;
        int compared = 0;
        foreach (string setup in new[] { "level 5", "level 10, target 145", "level 10, magic bait" })
        {
            foreach ((Season season, int day, int time, bool isRaining) in new[] { (Season.Spring, 10, 1300, true), (Season.Summer, 15, 1200, false), (Season.Summer, 10, 700, true), (Season.Winter, 10, 2000, false) })
            {
                FishingPlace[] places = Prepare();
                for (int i = 0; i < places.Length; i++)
                {
                    FishingPlace place = Prepare()[i];
                    if (place.Festival != null && season != Season.Summer || place.Festival != null && day != 15 || place.ReplacedBy!.Length > 0 && day == 15)
                        continue;
                    this.CompareNow("made-up mod", place, (season, day, time, isRaining), setup, hasWalnuts: false, seed++);
                    compared++;
                }

                FishingPlace[] Prepare()
                {
                    GameSetup.LoadData();
                    GameSetup.Reset();
                    GameWorld.Load("Forest");
                    ExampleMod.Add();
                    ExampleMod.BorrowFromOtherRegion();
                    if (locationName == "Farm")
                        ExampleMod.AddFarm();
                    GameWorld.SetDate(season, day, time);
                    GameWorld.SetWeather("Default", isRaining);
                    GameWorld.SetWeather("Island", !isRaining);
                    FishingAccuracyTests.SetUp(setup.Split(", "));
                    return new FishingPlaces(new SourceReader(new TestMonitor(null))).GetAll().Where(p => p.Location.Name == locationName).ToArray();
                }
            }
        }
        Assert.That(compared, Is.GreaterThan(2));
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the groups to test.</summary>
    private static IEnumerable<TestCaseData> GetGroups()
    {
        return Enumerable.Range(0, FishingAccuracyTests.Groups).Select(i => new TestCaseData(i).SetCategory($"Places{i}"));
    }

    /// <summary>Compare the odds in every place, on every farm type.</summary>
    /// <param name="group">The group of combinations to test.</param>
    /// <param name="setups">The setups to test.</param>
    /// <param name="combinationsPerPlace">The number of combinations to test for each place.</param>
    /// <param name="firstIndex">The number of the first combination, which decides its random numbers.</param>
    private void CompareAll(int group, string[] setups, int combinationsPerPlace, int firstIndex)
    {
        int index = firstIndex;
        int compared = 0;
        foreach (string farmType in GameWorld.FarmTypes)
        {
            // get places
            GameSetup.Reset();
            GameWorld.Load(farmType);
            FishingPlace[] places = new FishingPlaces(new SourceReader(new TestMonitor(null))).GetAll();
            if (farmType != GameWorld.FarmTypes[0])
                places = places.Where(p => p.IsFarm).ToArray(); // the other places are the same

            // compare each one
            foreach (FishingPlace place in places)
            {
                (Season Season, int Day, int Time, bool IsRaining)[] dates = FishingAccuracyTests.FestivalDates.TryGetValue(place.Location.Name, out var festivalDates)
                    ? festivalDates
                    : FishingAccuracyTests.Dates.Where(p => place.Location is not Railroad || p.Season != Season.Winter).ToArray();
                for (int i = 0; i < combinationsPerPlace; i++)
                {
                    if (index++ % FishingAccuracyTests.Groups != group)
                        continue;

                    string setup = setups[i % setups.Length];
                    var date = dates[(i + i / setups.Length + index / combinationsPerPlace) % dates.Length];
                    this.Compare(farmType, place, date, setup, index);
                    compared++;
                }
            }
        }

        Assert.That(compared, Is.GreaterThan(combinationsPerPlace * 3));
        TestContext.Out.WriteLine($"COMBINATIONS {compared}");
    }

    /// <summary>Compare the odds for every item in one place.</summary>
    private void Compare(string farmType, FishingPlace place, (Season Season, int Day, int Time, bool IsRaining) date, string setup, int seed)
    {
        // set up
        GameSetup.Reset();
        GameWorld.Load(farmType);
        GameWorld.SetDate(date.Season, date.Day, date.Time);
        GameWorld.SetWeather("Default", date.IsRaining);
        GameWorld.SetWeather("Island", date.IsRaining != (seed % 2 == 0)); // the island has its own weather
        bool hasWalnuts = FishingAccuracyTests.SetUp(setup.Split(", "));
        this.CompareNow(farmType, place, date, setup, hasWalnuts, seed);
    }

    /// <summary>Compare the odds for every item in one place in the current state.</summary>
    private void CompareNow(string worldName, FishingPlace place, (Season Season, int Day, int Time, bool IsRaining) date, string setup, bool hasWalnuts, int seed)
    {
        string[] itemIds = Game1.locationData
            .Where(p => p.Key is not ("Temp" or "fishingGame" or "UndergroundMine"))
            .SelectMany(p => p.Value.Fish ?? [])
            .SelectMany(p => p.RandomItemId ?? [p.ItemId])
            .Where(id => !ItemQueryResolver.ItemResolvers.ContainsKey(id.Split(' ')[0]))
            .Select(id => ItemRegistry.QualifyItemId(id))
            .Concat(["(O)79", "(O)842"])
            .Distinct()
            .ToArray();

        // get lines while the player is elsewhere
        FishingSource source = new(new SourceReader(new TestMonitor(null)));
        Dictionary<string, FindLine> lines = [];
        foreach (string id in itemIds)
        {
            PlaceLine[] now = source.GetLines(id, place, PlayerValues.FromPlayer(Game1.player)).Where(p => p.FishingLine.IsNow).ToArray();
            if (now.Length > 0)
                lines.Add(id, now.Single().Line! with { Amount = FindAmount.One }); // the fishing minigame multiplies the fish later
        }
        bool isIsland = place.Location is IslandLocation;
        if (hasWalnuts && isIsland)
            lines["(O)73"] = source.GetLines(ItemRegistry.Create("(O)73"), true, PlayerValues.FromPlayer(Game1.player)).Single(p => p.Conditions.Any(text => text.StartsWith("until")));

        // let the game's code fish there
        Farmer player = Game1.player;
        GameWorld.SetLocation(place.Location.Name);
        player.Position = (place.Tile.Player?.ToVector2() ?? new Vector2(-50, -50)) * Game1.tileSize;
        Game1.random = new Random(seed);
        string name = $"Fishing, {worldName}, {place.Name.Names[0]} ({place.Location.Name}), {date.Season} {date.Day} {date.Time} {(date.IsRaining ? "rain" : "sun")}, {setup}";
        GameOdds odds = new(10_000, i =>
        {
            uint casts = (uint)(seed * 1_000_000 + i); // the game uses this for its random numbers, so it should be different each time
            Game1.stats.Set("PreciseFishCaught", casts);
            Game1.stats.TimesFished = casts;
            if (hasWalnuts)
                GameWorld.FindIslandWalnuts(0);
            Item item = place.Location.getFish(0, null, place.Depth, player, 0, place.Tile.Bobber!.Value);
            return place.SpotEntries is null || lines.ContainsKey(item.QualifiedItemId) || place.SpotEntries.Any(p => p.ItemId == item.QualifiedItemId) // a special spot is only listed for its own items
                ? [(item.QualifiedItemId, item.Stack)]
                : [];
        });
        if (place.SpotEntries is null || lines.Count > 0)
            odds.ShouldMatch(name, lines);
    }

    /// <summary>Prepare the player.</summary>
    /// <param name="options">The options to apply.</param>
    /// <returns>Returns whether Ginger Island still has Golden Walnuts to catch.</returns>
    private static bool SetUp(string[] options)
    {
        Farmer player = Game1.player;
        bool hasWalnuts = options.Contains("walnuts");
        GameWorld.FindIslandWalnuts(hasWalnuts ? 0 : 5);
        GameWorld.HoldRod(options.Where(p => p is "training rod" or "curiosity lure" or "magic bait" || p.StartsWith("bait ") || p.StartsWith("target ")).ToArray());

        foreach (string option in options)
        {
            switch (option)
            {
                case "notes":
                    player.hasMagnifyingGlass = true;
                    break;

                case "Extended Family":
                    RowData.StartSpecialOrder("QiChallenge8");
                    break;

                case "Qi beans":
                    RowData.StartSpecialOrder("QiChallenge2");
                    break;

                case "everything unlocked":
                    player.mailReceived.Add("cursed_doll");
                    player.mailReceived.Add("islandNorthCaveOpened");
                    ((IslandNorth)Game1.getLocationFromName("IslandNorth")).bridgeFixed.Value = true;
                    break;

                case "everything caught":
                    foreach (SpawnFishData spawn in Game1.locationData.Values.SelectMany(p => p.Fish ?? []))
                    {
                        if (spawn.SetFlagOnCatch != null)
                            player.mailReceived.Add(spawn.SetFlagOnCatch);
                        if (spawn.CatchLimit > -1)
                            player.fishCaught[spawn.ItemId] = [1, 1, 1];
                    }
                    break;

                case "best luck":
                    player.team.sharedDailyLuck.Value = 0.1;
                    break;

                case "charm":
                    player.hasSpecialCharm = true;
                    break;

                case "Master enchantment":
                    ((FishingRod)player.CurrentTool).enchantments.Add(new MasterEnchantment());
                    player.buffs.Dirty = true;
                    break;

                case "ring 859":
                    player.leftRing.Value = new Ring("859");
                    player.buffs.Dirty = true;
                    break;

                case var _ when option.StartsWith("food ") || option.StartsWith("drink "):
                    foreach (Buff buff in ItemRegistry.Create("(O)" + option.Split(' ')[1]).GetFoodOrDrinkBuffs())
                        player.buffs.Apply(buff);
                    break;

                case var _ when option.StartsWith("level "):
                    player.fishingLevel.Value = int.Parse(option[6..]);
                    break;

                case var _ when option.StartsWith("luck "):
                    player.luckLevel.Value = int.Parse(option[5..]);
                    player.team.sharedDailyLuck.Value = 0.07;
                    break;
            }
        }
        return hasWalnuts;
    }
}
