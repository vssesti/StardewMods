using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;
using StardewValley;
using StardewValley.GameData;
using StardewValley.GameData.Locations;
using StardewValley.Locations;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Tests for the lines shown by <see cref="FishingSource"/>.</summary>
[TestFixture]
internal class FishingSourceTests
{
    /*********
    ** Unit tests
    *********/
    /// <summary>Prepare the player from the approved spec's example rows. Its numbers also need Professor Snail to be free.</summary>
    [SetUp]
    public void SetUp()
    {
        GameSetup.Reset();
        GameWorld.Load("Riverland");
        Game1.player.fishingLevel.Value = 5;
        Game1.player.mailReceived.Add("islandNorthCaveOpened");
    }

    [TearDown]
    public void TearDown()
    {
        GameSetup.LoadData();
    }

    /****
    ** Example rows
    ****/
    /// <summary>Test the example rows in the approved spec.</summary>
    [Test]
    public void Show_SpecExamples()
    {
        // Catfish
        RowData.Show("(O)143").Should().Equal(
            "Fishing, Sunny Farm (east), Pelican Town (river) or Cindersap Forest (river): up to 29% per cast, in Spring, Fall or Winter, in rain, 6:00 am to 12:00 am",
            "Fishing, Secret Woods: 26% per cast, in rain, 6:00 am to 12:00 am",
            "Fishing, Witch's Swamp: 25% per cast, in rain, 6:00 am to 12:00 am"
        );

        // Tilapia
        RowData.Show("(O)701").Should().Equal(
            "Fishing, Ginger Island West (pond): 35% per cast, 6:00 am to 2:00 pm",
            "Fishing, Ginger Island North: 27% per cast, 6:00 am to 2:00 pm",
            "Fishing, Pelican Beach: 19% per cast, in Summer or Fall, 6:00 am to 2:00 pm"
        );

        // Squid
        RowData.Show("(O)151").Should().Equal(
            "Fishing, Pelican Beach: up to 32% per cast, during SquidFest (Winter 12 to 13)",
            "Fishing, Pelican Beach: up to 18% per cast, in Winter, 6:00 pm to 2:00 am",
            "Fishing, Pelican Beach: up to 8.1% (1 in 12) per cast, during the Night Market (Winter 15 to 17), 6:00 pm to 2:00 am"
        );

        // Salmon
        RowData.Show("(O)139").Should().Equal(
            "Fishing, Cindersap Forest (waterfall): up to 28% per cast, in Fall",
            "Fishing, Sunny Farm (east), Pelican Town (river) or Cindersap Forest (river): up to 25% per cast, in Fall, 6:00 am to 7:00 pm"
        );

        // Super Cucumber
        RowData.Show("(O)155").Should().Equal(
            "Fishing, Ginger Island Southeast Cave: up to 15% per cast, 6:00 pm to 2:00 am",
            "Fishing, Ginger Island South or Ginger Island Southeast: up to 14% per cast, 6:00 pm to 2:00 am",
            "Fishing, Ginger Island West (ocean): up to 13% per cast, 6:00 pm to 2:00 am",
            "Fishing, Pelican Beach: up to 12% per cast, in Summer or Fall, 6:00 pm to 2:00 am",
            "Fishing, Night Market Submarine: 3.8% (1 in 26) per cast, during the Night Market (Winter 15 to 17), 5:00 pm to 2:00 am"
        );

        // Legend
        RowData.Show("(O)163").Should().Equal("Fishing, Mountains: 10% per cast, in Spring, in rain, once, fishing level 10");
        Game1.player.fishCaught["(O)163"] = [1, 1, 1];
        RowData.Show("(O)163").Should().Equal("Fishing, Mountains: already caught, once");
        RowData.Show("(O)900").Should().Equal("Fishing, Mountains: 10% per cast, during the special order \"Extended Family\", fishing level 10");

        // Iridium Krobus
        RowData.Show("(F)2396").Should().Equal("Fishing, Cindersap Forest (south): 100% per cast, once");

        // Driftwood
        string[] driftwood = RowData.Show("(O)169");
        driftwood.Should().Contain("Fishing, anywhere outside the mines: up to 15% per cast");
        driftwood.Where(line => !line.Contains("mine floor")).Should().ContainSingle();

        // Golden Walnut
        GameWorld.FindIslandWalnuts(4);
        RowData.Show("(O)73").Should().Equal(
            "Fishing, Ginger Island Southeast (star-shaped pool): 100% per cast, once",
            "Fishing, anywhere on Ginger Island: 15% per cast, until 5 are found this way"
        );
    }

