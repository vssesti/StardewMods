using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Microsoft.Xna.Framework;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;
using StardewValley;
using StardewValley.GameData.Locations;
using StardewValley.Locations;
using StardewValley.Tools;
using SObject = StardewValley.Object;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Tests for <see cref="MineFishingSource"/> which compare it with the game's own code.</summary>
[TestFixture]
internal class MineFishingSourceTests
{
    /*********
    ** Unit tests
    *********/
    [SetUp]
    public void SetUp()
    {
        GameSetup.Reset();
    }

    [TearDown]
    public void TearDown()
    {
        GameSetup.LoadData();
    }

    /// <summary>Get the setups to test.</summary>
    public static IEnumerable<TestCaseData> GetSetups()
    {
        string[] setups = [
            "level 0", "level 5", "level 10",
            "level 0, no rod", "level 5, bait 685", "level 5, bait 774", "level 5, magic bait",
            "level 5, training rod", "level 0, curiosity lure", "level 10, curiosity lure",
            "level 5, luck 3", "level 5, magnifying glass, Qi beans",
            "level 5, target 156", "level 0, target 156, curiosity lure", "level 5, target 158", "level 5, target 161", "level 5, target 162", "level 5, target CaveJelly", "level 5, target 136",
            "level 5, mod fish", "level 5, mod fish, rain", "level 10, mod fish, target 145", "level 5, mod fish, target 156, luck 2", "level 5, mod fish, magic bait",
            "level 5, food 265, drink 903", "level 5, food 279", "level 5, mod fish, best luck, charm"
        ];
        return setups.Select((setup, i) => new TestCaseData(setup).SetCategory($"Fishing{i % 8}"));
    }

    /// <summary>Test that the odds match the game's code on each floor with water.</summary>
    [TestCaseSource(nameof(GetSetups))]
    public void MatchesGame(string setup)
    {
        MineFishingSourceTests.SetUp(setup.Split(", "));

        Dictionary<string, FindLine[]> allLines = RowData.FindAll(reader => new MineFishingSource(reader));
        foreach (int level in new[] { 20, 60, 100 })
        {
            // get lines for the current rod
            FindPlace place = new MineFloors(MineArea.Mines, level, level);
            Dictionary<string, FindLine> lines = allLines
                .Select(p => (Id: p.Key, Line: p.Value.SingleOrDefault(line => line.Places.Contains(place))))
                .Where(p => p.Line?.Odds is FindOdds.Chance { IsHighest: false } && !p.Line.Conditions.Any(MineFishingSourceTests.IsUnmet))
                .ToDictionary(p => p.Id, p => p.Line! with { Amount = FindAmount.One }); // the fishing minigame multiplies the fish later
            if (setup.Contains("training rod"))
                lines = lines.Where(p => int.TryParse(p.Key[3..], out int id) && id is >= 167 and <= 172).ToDictionary(p => p.Key, p => p.Value); // the row shows other items for a normal rod

            // compare
            MineShaft mine = MineFloor.Create(level);
            Game1.random = new Random(level + setup.Length * 1000);
            new GameOdds(100_000, i =>
                {
                    Game1.stats.Set("PreciseFishCaught", (uint)i);
                    Item item = mine.getFish(0, null, 5, Game1.player, 0, Vector2.Zero);
                    return item.QualifiedItemId != "(O)102" // the row doesn't know the odds for a query
                        ? [(item.QualifiedItemId, item.Stack)]
                        : [];
                })
                .ShouldMatch($"Fishing, mine floor {level}, {setup}", lines);
        }
    }

