using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FluentAssertions;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework;
using StardewValley;
using StardewValley.Logging;
using StardewValley.TerrainFeatures;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.Harvest;

/// <summary>Tests <see cref="HarvestForecast"/>. The expected values are counted by hand from the growth days in the game's data, or come from replaying the game's rules.</summary>
/// <remarks>The Tooltip Values mod has the same forecast and the same expected values, so that both mods show the same dates.</remarks>
[TestFixture]
internal class HarvestForecastTests
{
    /*********
    ** Fields
    *********/
    private const string AncientFruit = "499";
    private const string Blueberry = "481";
    private const string Coffee = "433";
    private const string Corn = "487";
    private const string Cranberries = "493";
    private const string Hops = "302";
    private const string Parsnip = "472";
    private const string Rice = "273";
    private const string SpringSeeds = "495";
    private const string Strawberry = "745";

    private const string DeluxeSpeedGro = "466";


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

    /// <summary>Test the forecast for a crop which was just planted, and for its seed.</summary>
    [TestCase(Blueberry, Season.Summer, 1, "Summer 14, 4 until Summer")]
    [TestCase(Blueberry, Season.Summer, 15, "Summer 28, 1 until Summer")]
    [TestCase(Blueberry, Season.Summer, 16, "too late, Fall 1")]
    [TestCase(Strawberry, Season.Spring, 13, "Spring 21, 2 until Spring")]
    [TestCase(Cranberries, Season.Fall, 1, "Fall 8, 5 until Fall")]
    [TestCase(Hops, Season.Summer, 1, "Summer 12, 17 until Summer")]
    [TestCase(Corn, Season.Summer, 1, "Summer 15, 11 until Fall")]
    [TestCase(Coffee, Season.Spring, 1, "Spring 11, 23 until Summer")]
    [TestCase(AncientFruit, Season.Spring, 1, "Summer 1, 8 until Fall")]
    [TestCase(AncientFruit, Season.Fall, 1, "too late, Winter 1")]
    [TestCase(Parsnip, Season.Spring, 1, "Spring 5")]
    [TestCase(SpringSeeds, Season.Spring, 1, "Spring 8")]
    public void NewCrop(string seedId, Season season, int day, string expected)
    {
        HarvestWorld.SetDate(season, day);

        Describe(HarvestForecast.GetForCrop(HarvestWorld.Plant(seedId).crop)).Should().Be(expected);
        Describe(HarvestForecast.GetForSeed(ItemRegistry.Create("(O)" + seedId))).Should().Be(expected);
    }

    /// <summary>Test that a planted crop counts what makes it grow faster, and that a seed only counts the profession.</summary>
    [Test]
    public void GrowthBoosts()
    {
        HarvestWorld.SetDate(Season.Spring, 1);
        Describe(HarvestForecast.GetForCrop(HarvestWorld.Plant(Rice, nearWater: true).crop)).Should().Be("Spring 7");

        HarvestWorld.SetDate(Season.Spring, 13);
        Describe(HarvestForecast.GetForCrop(HarvestWorld.Plant(Strawberry, fertilizer: DeluxeSpeedGro).crop)).Should().Be("Spring 19, 3 until Spring");

        Game1.player.professions.Add(Farmer.agriculturist);
        Describe(HarvestForecast.GetForCrop(HarvestWorld.Plant(Strawberry).crop)).Should().Be("Spring 20, 3 until Spring");
        Describe(HarvestForecast.GetForSeed(ItemRegistry.Create("(O)" + Strawberry))).Should().Be("Spring 20, 3 until Spring");
    }

    /// <summary>Test that the date assumes the player still waters the crop today, so a dry night moves it by a day.</summary>
    [Test]
    public void DryNight()
    {
        HarvestWorld.SetDate(Season.Summer, 1);
        Crop crop = HarvestWorld.Plant(Blueberry).crop;
        crop.newDay(HoeDirt.dry);
        HarvestWorld.SetDate(Season.Summer, 2);

        Describe(HarvestForecast.GetForCrop(crop)).Should().Be("Summer 15, 4 until Summer");
    }

    /// <summary>Test the crops which don't grow any further.</summary>
    [Test]
    public void NoForecast()
    {
        Crop dead = HarvestWorld.Plant(Blueberry).crop;
        dead.Kill();
        Crop unknown = HarvestWorld.Plant(Blueberry).crop;
        unknown.netSeedIndex.Value = "RemovedMod_Seeds";

        HarvestForecast.GetForCrop(dead).Should().BeNull();
        HarvestForecast.GetForCrop(unknown).Should().BeNull();
        HarvestForecast.GetForCrop(new Crop(true, Crop.forageCrop_springOnionID, 5, 5, HarvestWorld.Farm)).Should().BeNull();
        HarvestForecast.GetForCrop(new Crop(true, Crop.forageCrop_gingerID, 5, 5, HarvestWorld.Farm)).Should().BeNull();
    }

