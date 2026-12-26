using System.Collections.Generic;
using FluentAssertions;
using NUnit.Framework;
using StardewValley;
using StardewValley.TerrainFeatures;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.Harvest;

/// <summary>Tests the harvest rows which the lookup window shows for seeds and planted crops.</summary>
[TestFixture]
internal class HarvestRowTests
{
    /*********
    ** Fields
    *********/
    private const string Blueberry = "481";
    private const string CactusSeeds = "802";
    private const string Coffee = "433";
    private const string Corn = "487";
    private const string Parsnip = "472";
    private const string SpringSeeds = "495";
    private const string Strawberry = "745";


    /*********
    ** Unit tests
    *********/
    [SetUp]
    public void SetUp()
    {
        HarvestWorld.Reset();
    }

    [OneTimeTearDown]
    public void TearDown()
    {
        HarvestWorld.Reset();
    }

    /****
    ** Seeds
    ****/
    /// <summary>Test the rows for a seed in the inventory.</summary>
    [TestCase(Blueberry, Season.Summer, 1, "Summer 14 (in 13 days), if planted today", "4 until the end of Summer")]
    [TestCase(Corn, Season.Summer, 1, "Summer 15 (in 14 days), if planted today", "11 until the end of Fall")]
    [TestCase(Coffee, Season.Spring, 1, "Spring 11 (in 10 days), if planted today", "23 until the end of Summer")]
    [TestCase(Parsnip, Season.Spring, 1, "Spring 5 (in 4 days), if planted today", null)]
    [TestCase(SpringSeeds, Season.Spring, 1, "Spring 8 (in 7 days), if planted today", null)]
    [TestCase(CactusSeeds, Season.Winter, 20, "Spring 4 in year 2 (in 12 days), if planted today", null)] // grows in all seasons
    [TestCase(Blueberry, Season.Summer, 16, "too late in the season for the next harvest (would be on Fall 1)", null)]
    [TestCase(Blueberry, Season.Spring, 10, "can't grow outside in Spring", null)]
    [TestCase("770", Season.Spring, 1, null, null)] // Mixed Seeds
    [TestCase("MixedFlowerSeeds", Season.Spring, 1, null, null)]
    [TestCase("251", Season.Spring, 1, null, null)] // Tea Sapling
    [TestCase("258", Season.Summer, 1, null, null)] // the fruit, not the seed
    public void Seed(string itemId, Season season, int day, string? harvest, string? harvestsLeft)
    {
        HarvestWorld.SetDate(season, day);

        AssertRows(HarvestWorld.LookUpItem("(O)" + itemId), harvest, harvestsLeft);
    }

    /// <summary>Test that the new rows for a seed are above its other rows.</summary>
    [Test]
    public void Seed_ShowsItsHarvestFirst()
    {
        HarvestWorld.SetDate(Season.Summer, 1);

        HarvestWorld.LookUpItem("(O)" + Blueberry).Keys.Should().StartWith(new[] { "Harvest", "Harvests left", "Crop" });
    }

    /// <summary>Test that a seed counts the player's profession.</summary>
    [Test]
    public void Seed_CountsAgriculturist()
    {
        Game1.player.professions.Add(Farmer.agriculturist);
        HarvestWorld.SetDate(Season.Spring, 13);

        AssertRows(HarvestWorld.LookUpItem("(O)" + Strawberry), "Spring 20 (in 7 days), if planted today", "3 until the end of Spring");
    }