    /****
    ** Places
    ****/
    /// <summary>Test that a part of the farm is only named if the rest of its water has lower odds or none.</summary>
    [Test]
    public void Show_FarmParts()
    {
        GameWorld.Load("Wilderness");
        RowData.Show("(O)702").Should().ContainSingle(line => line.StartsWith("Fishing, Sunny Farm: "), because: "every pond has the same odds");

        GameWorld.Load("Riverland");
        RowData.Show("(O)388").Should().Equal(
            "Fishing, Pelican Town (fountain): 45% per cast",
            "Fishing, Sunny Farm (center): 31% per cast" // 30% of casts use the forest's fish instead, so slightly below 31.5% due to rounding in the game's data
        );

        GameWorld.Load("Beach");
        RowData.Show("(F)2421").Should().Equal("Fishing, Sunny Farm (southwest): 100% per cast, once");
        RowData.Show("(O)723").Should().ContainSingle(line => line.StartsWith("Fishing, Sunny Farm (ocean): "));

        foreach (string otherType in GameWorld.FarmTypes)
        {
            GameWorld.Load(otherType);
            RowData.Show("(O)734").Count(line => line.Contains("Farm")).Should().Be(otherType == "Forest" ? 1 : 0, because: "only the forest farm has Woodskip, and other farm types don't exist in the save");
        }
    }

    /// <summary>Test that a location is named without its areas if all of them are on the line.</summary>
    [Test]
    public void Show_AllAreas()
    {
        RowData.Show("(O)825").Should().Equal("Fishing, Ginger Island West: 10% per cast");
    }

    /// <summary>Test that items which any location can give have one line.</summary>
    [Test]
    public void Show_Anywhere()
    {
        Game1.player.hasMagnifyingGlass = true;
        RowData.Show("(O)79").Should().ContainSingle(line => line.StartsWith("Fishing, anywhere except the mines and Ginger Island: up to "));
        RowData.Show("(O)842").Should().ContainSingle().Which.Should().StartWith("Fishing, anywhere on Ginger Island: up to ").And.EndWith("per cast");

        RowData.StartSpecialOrder("QiChallenge2");
        RowData.Show("(O)890").Should().ContainSingle(line => line.StartsWith("Fishing, anywhere outside the mines: up to ") && line.EndsWith("per cast"));
    }

    /// <summary>Test that a location which can't be fished has no line, even if it has fishing data.</summary>
    [Test]
    public void Show_NoWater()
    {
        Game1.locationData["Backwoods"].Fish.Should().NotBeEmpty();
        RowData.Show("(O)702").Should().NotContain(line => line.Contains("Backwoods"));
    }

    /****
    ** Season, weather, and time
    ****/
    /// <summary>Test that the season and weather in each place are used, instead of those where the player is.</summary>
    [Test]
    public void Show_SeasonAndWeather()
    {
        // the island is always in summer, and has its own weather
        GameWorld.SetDate(Season.Winter, 10, 1200);
        GameWorld.SetWeather("Default", true);
        RowData.Show("(O)838").Should().OnlyContain(line => !line.Contains("in ") && !line.Contains("up to")); // Blue Discus, any weather
        RowData.Show("(O)701").Should().Contain("Fishing, Ginger Island North: 27% per cast, 6:00 am to 2:00 pm");
        RowData.Show("(O)701").Should().Contain(line => line.StartsWith("Fishing, Pelican Beach: up to ") && line.EndsWith("in Summer or Fall, 6:00 am to 2:00 pm"));

        // the desert is always sunny
        RowData.Show("(O)164").Should().Contain(line => line.StartsWith("Fishing, Calico Desert (north pond): ") && !line.Contains("rain"));
        Game1.locationData["Desert"].Fish.Add(new SpawnFishData { Id = "rain", ItemId = "(O)128", Condition = "WEATHER Here Rain Storm GreenRain", IgnoreFishDataRequirements = true });
        Game1.locationData["Desert"].Fish.Add(new SpawnFishData { Id = "winter", ItemId = "(O)131", Condition = "LOCATION_SEASON Here winter", IgnoreFishDataRequirements = true });
        RowData.Show("(O)128").Should().NotContain(line => line.Contains("Desert"));
        RowData.Show("(O)131").Should().NotContain(line => line.Contains("Desert"));

        // it never rains during the Night Market
        RowData.Show("(O)150").Should().NotContain(line => line.Contains("Night Market")); // Red Snapper, which needs rain
    }