    /// <summary>Test the shown floors and conditions.</summary>
    [Test]
    public void Show()
    {
        Game1.player.fishingLevel.Value = 5;

        RowData.Show("(O)156").Should().Equal(
            "Fishing, mine floors 20 and 60: 24% per cast",
            "Ghost, mine floors 51 to 79: 8.0% (1 in 13) per kill"
        );
        RowData.Show("(O)162").Should().Equal("Fishing, mine floor 100: 3.8% (1 in 26) per cast");
        RowData.Show("(O)79").Should().OnlyContain(line => line.StartsWith("Fishing, mine floor") && line.EndsWith(", after you get the Magnifying Glass"));
        RowData.Show("(O)890").Should().Contain(line => line.StartsWith("Fishing, mine floors 20 and 60: ") && line.Contains("during the special order"));
    }

    /// <summary>Test that baits which can catch several fish show the range.</summary>
    [Test]
    public void Show_Amount()
    {
        MineFishingSourceTests.SetUp("level 5", "bait 774");
        RowData.Show("(O)156").First().Should().EndWith("per cast, 1 to 2");
        RowData.Show("(O)168").Should().OnlyContain(line => line.EndsWith("per cast"), because: "trash is caught one at a time");
    }

    /// <summary>Test that a rod which can't catch the item isn't used, and that the row says so.</summary>
    [Test]
    public void Show_TrainingRod()
    {
        Game1.player.fishingLevel.Value = 5;
        string[] withoutRod = RowData.Show("(O)156");

        MineFishingSourceTests.SetUp("training rod");
        RowData.Show("(O)156").Should().Equal(withoutRod[0] + ", not with the Training Rod", withoutRod[1]);
        RowData.Show("(O)168").Should().Contain("Fishing, mine floors 20, 60 and 100: 17% per cast");
    }

    /// <summary>Test that uncaught fish are only hidden if the setting is off.</summary>
    [Test]
    public void Show_UncaughtFish()
    {
        RowData.Show("(O)156", showUncaughtFish: false).Should().Equal("Ghost, mine floors 51 to 79: 8.0% (1 in 13) per kill");
        RowData.Show("(O)156", showUncaughtFish: true).Should().HaveCount(2);

        Game1.player.fishCaught.Add("(O)156", new[] { 1, 1 });
        RowData.Show("(O)156", showUncaughtFish: false).Should().HaveCount(2);
    }

    /// <summary>Test that fish added by other mods are shown with their conditions.</summary>
    [Test]
    public void Show_ModFish()
    {
        MineFishingSourceTests.SetUp("level 5", "mod fish"); // on a dry day in summer

        // available now
        RowData.Show("(O)145").Should().Contain("Fishing, mine floor 60: 13% per cast, without rain, 6:00 am to 7:00 pm");

        // not available now
        RowData.Show("(O)143").Should().Equal("Fishing, mine floors 20 and 60: 38% per cast, in Winter");
        RowData.Show("(O)128").Should().OnlyContain(line => line.EndsWith("per cast, fishing level 8"));
        RowData.Show("(O)129").Should().ContainSingle(line => line.EndsWith("per cast, with Magic Bait"));

        // odds vary, since another fish competes in winter
        RowData.Show("(O)132").Should().Contain("Fishing, mine floor 20: up to 47% per cast, in rain");

        // query with unknown odds
        RowData.Show("(O)102").Should().Contain("Fishing, mine floors 20 and 60: unknown odds per cast");
    }