    /// <summary>Test that a seed only uses the player's place if it always grows there. It's always summer in the desert, but not on the farm.</summary>
    [TestCase("greenhouse", "Spring 5 in year 2 (in 13 days), if planted today")]
    [TestCase("island house", "Spring 5 in year 2 (in 13 days), if planted today")]
    [TestCase("outdoor island map from another mod", "can't grow outside in Summer")] // it's always summer there
    [TestCase("desert", "can't grow outside in Winter")]
    [TestCase("shop", "can't grow outside in Winter")]
    public void Seed_UsesThePlaceWhereItGrows(string place, string harvest)
    {
        HarvestWorld.SetDate(Season.Winter, 20);
        HarvestWorld.SetLocation(place switch
        {
            "greenhouse" => HarvestWorld.CreateLocation(isOutdoors: false, isGreenhouse: true),
            "island house" => HarvestWorld.CreateLocation(isOutdoors: false, contextId: "Island"),
            "outdoor island map from another mod" => HarvestWorld.CreateLocation(isOutdoors: true, contextId: "Island"),
            "desert" => HarvestWorld.CreateLocation(isOutdoors: true, contextId: "Desert"),
            _ => HarvestWorld.CreateLocation(isOutdoors: false)
        });

        AssertRows(HarvestWorld.LookUpItem("(O)" + (place.StartsWith("outdoor") ? Parsnip : Blueberry)), harvest, null);
    }

    /****
    ** Planted crops
    ****/
    /// <summary>Test the rows for a crop which was just planted on the farm.</summary>
    [TestCase(Blueberry, Season.Summer, 1, "Summer 14 (in 13 days)", "4 until the end of Summer")]
    [TestCase(Corn, Season.Summer, 1, "Summer 15 (in 14 days)", "11 until the end of Fall")]
    [TestCase(Coffee, Season.Spring, 1, "Spring 11 (in 10 days)", "23 until the end of Summer")]
    [TestCase(Parsnip, Season.Spring, 1, "Spring 5 (in 4 days)", null)]
    [TestCase(SpringSeeds, Season.Spring, 1, "Spring 8 (in 7 days)", null)]
    [TestCase(Blueberry, Season.Summer, 16, "too late in the season for the next harvest (would be on Fall 1)", null)]
    public void PlantedCrop(string seedId, Season season, int day, string harvest, string? harvestsLeft)
    {
        HarvestWorld.SetDate(season, day);
        HarvestWorld.Plant(seedId);

        AssertRows(HarvestWorld.LookUpCrop(), harvest, harvestsLeft);
    }

    /// <summary>Test the rows for a crop which had its first harvest before.</summary>
    [TestCase(15, 3, "Summer 18 (in 3 days)", "3 until the end of Summer")]
    [TestCase(17, 1, "Summer 18 (tomorrow)", "3 until the end of Summer")]
    [TestCase(22, 0, "now", "2 until the end of Summer")]
    [TestCase(26, 4, "too late in the season for the next harvest (would be on Fall 2)", null)] // picked today
    public void PlantedCrop_CountsFromToday(int day, int daysToRegrow, string harvest, string? harvestsLeft)
    {
        HarvestWorld.SetDate(Season.Summer, day);
        Crop crop = HarvestWorld.Plant(Blueberry).crop;
        crop.growCompletely();
        crop.fullyGrown.Value = true;
        crop.dayOfCurrentPhase.Value = daysToRegrow;

        AssertRows(HarvestWorld.LookUpCrop(), harvest, harvestsLeft);
    }

