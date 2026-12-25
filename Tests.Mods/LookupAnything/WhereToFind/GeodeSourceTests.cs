using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;
using StardewValley;
using StardewValley.GameData.Objects;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Tests for <see cref="GeodeSource"/> which compare it with the game's own code.</summary>
[TestFixture]
internal class GeodeSourceTests
{
    /*********
    ** Unit tests
    *********/
    [SetUp]
    public void SetUp()
    {
        GameSetup.Reset();
        Game1.player.stats.Set("GeodesCracked", 100u);
    }

    [TearDown]
    public void TearDown()
    {
        GameSetup.LoadData();
    }

    /// <summary>Get the ID of every geode in the game's data.</summary>
    public static IEnumerable<string> GetGeodes()
    {
        return ["275", "535", "536", "537", "749", "791"];
    }

    /// <summary>Test that every geode in the game's data is tested.</summary>
    [Test]
    public void AllGeodesTested()
    {
        Game1.objectData.Keys
            .Where(id => Utility.IsGeode(ItemRegistry.Create("(O)" + id)) && !id.Contains("MysteryBox"))
            .Should().BeEquivalentTo(GeodeSourceTests.GetGeodes());
    }

    /// <summary>Test that the odds match the game's code.</summary>
    [Test, Pairwise]
    public void MatchesGame([ValueSource(nameof(GetGeodes))] string id, [Values(0, 26, 120)] int deepestFloor, [Values] bool qiBeans, [Values] bool hasHat)
    {
        Game1.player.deepestMineLevel = deepestFloor;
        if (qiBeans)
            RowData.StartSpecialOrder("QiChallenge2");
        if (hasHat)
            Game1.player.mailReceived.Add("goldenCoconutHat");

        this.AssertMatchesGame(id);
    }

    /// <summary>Test that a geode added by another mod matches the game's code.</summary>
    [Test]
    public void MatchesGame_ModGeode()
    {
        GeodeSourceTests.AddGeode("Example.Mod_Geode", defaultItems: true,
            new ObjectGeodeDropData { Id = "late", ItemId = "(O)74", Chance = 0.5, Precedence = 10, MinStack = 2, MaxStack = 4 },
            new ObjectGeodeDropData { Id = "random", RandomItemId = ["(O)60", "(O)62", "(O)60"], Chance = 0.4, Condition = "RANDOM 0.5 @addDailyLuck" },
            new ObjectGeodeDropData { Id = "query", ItemId = "RANDOM_ITEMS (H)", Chance = 0.3, Precedence = 5 },
            new ObjectGeodeDropData { Id = "unavailable", ItemId = "(O)72", Condition = "SEASON Winter" }
        );
        Game1.player.deepestMineLevel = 120;
        Game1.player.team.sharedDailyLuck.Value = 0.1;

        this.AssertMatchesGame("Example.Mod_Geode");
    }

    /// <summary>Test that a geode added by another mod is shown, including items from a query and items which aren't available now.</summary>
    [Test]
    public void Show_ModGeode()
    {
        GeodeSourceTests.AddGeode("Example.Mod_Geode", defaultItems: false,
            new ObjectGeodeDropData { Id = "season", ItemId = "(O)72", Chance = 0.2, Condition = "SEASON Winter" },
            new ObjectGeodeDropData { Id = "time", ItemId = "(O)60", Chance = 0.1, Condition = "TIME 600 1200" },
            new ObjectGeodeDropData { Id = "weather", ItemId = "(O)62", Chance = 0.1, Condition = "WEATHER Here Snow" },
            new ObjectGeodeDropData { Id = "dish", ItemId = "LOST_BOOK_OR_ITEM (O)770", Chance = 0.5 },
            new ObjectGeodeDropData { Id = "all", ItemId = "(O)348", Chance = 1 }
        );

        RowData.Show("(O)72").Should().Contain("Example Geode: 20% per geode, in Winter");
        RowData.Show("(O)102").Should().Contain("Example Geode: unknown odds per geode");
        RowData.Show("(O)60").Should().Contain("Example Geode: 10% per geode, 6:00 am to 12:10 pm");
        RowData.Show("(O)62").Should().Contain("Example Geode: 9.0% (1 in 11) per geode, in Snow weather");
        RowData.Show("(O)348").Should().Contain("Example Geode: 45% per geode");
    }

    /// <summary>Test the amounts and conditions of the game's geodes.</summary>
    [Test]
    public void Show_GameGeodes()
    {
        Game1.player.stats.Set("GeodesCracked", 3u);
        Game1.player.deepestMineLevel = 10;

        RowData.Show("(O)74").Should().Contain("Omni Geode: 0.4% (1 in 250) per geode, after you open 16 geodes");
        RowData.Show("(O)384").Should().Contain("Frozen Geode: 6.3% (1 in 16) per geode, 1 to 20, after mine floor 76 is reached");
        RowData.Show("(O)890").Should().Contain(line => line.StartsWith("Geode: 10% per geode, 1 to 5, during the special order \""));
        RowData.Show("(H)75").Should().Contain("Golden Coconut: 5.0% (1 in 20) per coconut, once");

        Game1.player.mailReceived.Add("goldenCoconutHat");
        RowData.Show("(H)75").Should().BeEmpty(because: "the player can only get the hat once");
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Assert that a geode's odds match the game's code.</summary>
    /// <param name="id">The geode's unqualified item ID.</param>
    private void AssertMatchesGame(string id)
    {
        // get lines
        string name = ItemRegistry.GetData("(O)" + id).DisplayName;
        Dictionary<string, FindLine> lines = RowData.FindAll()
            .Select(p => (Id: p.Key, Line: p.Value.SingleOrDefault(line => line.Name == name && line.Conditions.All(text => text == "once"))))
            .Where(p => p.Line != null)
            .ToDictionary(p => p.Id, p => p.Line!);

        // compare
        Item geode = ItemRegistry.Create("(O)" + id);
        GameOdds odds = new(300_000, i =>
        {
            Game1.player.stats.Set("GeodesCracked", (uint)(100 + i));
            Item item = Utility.getTreasureFromGeode(geode);
            return [(item.QualifiedItemId, item.Stack)];
        });
        odds.ShouldMatch(name, lines);
    }

    /// <summary>Add a geode to the loaded data.</summary>
    private static void AddGeode(string id, bool defaultItems, params ObjectGeodeDropData[] drops)
    {
        Game1.objectData[id] = new ObjectData
        {
            Name = id,
            DisplayName = "Example Geode",
            Type = "Basic",
            GeodeDropsDefaultItems = defaultItems,
            GeodeDrops = drops.ToList()
        };
    }
}