    /// <summary>Test that places which can only be fished in some seasons say so.</summary>
    [Test]
    public void Show_Railroad([Values(Season.Summer, Season.Winter)] Season season)
    {
        GameWorld.SetDate(season, 10, 1200);
        RowData.Show("(F)2423").Should().Equal("Fishing, Railroad: 100% per cast, in Spring, Summer or Fall");

        Game1.player.mailReceived.Add("gotSpaFishing");
        RowData.Show("(F)2423").Should().Equal("Fishing, Railroad: 8.0% (1 in 13) per cast, in Spring, Summer or Fall");
    }

    /// <summary>Test that the line shows the odds for the current festival.</summary>
    [Test]
    public void Show_DuringFestival()
    {
        GameWorld.SetDate(Season.Winter, 12, 1500);
        RowData.Show("(O)151").Should().HaveCount(3)
            .And.Contain(line => line.StartsWith("Fishing, Pelican Beach: ") && !line.Contains("up to") && line.EndsWith("per cast, during SquidFest (Winter 12 to 13)"))
            .And.Contain("Fishing, Pelican Beach: up to 18% per cast, in Winter, 6:00 pm to 2:00 am");

        GameWorld.SetDate(Season.Summer, 20, 1200);
        RowData.Show("(O)138").Should()
            .Contain(line => line.StartsWith("Fishing, Cindersap Forest (river): ") && !line.Contains("up to") && line.EndsWith("per cast, during the Trout Derby (Summer 20 to 21)"))
            .And.Contain("Fishing, Cindersap Forest (river): 16% per cast, in Summer, without rain, 6:00 am to 7:00 pm");
    }

    /****
    ** Rod and bait
    ****/
    /// <summary>Test that the row says so if the player's Training Rod can't catch an item, and shows the odds for another rod.</summary>
    [Test]
    public void Show_TrainingRod()
    {
        string[] withoutRod = RowData.Show("(O)155");
        GameWorld.HoldRod("training rod");
        RowData.Show("(O)155").Should().Equal(withoutRod.Select(line => line + ", not with the Training Rod"));
        RowData.Show("(O)163").Should().Equal("Fishing, Mountains: 10% per cast, in Spring, in rain, once, not with the Training Rod, fishing level 10");
        RowData.Show("(O)Goby").Should().Equal("Fishing, Cindersap Forest (waterfall): 15% per cast, not with the Training Rod");
        RowData.Show("(O)142").Should().NotBeEmpty().And.NotContain(line => line.Contains("Training Rod"), because: "it can catch Carp");
    }

    /// <summary>Test items which need Magic Bait, and that it ignores the season, weather, and time.</summary>
    [Test]
    public void Show_MagicBait()
    {
        RowData.Show("(O)799").Should().ContainSingle(line => line.StartsWith("Fishing, Pelican Beach (southwest): ") && line.EndsWith("per cast, with Magic Bait"));

        GameWorld.HoldRod("magic bait");
        RowData.Show("(O)799").Should().ContainSingle(line => line.StartsWith("Fishing, Pelican Beach (southwest): ") && line.EndsWith("per cast"));
        RowData.Show("(O)151").Should().ContainSingle(line => line.StartsWith("Fishing, Pelican Beach: ") && !line.Contains("up to") && line.EndsWith("per cast"), because: "Squid can be caught in summer now");
    }

    /// <summary>Test how many legendary fish some baits can catch.</summary>
    [Test]
    public void Show_Amount()
    {
        GameWorld.HoldRod("bait 774");
        RowData.Show("(O)682").Should().Equal("Fishing, Sewer: 10% per cast, once");
        RowData.Show("(O)142").Should().NotBeEmpty().And.OnlyContain(line => line.Contains("per cast, 1 to 2"));

        GameWorld.HoldRod("bait ChallengeBait");
        RowData.Show("(O)682").Should().Equal("Fishing, Sewer: 10% per cast, 1 to 3, once");
    }