    /// <summary>Test fish added by other mods whose data uses less common options.</summary>
    [Test]
    public void Show_ModFish_RareOptions()
    {
        Game1.player.fishingLevel.Value = 5;
        Game1.currentLocation = new GameLocation();
        Game1.locationData["UndergroundMine"].FishAreas = new() { ["Main"] = new FishAreaData(), ["Corner"] = new FishAreaData { Position = new Rectangle(0, 0, 5, 5) } };
        Game1.locationData["UndergroundMine"].Fish.AddRange([
            new SpawnFishData { Id = "two needs", ItemId = "(O)128", IgnoreFishDataRequirements = true, RequireMagicBait = true, MinFishingLevel = 8 },
            new SpawnFishData { Id = "near land", ItemId = "(O)129", IgnoreFishDataRequirements = true, MaxDistanceFromShore = 2, MinFishingLevel = 9 },
            new SpawnFishData { Id = "in the mines", ItemId = "(O)130", IgnoreFishDataRequirements = true, Condition = "LOCATION_NAME Here UndergroundMine20" },
            new SpawnFishData { Id = "not in the mines", ItemId = "(O)131", IgnoreFishDataRequirements = true, Condition = "!LOCATION_NAME Here UndergroundMine20" },
            new SpawnFishData { Id = "storm", ItemId = "(O)132", IgnoreFishDataRequirements = true, Condition = "WEATHER Here Storm" },
            new SpawnFishData { Id = "main area", ItemId = "(O)136", IgnoreFishDataRequirements = true, FishAreaId = "Main" },
            new SpawnFishData { Id = "small area", ItemId = "(O)137", IgnoreFishDataRequirements = true, FishAreaId = "Corner" },
            new SpawnFishData { Id = "other location", ItemId = "LOCATION_FISH ExampleLake BOBBER_X BOBBER_Y WATER_DEPTH", Chance = 0.2f, IgnoreFishDataRequirements = true }
        ]);
        Game1.locationData["ExampleLake"] = new LocationData { Fish = [new SpawnFishData { Id = "pike", ItemId = "(O)144", IgnoreFishDataRequirements = true }] };

        this.GetFishingLines("(O)128").Should().NotBeEmpty().And.OnlyContain(line => line.EndsWith("per cast, with Magic Bait, fishing level 8"));
        this.GetFishingLines("(O)129").Should().NotBeEmpty().And.OnlyContain(line => line.EndsWith("per cast, fishing level 9"));
        this.GetFishingLines("(O)130").Should().NotBeEmpty().And.OnlyContain(line => line.EndsWith("per cast"));
        this.GetFishingLines("(O)131").Should().NotBeEmpty().And.OnlyContain(line => line.Contains("query"), because: "the condition isn't met in the mines, even if the player is elsewhere now");
        this.GetFishingLines("(O)132").Should().NotBeEmpty().And.OnlyContain(line => line.EndsWith("per cast, in Storm weather"));
        this.GetFishingLines("(O)136").Should().NotBeEmpty().And.OnlyContain(line => line.EndsWith("per cast"));
        this.GetFishingLines("(O)137").Should().NotBeEmpty();
        this.GetFishingLines("(O)144").Should().NotBeEmpty().And.OnlyContain(line => line.EndsWith("per cast") && !line.Contains("unknown"));
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the lines about fishing for an item.</summary>
    /// <param name="itemId">The item ID.</param>
    private string[] GetFishingLines(string itemId)
    {
        return RowData.Show(itemId).Where(line => line.StartsWith("Fishing, ")).ToArray();
    }

    /// <summary>Get whether a condition's text means that the item can't be caught now.</summary>
    /// <param name="text">The condition text.</param>
    private static bool IsUnmet(string text)
    {
        return
            text.StartsWith("fishing level")
            || text.StartsWith("with ")
            || (text.StartsWith("during the special order") && !Game1.player.team.specialOrders.Any())
            || (text == "in Winter" && Game1.season != Season.Winter)
            || (text == "in rain" && !Game1.isRaining)
            || (text.StartsWith("after you get the Magnifying Glass") && !Game1.player.hasMagnifyingGlass);
    }

    /// <summary>Set up the player and world.</summary>
    /// <param name="options">The options to apply.</param>
    private static void SetUp(params string[] options)
    {
        FishingRod rod = new(3) { isFishing = true };
        Game1.player.Items.Clear();
        Game1.player.Items.Add(rod);
        Game1.player.CurrentToolIndex = 0;

        foreach (string option in options)
        {
            string[] parts = option.Split(' ');
            switch (parts[0])
            {
                case "level":
                    Game1.player.fishingLevel.Value = int.Parse(parts[1]);
                    break;

                case "luck":
                    Game1.player.luckLevel.Value = int.Parse(parts[1]);
                    Game1.player.team.sharedDailyLuck.Value = 0.07;
                    break;

                case "food" or "drink":
                    foreach (Buff buff in ItemRegistry.Create("(O)" + parts[1]).GetFoodOrDrinkBuffs())
                        Game1.player.buffs.Apply(buff);
                    break;

                case "best":
                    Game1.player.team.sharedDailyLuck.Value = 0.1;
                    break;

                case "charm":
                    Game1.player.hasSpecialCharm = true;
                    break;

                case "bait":
                    rod.attachments[0] = ItemRegistry.Create<SObject>("(O)" + parts[1]);
                    break;

                case "magic":
                    rod.attachments[0] = ItemRegistry.Create<SObject>("(O)908");
                    break;

                case "target":
                    rod.attachments[0] = ItemRegistry.GetObjectTypeDefinition().CreateFlavoredBait(ItemRegistry.Create<SObject>("(O)" + parts[1]));
                    break;

                case "curiosity":
                    rod.attachments[1] = ItemRegistry.Create<SObject>("(O)856");
                    break;

                case "training":
                    Game1.player.Items[0] = ItemRegistry.Create<FishingRod>("(T)TrainingRod");
                    ((FishingRod)Game1.player.Items[0]).isFishing = true;
                    break;

                case "no":
                    Game1.player.Items.Clear();
                    break;

                case "magnifying":
                    Game1.player.hasMagnifyingGlass = true;
                    break;

                case "Qi":
                    RowData.StartSpecialOrder("QiChallenge2");
                    break;

                case "rain":
                    Game1.isRaining = true;
                    Game1.netWorldState.Value.GetWeatherForLocation("Default").IsRaining = true;
                    Game1.netWorldState.Value.GetWeatherForLocation("Default").Weather = Game1.weather_rain;
                    break;

                case "mod":
                    MineFishingSourceTests.AddModFish();
                    break;

                default:
                    throw new NotSupportedException($"Unknown option '{option}'.");
            }
        }
    }

    /// <summary>Add fish to the mines like another mod would.</summary>
    private static void AddModFish()
    {
        Game1.locationData["UndergroundMine"].Fish.AddRange([
            new SpawnFishData { Id = "daytime", ItemId = "(O)145", Chance = 0.6f, ApplyDailyLuck = true }, // Sunfish, which needs sun during the day
            new SpawnFishData { Id = "rain", ItemId = "(O)132", Chance = 0.5f, Precedence = -5, IgnoreFishDataRequirements = true, Condition = "WEATHER Here Rain Storm" },
            new SpawnFishData { Id = "rain in winter", ItemId = "(O)143", Chance = 0.4f, Precedence = -10, IgnoreFishDataRequirements = true, Season = Season.Winter },
            new SpawnFishData { Id = "winter", ItemId = "(O)142", Chance = 0.3f, IgnoreFishDataRequirements = true, Condition = "LOCATION_SEASON Here winter" },
            new SpawnFishData { Id = "level", ItemId = "(O)128", Chance = 0.2f, IgnoreFishDataRequirements = true, MinFishingLevel = 8 },
            new SpawnFishData { Id = "magic bait", ItemId = "(O)129", Chance = 0.3f, IgnoreFishDataRequirements = true, RequireMagicBait = true },
            new SpawnFishData { Id = "several", RandomItemId = ["(O)130", "(O)131", "(O)156"], Chance = 0.3f, IgnoreFishDataRequirements = true, ChanceBoostPerLuckLevel = 0.02f },
            new SpawnFishData { Id = "seeded", ItemId = "(O)SeaJelly", Chance = 0.25f, IgnoreFishDataRequirements = true, UseFishCaughtSeededRandom = true },
            new SpawnFishData { Id = "book", ItemId = "LOST_BOOK_OR_ITEM (O)770", Chance = 0.1f, Precedence = 1 }
        ]);
    }
}