    /// <summary>Test a crop whose seasons don't follow each other, or go on in the next year.</summary>
    [TestCase(Season.Spring, 1, "Spring 11, 4 until Spring", Season.Spring, Season.Fall)]
    [TestCase(Season.Winter, 20, "Spring 2 in year 2, 6 until Spring", Season.Winter, Season.Spring)]
    [TestCase(Season.Winter, 20, "Spring 2 in year 2", Season.Spring, Season.Summer, Season.Fall, Season.Winter)]
    public void ModdedSeasons(Season season, int day, string expected, params Season[] seasons)
    {
        HarvestWorld.AddTestCrop(growthDays: 10, regrowDays: 5, "258", seasons);
        HarvestWorld.SetDate(season, day);

        Describe(HarvestForecast.GetForCrop(HarvestWorld.Plant(HarvestWorld.TestSeed).crop)).Should().Be(expected);
    }

    /// <summary>Test an outdoor place where the map or the region sets the season, so that it never ends.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public void FixedSeason(bool setByMap)
    {
        HarvestWorld.SetDate(Season.Winter, 1);
        GameLocation place = HarvestWorld.CreateLocation(isOutdoors: true, contextId: setByMap ? "Default" : "Desert");
        if (setByMap)
        {
            place.Map = new xTile.Map();
            place.Map.Properties["SeasonOverride"] = "summer";
        }

        Describe(HarvestForecast.GetForCrop(HarvestWorld.Plant(Blueberry, place).crop)).Should().Be("Winter 14");
    }

    /// <summary>Test that the game doesn't log a warning for wrong data from another mod, which it does when it plants such a crop.</summary>
    [Test]
    public void SeedWithAWrongHarvest()
    {
        HarvestWorld.AddTestCrop(growthDays: 10, regrowDays: 5, "258", Season.Spring);
        Game1.cropData[HarvestWorld.TestSeed].HarvestItemId = "(BC)12";
        Item seed = ItemRegistry.Create("(O)" + HarvestWorld.TestSeed);

        FieldInfo field = typeof(Game1).GetField("log", BindingFlags.Static | BindingFlags.NonPublic)!;
        object? oldLog = field.GetValue(null);
        RecordingLogger log = new();
        field.SetValue(null, log);
        try
        {
            Describe(HarvestForecast.GetForSeed(seed)).Should().Be("Spring 11, 4 until Spring");
            log.Messages.Should().BeEmpty();

            HarvestWorld.Plant(HarvestWorld.TestSeed);
            log.Messages.Should().ContainSingle(because: "the game should log its warning here, else this test proves nothing");
        }
        finally
        {
            field.SetValue(null, oldLog);
        }
    }

    /// <summary>Test that a forecast changes neither the crop, the world, nor the random numbers.</summary>
    [Test]
    public void DoesNotChangeTheGame()
    {
        HoeDirt soil = HarvestWorld.Plant(Blueberry);
        Item[] seeds = Game1.cropData.Keys.Select(id => ItemRegistry.Create("(O)" + id)).ToArray();
        string before = GetState();
        Random random = Game1.random = new Random(42); // after the seeds, because creating them uses random numbers too

        foreach (Item seed in seeds)
            HarvestForecast.GetForSeed(seed).Should().NotBeNull();
        HarvestForecast.GetForCrop(soil.crop).Should().NotBeNull();

        Game1.random.Should().BeSameAs(random);
        random.Next().Should().Be(new Random(42).Next());
        GetState().Should().Be(before);

        string GetState() => string.Join('|',
            string.Join(',', soil.crop.phaseDays), soil.crop.currentPhase.Value, soil.crop.dayOfCurrentPhase.Value, soil.crop.fullyGrown.Value, soil.nearWaterForPaddy.Value,
            HarvestWorld.Farm.terrainFeatures.Count(), HarvestWorld.Farm.objects.Count(), Game1.season, Game1.dayOfMonth, Game1.year
        );
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get a short text for a forecast.</summary>
    /// <param name="forecast">The forecast to describe.</param>
    private static string? Describe(HarvestForecast? forecast)
    {
        if (forecast is null)
            return null;

        WorldDate date = new(Game1.year, Game1.season, Game1.dayOfMonth);
        date.TotalDays += forecast.DaysLeft;

        List<string> parts = [$"{date.Season} {date.DayOfMonth}{(date.Year != Game1.year ? $" in year {date.Year}" : "")}"];
        if (forecast.Status != HarvestStatus.InTime)
            parts.Insert(0, forecast.Status == HarvestStatus.TooLate ? "too late" : "not in season");
        if (forecast.HarvestsLeft is { } left)
            parts.Add($"{left.Count} until {left.LastSeason}");
        return string.Join(", ", parts);
    }


    /*********
    ** Private types
    *********/
    /// <summary>Records what the game logs.</summary>
    private class RecordingLogger : IGameLogger
    {
        /// <summary>The logged messages.</summary>
        public List<string> Messages { get; } = [];

        public void Verbose(string message) => this.Messages.Add(message);
        public void Debug(string message) => this.Messages.Add(message);
        public void Info(string message) => this.Messages.Add(message);
        public void Warn(string message) => this.Messages.Add(message);
        public void Error(string error, Exception? exception) => this.Messages.Add(error);
    }
}