    /// <summary>Test that uncaught fish are only hidden if the setting is off.</summary>
    [Test]
    public void Show_UncaughtFish()
    {
        RowData.Show("(O)143", showUncaughtFish: false).Should().BeEmpty();
        RowData.Show("(F)2396", showUncaughtFish: false).Should().NotBeEmpty();

        Game1.player.fishCaught.Add("(O)143", new[] { 1, 1, 1 });
        RowData.Show("(O)143", showUncaughtFish: false).Should().HaveCount(3);
    }

    /****
    ** Conditions
    ****/
    /// <summary>Test the texts for conditions in the game's data, which are only shown while they're false.</summary>
    [Test]
    public void Show_Conditions()
    {
        Farmer player = Game1.player;

        // Snake Skull
        RowData.Show("(O)825").Should().OnlyContain(line => line.EndsWith("per cast"));
        player.mailReceived.Remove("islandNorthCaveOpened");
        RowData.Show("(O)825").Should().Equal("Fishing, Ginger Island West: 10% per cast, after you free Professor Snail");

        // Fossilized Spine
        RowData.Show("(O)821").Should().Equal("Fishing, Ginger Island North: 10% per cast, after the Dig Site bridge is repaired");
        ((IslandNorth)Game1.getLocationFromName("IslandNorth")).bridgeFixed.Value = true;
        RowData.Show("(O)821").Should().Equal("Fishing, Ginger Island North: 10% per cast");

        // Void Mayonnaise
        RowData.Show("(O)308").Should().Equal("Fishing, Witch's Swamp: 5.0% (1 in 20) per cast");
        player.Items.Add(ItemRegistry.Create("(O)308"));
        RowData.Show("(O)308").Should().Equal("Fishing, Witch's Swamp: 5.0% (1 in 20) per cast, while you carry no Void Mayonnaise");
        player.Items.Clear();
        player.mailReceived.Add("henchmanGone");
        RowData.Show("(O)308").Should().Equal("Fishing, Witch's Swamp: 5.0% (1 in 20) per cast, before you give the Henchman Void Mayonnaise");

        // Qi Bean
        RowData.StartSpecialOrder("QiChallenge2");
        GameWorld.SetDate(Season.Spring, 13, 1200); // Egg Festival
        RowData.Show("(O)890").Should().Contain(line => line.StartsWith("Fishing, anywhere outside the mines: ") && line.EndsWith("per cast, not on a festival day"));

        // legendary fish
        RowData.StartSpecialOrder("QiChallenge8");
        RowData.Show("(O)682").Should().Equal("Fishing, Sewer: 10% per cast, not during the special order \"Extended Family\", once");
        RowData.Show("(O)901").Should().Equal("Fishing, Sewer: 10% per cast");

        // Ancient Doll
        GameWorld.Load("FourCorners");
        RowData.Show("(O)103").Where(line => line.StartsWith("Fishing")).Should().Equal("Fishing, Sunny Farm (southwest): 50% per cast, after you watch the \"???\" channel on Fall 26, once");
        player.mailReceived.Add("cursed_doll");
        RowData.Show("(O)103").Where(line => line.StartsWith("Fishing")).Should().Equal("Fishing, Sunny Farm (southwest): 50% per cast, once");
        player.mailReceived.Add("eric's_prank_1");
        RowData.Show("(O)103").Where(line => line.StartsWith("Fishing")).Should().Equal("Fishing, Sunny Farm (southwest): already caught, once");
    }

    /****
    ** Only in code
    ****/
    /// <summary>Test the lines for the Ornate Necklace.</summary>
    [Test]
    public void Show_Necklace()
    {
        RowData.Show("(O)191").Should().Equal("Fishing, Railroad: 100% per cast, in Spring, Summer or Fall, after you read Secret Note #25, once");
        Game1.player.secretNotesSeen.Add(25);
        RowData.Show("(O)191").Should().Equal("Fishing, Railroad: 100% per cast, in Spring, Summer or Fall, once");

        GameWorld.SetLocation("Railroad").getFish(0, null, 0, Game1.player, 0, new(14, 55)).QualifiedItemId.Should().Be("(O)191");
        RowData.Show("(O)191").Should().Equal("Fishing, Railroad: already caught, once");
        GameWorld.SetLocation("Railroad").getFish(0, null, 0, Game1.player, 0, new(14, 55)).QualifiedItemId.Should().NotBe("(O)191");
    }