    /// <summary>Test that a crop in the greenhouse or in a garden pot indoors has no season limit, wherever the player is.</summary>
    [TestCase(false, false)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public void PlantedCropIndoors_HasNoLimit(bool inPot, bool isPlayerThere)
    {
        HarvestWorld.SetDate(Season.Fall, 20);
        GameLocation building = HarvestWorld.CreateLocation(isOutdoors: false, isGreenhouse: !inPot);
        if (inPot)
            HarvestWorld.PlantInPot(Blueberry, building);
        else
            HarvestWorld.Plant(Blueberry, building);
        if (isPlayerThere)
            HarvestWorld.SetLocation(building);

        AssertRows(inPot ? HarvestWorld.LookUpPotCrop(building) : HarvestWorld.LookUpCrop(building), "Winter 5 (in 13 days)", null);
    }

    /// <summary>Test that a crop on the farm keeps its season limit while the player is in the greenhouse.</summary>
    [Test]
    public void PlantedCrop_UsesItsOwnPlace()
    {
        HarvestWorld.SetDate(Season.Summer, 16);
        HarvestWorld.Plant(Blueberry);
        HarvestWorld.PlantInPot(Blueberry, HarvestWorld.CreateLocation(isOutdoors: false));
        HarvestWorld.SetLocation(HarvestWorld.CreateLocation(isOutdoors: false, isGreenhouse: true));

        AssertRows(HarvestWorld.LookUpCrop(), "too late in the season for the next harvest (would be on Fall 1)", null);
    }

    /// <summary>Test that a crop in a garden pot outdoors has the season limit of its place.</summary>
    [Test]
    public void PlantedCropInAPotOutdoors_HasALimit()
    {
        HarvestWorld.SetDate(Season.Summer, 15);
        HarvestWorld.PlantInPot(Blueberry, HarvestWorld.Farm);

        AssertRows(HarvestWorld.LookUpPotCrop(HarvestWorld.Farm), "Summer 28 (in 13 days)", "1 until the end of Summer");
    }

    /// <summary>Test that a crop dies in the season which it skips, even if the date is in a season in which it grows.</summary>
    [Test]
    public void PlantedCrop_CannotSkipASeason()
    {
        HarvestWorld.AddTestCrop(growthDays: 40, regrowDays: -1, "258", Season.Spring, Season.Fall);
        HarvestWorld.SetDate(Season.Spring, 20);
        HarvestWorld.Plant(HarvestWorld.TestSeed);

        AssertRows(HarvestWorld.LookUpCrop(), "too late in the season for the next harvest (would be on Fall 4)", null);
    }

    /// <summary>Test that a planted crop shows its own rows if its product is a seed too, either for itself or for another crop.</summary>
    [TestCase(HarvestWorld.TestSeed)]
    [TestCase(Corn)]
    public void PlantedCropWhichProducesSeeds_ShowsItsOwnRows(string product)
    {
        Game1.player.professions.Add(Farmer.agriculturist);
        HarvestWorld.AddTestCrop(growthDays: 10, regrowDays: 5, product, Season.Spring);
        HarvestWorld.SetDate(Season.Spring, 3);
        HarvestWorld.Plant(HarvestWorld.TestSeed);

        Dictionary<string, string> rows = HarvestWorld.LookUpCrop();

        AssertRows(rows, "Spring 12 (in 9 days)", "4 until the end of Spring");
        rows["Crop"].Should().Contain("harvest after 9 days, then every 5 days").And.Contain("grows in Spring");
        rows.Should().ContainKeys("Watered", "Fertilized");
    }

    /// <summary>Test the planted crops which don't grow any further.</summary>
    [Test]
    public void PlantedCrop_WithoutHarvestRows()
    {
        HoeDirt soil = HarvestWorld.Plant(Blueberry);
        soil.crop.Kill();
        AssertRows(HarvestWorld.LookUpCrop(), null, null);
        HarvestWorld.LookUpCrop()["Crop"].Should().Be("This crop is dead.");

        soil = HarvestWorld.Plant(Blueberry);
        soil.crop.netSeedIndex.Value = "RemovedMod_Seeds";
        AssertRows(HarvestWorld.LookUpCrop(), null, null);

        soil.crop = new Crop(true, Crop.forageCrop_springOnionID, 5, 5, HarvestWorld.Farm);
        AssertRows(HarvestWorld.LookUpCrop(), null, null);
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Assert the harvest rows.</summary>
    /// <param name="rows">The rows which the window shows.</param>
    /// <param name="harvest">The expected text for the next harvest, or <c>null</c> if there should be no such row.</param>
    /// <param name="harvestsLeft">The expected text for the harvests left, or <c>null</c> if there should be no such row.</param>
    private static void AssertRows(Dictionary<string, string> rows, string? harvest, string? harvestsLeft)
    {
        rows.GetValueOrDefault("Harvest").Should().Be(harvest);
        rows.GetValueOrDefault("Harvests left").Should().Be(harvestsLeft);
    }
}