    /// <summary>Test the lines for Golden Walnuts.</summary>
    [Test]
    public void Show_GoldenWalnuts()
    {
        RowData.Show("(O)73").Should().Equal(["Fishing, Ginger Island Southeast (star-shaped pool): 100% per cast, once"], because: "all five walnuts from other water were found");

        GameLocation southEast = GameWorld.SetLocation("IslandSouthEast");
        southEast.isTileFishable(19, 21).Should().BeTrue();
        southEast.getFish(0, null, 1, Game1.player, 0, new(19, 21)).QualifiedItemId.Should().Be("(O)73");
        RowData.Show("(O)73").Should().Equal("Fishing, Ginger Island Southeast (star-shaped pool): already caught, once");
        GameWorld.FindIslandWalnuts(1);
        RowData.Show("(O)73").Should().Equal(
            ["Fishing, anywhere on Ginger Island: 15% per cast, until 5 are found this way", "Fishing, Ginger Island Southeast (star-shaped pool): already caught, once"],
            because: "lines with odds come first"
        );
        GameWorld.FindIslandWalnuts(5);

        // other catches count the walnut (the game gave 13.2% and 11.5% over 150,000 casts each)
        RowData.Show("(O)130").Should().Contain("Fishing, Ginger Island South or Ginger Island Southeast: 13% per cast, 6:00 am to 7:00 pm");
        GameWorld.FindIslandWalnuts(0);
        RowData.Show("(O)130").Should().Contain("Fishing, Ginger Island South or Ginger Island Southeast: 11% per cast, 6:00 am to 7:00 pm");
    }

    /// <summary>Test the line for the Golden Tag.</summary>
    [Test]
    public void Show_GoldenTag()
    {
        RowData.Show("(O)TroutDerbyTag").Should().Equal("Fishing: 33% per Rainbow Trout, during the Trout Derby (Summer 20 to 21)");
    }

    /// <summary>Test that a player in multiplayer sees what others already did in locations which the game hasn't sent to them.</summary>
    [Test]
    public void Show_UnsyncedLocations()
    {
        Game1.player.team.collectedNutTracker.Add("StardropPool");
        RowData.Show("(O)73").Should().Equal("Fishing, Ginger Island Southeast (star-shaped pool): already caught, once");

        Game1.player.mailReceived.Add("Island_UpgradeBridge");
        RowData.Show("(O)821").Should().Equal("Fishing, Ginger Island North: 10% per cast");
    }

    /****
    ** Other mods
    ****/
    /// <summary>Test that Magic Bait hides the conditions which it ignores.</summary>
    [Test]
    public void OtherMods_MagicBait()
    {
        GameWorld.AddFish("Sewer", "(O)128", 0.5f, p => p.Condition = "DAY_OF_WEEK Friday");
        GameWorld.AddFish("Sewer", "(O)129", 0.5f, p => { p.Condition = "DAY_OF_WEEK Friday"; p.RequireMagicBait = true; p.Precedence = -6000; });
        this.GetLinesFor("Sewer", "(O)128").Should().ContainSingle().Which.Should().StartWith("Fishing, Sewer: 50% per cast, ").And.Contain("DAY_OF_WEEK Friday");
        this.GetLinesFor("Sewer", "(O)129").Should().Equal("Fishing, Sewer: 50% per cast, with Magic Bait");

        GameWorld.HoldRod("magic bait");
        this.GetLinesFor("Sewer", "(O)128").Should().Equal("Fishing, Sewer: 25% per cast");
        this.GetLinesFor("Sewer", "(O)129").Should().Equal("Fishing, Sewer: 50% per cast");
    }

    /// <summary>Test that conditions for a change to the odds use the place and moment of the catch.</summary>
    [Test]
    public void OtherMods_ChanceModifiers()
    {
        QuantityModifier Triple(string condition) => new() { Id = "triple", Condition = condition, Modification = QuantityModifier.ModificationType.Multiply, Amount = 3 };
        GameWorld.AddFish("Sewer", "(O)128", 0.1f, p => { p.Condition = "WEATHER Here Rain Storm GreenRain"; p.ChanceModifiers = [Triple("WEATHER Target Rain Storm GreenRain")]; });
        GameWorld.AddFish("Sewer", "(O)129", 0.1f, p => { p.ChanceModifiers = [Triple("LOCATION_SEASON Here winter")]; p.Precedence = -6000; });
        GameWorld.AddFish("Sewer", "(O)130", 0.1f, p => { p.ChanceModifiers = [new() { Id = "random", RandomAmount = [1, 2, 3], Modification = QuantityModifier.ModificationType.Multiply }]; p.Precedence = -4000; });

        this.GetLinesFor("Sewer", "(O)128").Should().Equal("Fishing, Sewer: up to 27% per cast, in rain");
        this.GetLinesFor("Sewer", "(O)129").Should().Equal("Fishing, Sewer: 10% per cast");
        this.GetLinesFor("Sewer", "(O)130").Should().Equal("Fishing, Sewer: unknown odds per cast");

        GameWorld.SetDate(Season.Winter, 10, 1200);
        GameWorld.SetLocation("IslandSouth"); // which is always in summer
        this.GetLinesFor("Sewer", "(O)129").Should().Equal("Fishing, Sewer: 30% per cast");
    }

    /// <summary>Test that shared entries are only listed where they apply.</summary>
    [Test]
    public void OtherMods_SharedEntries()
    {
        GameWorld.SetLocation("Town");
        GameWorld.AddFish("Default", "(O)128", 0.1f, p => { p.Condition = "ANY \"LOCATION_NAME Here Sewer\" \"LOCATION_NAME Here Mountain\""; p.CanBeInherited = false; p.Precedence = -6000; });
        GameWorld.AddFish("Default", "(O)129", 0.1f, p => { p.Condition = "PLAYER_LOCATION_NAME Current Town"; p.CanBeInherited = false; });
        GameWorld.AddFish("Default", "LOCATION_FISH BugLand 5 5 5", 0.1f, p => p.CanBeInherited = false); // the Mutant Bug Lair can borrow from itself once

        this.GetLinesFor("Sewer", "(O)128").Should().Equal("Fishing, Mountains or Sewer: 10% per cast");
        this.GetLinesFor("Town", "(O)129").Should().ContainSingle().Which.Should().StartWith("Fishing, Pelican Town: ");
        RowData.Show("(O)796").Should().ContainSingle(line => line.StartsWith("Fishing, anywhere outside the mines: up to "));
    }

    /// <summary>Test that the time when a passive festival opens is used.</summary>
    [Test]
    public void OtherMods_FestivalOpenTime()
    {
        GameWorld.AddFish("BeachNightMarket", "(O)143", 0.5f, p => p.Condition = "IS_PASSIVE_FESTIVAL_OPEN NightMarket");
        RowData.Show("(O)143").Should().Contain("Fishing, Pelican Beach: 50% per cast, during the Night Market (Winter 15 to 17), 5:00 pm to 2:00 am");
    }

    /// <summary>Test that fish which are borrowed from a region with other weather say so.</summary>
    [Test]
    public void OtherMods_OtherRegion()
    {
        GameWorld.AddFish("Desert", "LOCATION_FISH Beach BOBBER_X BOBBER_Y WATER_DEPTH", 1);

        this.GetLinesFor("Desert", "(O)150").Should().NotBeEmpty().And.OnlyContain(line => line.EndsWith(", while it rains in Pelican Beach, 6:00 am to 7:00 pm")); // Red Snapper
        GameWorld.SetWeather("Default", true);
        this.GetLinesFor("Desert", "(O)150").Where(line => !line.Contains("Festival")).Should().NotBeEmpty().And.NotContain(line => line.Contains("up to"), because: "it bites now");
    }

    /// <summary>Test borrowed fish with a fixed tile and depth.</summary>
    [Test]
    public void OtherMods_FixedTile()
    {
        GameWorld.AddFish("Woods", "LOCATION_FISH Caldera 0 0 1", 1, p => p.MinDistanceFromShore = 3);
        this.GetLinesFor("Woods", "(O)162").Should().Equal("Fishing, Secret Woods: 10% per cast"); // Lava Eel, which has 10% in water with depth 1

        GameWorld.AddFish("Mountain", "LOCATION_FISH Forest 60 60 5", 0.5f);
        this.GetLinesFor("Mountains", "(O)702").Should().ContainSingle().Which.Should().StartWith("Fishing, Mountains: ");
    }

    /// <summary>Test an entry which lists an item and a query whose odds aren't known.</summary>
    [Test]
    public void OtherMods_UnknownShare()
    {
        GameWorld.AddFish("Sewer", null, 1, p => p.RandomItemId = ["(O)128", "LOST_BOOK_OR_ITEM (O)770"]);

        this.GetLinesFor("Sewer", "(O)128").Should().Equal("Fishing, Sewer: 50% per cast");
        this.GetLinesFor("Sewer", "(O)102").Should().Equal("Fishing, Sewer: unknown odds per cast");
        this.GetLinesFor("Sewer", "(O)142").Should().BeEmpty(because: "the game always catches something else first");
    }

    /// <summary>Test that areas where the same entries apply are all named, unless they're all of the location's water.</summary>
    [Test]
    public void OtherMods_SeveralAreas()
    {
        LocationData mountain = Game1.locationData["Mountain"];
        mountain.FishAreas = new()
        {
            ["A"] = new FishAreaData { DisplayName = "lake", Position = new(0, 0, 60, 41) },
            ["B"] = new FishAreaData { DisplayName = "river", Position = new(60, 0, 10, 41) },
            ["C"] = new FishAreaData { DisplayName = "bay" }
        };
        GameWorld.AddFish("Mountain", "(O)128", 0.5f, p => p.FishAreaId = "C");
        this.GetLinesFor("Mountains", "(O)128").Should().Equal("Fishing, Mountains (bay): 50% per cast");
        this.GetLinesFor("Mountains", "(O)698").Should().Contain(line => line.StartsWith("Fishing, Mountains (lake) or Mountains (river): ")).And.Contain(line => line.StartsWith("Fishing, Mountains (bay): "));

        // two areas without a name in the same direction
        mountain.FishAreas = new()
        {
            ["A"] = new FishAreaData { Position = new(60, 15, 6, 12) },
            ["B"] = new FishAreaData()
        };
        mountain.Fish.Last().FishAreaId = "A";
        this.GetLinesFor("Mountains", "(O)128").Should().Equal("Fishing, Mountains (center): 50% per cast");
    }

    /// <summary>Test that locations, areas, spots, and festivals added by other mods are listed.</summary>
    [Test]
    public void OtherMods()
    {
        ExampleMod.Add(); // on a dry day in summer, with fishing level 5

        // areas
        this.GetModLines("(O)128").Should().Equal("Fishing, Example Lake (cold water): 50% per cast");
        this.GetModLines("(O)129").Should().Equal(
            "Fishing, Example Lake (south): 25% per cast, in Winter",
            "Fishing, Example Lake (cold water): 13% per cast, in Winter"
        );

        // level
        this.GetModLines("(O)130").Should().Equal("Fishing, Example Lake (south): 50% per cast, fishing level 8");

        // spot
        this.GetModLines("(O)131").Should().Equal("Fishing, Example Lake (south): 40% per cast");

        // weather
        this.GetModLines("(O)132").Should().Equal(
            "Fishing, Example Lake (south): up to 20% per cast, in rain",
            "Fishing, Example Lake (cold water): up to 10% per cast, in rain"
        );

        // festival
        this.GetModLines("(O)136").Should().Equal(
            "Fishing, Example Lake (south): 50% per cast, during the Example Festival (Summer 15 to 16)",
            "Fishing, Example Lake (cold water): 25% per cast, during the Example Festival (Summer 15 to 16)"
        );
        RowData.Show("(O)148").Should().Contain("Fishing, Mountains: 25% per cast, during the Example Festival (Summer 15 to 16)");
        RowData.Show("(O)147").Should().NotContain(line => line.Contains("Mountains"), because: "it never rains while a festival replaces a location in the valley");

        // unknown condition
        this.GetModLines("(O)137").Should().HaveCount(2).And.OnlyContain(line => line.EndsWith("query \"PLAYER_HAS_MAIL Current Example.Mod_Mail\""));

        // borrowed fish
        this.GetModLines("(O)144").Should().Equal( // 'Here' is where the player fishes
            "Fishing, Example Lake (south): up to 19% per cast, in Winter",
            "Fishing, Example Lake (cold water): up to 9.4% (1 in 11) per cast, in Winter"
        );
        this.GetModLines("(O)145").Should().Equal( // the season field uses the place it comes from, which is always in summer
            "Fishing, Example Island: 40% per cast",
            "Fishing, Example Lake (south): 20% per cast",
            "Fishing, Example Lake (cold water): 10% per cast"
        );
        this.GetModLines("(O)146").Should().ContainSingle(because: "it can't be borrowed").Which.Should().StartWith("Fishing, Example Island: ");
        RowData.Show("(O)147").Should().NotContain(line => line.Contains("Example Ruins"), because: "the location isn't loaded");

        // shared entry which only applies in some locations
        RowData.Show("(O)330").Where(line => line.StartsWith("Fishing, ") && !line.Contains("mine floor")).Should().Equal("Fishing, Pelican Town or Mountains: 10% per cast");
    }

    /// <summary>Test a farm type added by another mod.</summary>
    [Test]
    public void OtherMods_Farm()
    {
        ExampleMod.Add();
        ExampleMod.AddFarm();

        RowData.Show("(O)149").Should().Contain("Fishing, Example Farm (west): 30% per cast", because: "it bites in half of the 60% of casts which don't use the sewer's fish");
        this.GetFarmLines("(O)145").Should().Equal("Fishing, Example Farm: 12% per cast");
        this.GetFarmLines("(O)682").Should().Equal("Fishing, Example Farm: 4.0% (1 in 25) per cast, once");
    }

    /// <summary>Test that an entry which can't be read is skipped with one message.</summary>
    [Test]
    public void OtherMods_UnreadableEntry()
    {
        Game1.locationData["Town"].Fish.Add(new SpawnFishData { Id = "broken", ItemId = "(O)128", Condition = "NOT_A_QUERY" });
        Game1.locationData["Town"].Fish.Add(new SpawnFishData { Id = "broken query", ItemId = "LOCATION_FISH Beach" });
        Game1.locationData["Sewer"].Fish.Add(new SpawnFishData { Id = "loop", ItemId = "LOCATION_FISH BugLand BOBBER_X BOBBER_Y WATER_DEPTH" });
        Game1.locationData["BugLand"].Fish.Add(new SpawnFishData { Id = "loop", ItemId = "LOCATION_FISH Sewer BOBBER_X BOBBER_Y WATER_DEPTH" });

        List<string> log = [];
        ItemFinder finder = new(new TestMonitor(log));
        for (int i = 0; i < 3; i++)
            FindRow.Create(finder.Find(ItemRegistry.Create("(O)143"), true)).Lines.Should().HaveCount(3);

        log.Should().HaveCount(4);
        log.Should().ContainSingle(p => p.Contains("fish 'broken' in location 'Town'"));
        log.Should().ContainSingle(p => p.Contains("fish 'broken query' in location 'Town'"));
        log.Should().ContainSingle(p => p.Contains("fish 'loop' in location 'Sewer'"));
        log.Should().ContainSingle(p => p.Contains("fish 'loop' in location 'BugLand'"));
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the lines about a location for an item.</summary>
    private IEnumerable<string> GetLinesFor(string locationName, string itemId)
    {
        return RowData.Show(itemId).Where(line => line.StartsWith("Fishing, ") && line.Contains(locationName) && !line.Contains("mine floor"));
    }

    /// <summary>Get the lines about the made-up lake or island for an item.</summary>
    private IEnumerable<string> GetModLines(string itemId)
    {
        return RowData.Show(itemId).Where(line => line.Contains("Example Lake") || line.Contains("Example Island"));
    }

    /// <summary>Get the lines about the farm for an item.</summary>
    private IEnumerable<string> GetFarmLines(string itemId)
    {
        return RowData.Show(itemId).Where(line => line.Contains("Farm"));
    }
}
