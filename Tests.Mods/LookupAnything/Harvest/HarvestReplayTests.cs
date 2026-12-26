using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework;
using StardewValley;
using StardewValley.GameData.Crops;
using StardewValley.TerrainFeatures;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.Harvest;

/// <summary>Compares the forecasts with the game's own daily update, for every crop in the installed game's data and for shapes which only other mods have.</summary>
/// <remarks>The game keeps its date in static fields, so to run the seasons side by side, start one process for each category.</remarks>
[TestFixture]
internal class HarvestReplayTests
{
    /*********
    ** Fields
    *********/
    /// <summary>The nights to replay, which is more than a year.</summary>
    private const int Nights = 115;

    /// <summary>The prefix for the made-up seeds.</summary>
    private const string Prefix = "Example.Mod_Replay_";

    /// <summary>The made-up crops by seed ID.</summary>
    private static readonly Dictionary<string, CropData> ModdedCrops = new()
    {
        [Prefix + "Gap"] = CreateCrop(regrowDays: 5, [4, 3], Season.Spring, Season.Fall),
        [Prefix + "OneDay"] = CreateCrop(regrowDays: 1, [1], Season.Spring, Season.Summer),
        [Prefix + "OneDayOnce"] = CreateCrop(regrowDays: -1, [1], Season.Fall),
        [Prefix + "AllSeasons"] = CreateCrop(regrowDays: 3, [2, 2, 2], Season.Spring, Season.Summer, Season.Fall, Season.Winter),
        [Prefix + "OverNewYear"] = CreateCrop(regrowDays: 6, [5, 5], Season.Winter, Season.Spring),
        [Prefix + "ThreeSeasonsOverNewYear"] = CreateCrop(regrowDays: 9, [5, 5], Season.Fall, Season.Winter, Season.Spring),
        [Prefix + "EmptyPhases"] = CreateCrop(regrowDays: 4, [0, 3, 0, 0, 2, 0], Season.Summer),
        [Prefix + "SlowRegrow"] = CreateCrop(regrowDays: 30, [1, 1], Season.Summer, Season.Fall)
    };


    /*********
    ** Unit tests
    *********/
    [SetUp]
    public void SetUp()
    {
        HarvestWorld.Reset();
        foreach ((string id, CropData data) in ModdedCrops)
            Game1.cropData[id] = data;
    }

    [TearDown]
    public void TearDown()
    {
        foreach (string id in ModdedCrops.Keys)
            Game1.cropData.Remove(id);
        HarvestWorld.Reset();
    }

    /// <summary>Test every crop on every day of a season, with every growth boost, on the farm and in a greenhouse.</summary>
    /// <param name="season">The season in which to plant.</param>
    [TestCase(Season.Spring, Category = "HarvestSpring")]
    [TestCase(Season.Summer, Category = "HarvestSummer")]
    [TestCase(Season.Fall, Category = "HarvestFall")]
    [TestCase(Season.Winter, Category = "HarvestWinter")]
    public void EveryCrop_MatchesTheGame(Season season)
    {
        Farm farm = HarvestWorld.Farm;
        GameLocation greenhouse = HarvestWorld.CreateLocation(isOutdoors: false, isGreenhouse: true);
        string?[] fertilizers = [null, "465", "466", "918"]; // Speed-Gro, Deluxe Speed-Gro, Hyper Speed-Gro
        List<string> differences = [];
        int plantings = 0;

        foreach (bool isAgriculturist in new[] { false, true })
        {
            if (isAgriculturist)
                Game1.player.professions.Add(Farmer.agriculturist);

            foreach (GameLocation place in new[] { farm, greenhouse })
            {
                HarvestWorld.SetLocation(place);
                foreach ((string seedId, CropData data) in Game1.cropData)
                {
                    if (place == farm && !data.Seasons.Contains(season))
                        continue;

                    bool[] waterOptions = data.IsPaddyCrop && place == farm ? [false, true] : [false];
                    foreach (string? fertilizer in fertilizers)
                    {
                        foreach (bool nearWater in waterOptions)
                        {
                            for (int day = 1; day <= WorldDate.DaysPerMonth; day++)
                            {
                                string? difference = Replay(seedId, place, season, day, fertilizer, nearWater);
                                if (difference != null)
                                    differences.Add($"{seedId} on the farm {place == farm}, {season} {day}, fertilizer {fertilizer}, near water {nearWater}, Agriculturist {isAgriculturist}: {difference}");
                                plantings++;
                            }
                        }
                    }
                }
            }
        }

        TestContext.WriteLine($"{season}: {plantings} plantings, {differences.Count} differences");
        plantings.Should().BeGreaterThan(10000);
        differences.Take(10).Should().BeEmpty();
    }

    /// <summary>Test that the replay sets the same fields as the game does when the player picks a crop which regrows.</summary>
    [Test]
    public void PickingACrop_StartsItsRegrowDays()
    {
        HoeDirt soil = HarvestWorld.Plant("481");
        soil.crop.growCompletely();

        soil.crop.harvest(5, 5, soil, isForcedScytheHarvest: true);

        soil.crop.fullyGrown.Value.Should().BeTrue();
        soil.crop.dayOfCurrentPhase.Value.Should().Be(4);
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Plant a crop, water it every day, and pick it when it's ready. Then compare what happened with the forecast of each day.</summary>
    /// <returns>Returns the first difference, or <c>null</c> if all forecasts were right.</returns>
    private static string? Replay(string seedId, GameLocation place, Season season, int day, string? fertilizer, bool nearWater)
    {
        HarvestWorld.SetDate(season, day);
        HarvestForecast? seedForecast = fertilizer == null && !nearWater
            ? HarvestForecast.GetForSeed(ItemRegistry.Create("(O)" + seedId))
            : null;
        HoeDirt soil = HarvestWorld.Plant(seedId, place, fertilizer, nearWater);
        Crop crop = soil.crop;
        bool regrows = Game1.cropData[seedId].RegrowDays > 0;

        List<HarvestForecast?> forecasts = []; // by the nights since planting
        List<int> harvests = [];
        Season? killedAfter = null;
        for (int night = 0; night < Nights; night++)
        {
            if (night > 0)
            {
                Season lastSeason = Game1.season;
                NextDay();
                crop.newDay(HoeDirt.watered);
                if (crop.dead.Value)
                {
                    killedAfter = lastSeason;
                    break;
                }
            }

            bool isGone = soil.crop == null; // wild seeds turn into a forage item
            if (!isGone)
                forecasts.Add(HarvestForecast.GetForCrop(crop));
            if (!isGone && !soil.readyForHarvest())
                continue;

            harvests.Add(night);
            place.objects.Clear();
            if (!regrows)
                break;
            crop.fullyGrown.Value = true; // like Crop.harvest, see PickingACrop_StartsItsRegrowDays
            crop.dayOfCurrentPhase.Value = crop.GetData().RegrowDays;
        }

        for (int night = 0; night < forecasts.Count; night++)
        {
            int[] left = harvests.Where(p => p >= night).Select(p => p - night).ToArray();
            HarvestForecast? actual = forecasts[night];

            // a crop which dies first has no date to compare with, only that it's too late
            bool isRight = left.Length == 0
                ? killedAfter != null ? actual?.Status == HarvestStatus.TooLate : actual?.DaysLeft >= Nights - night
                : actual == new HarvestForecast(HarvestStatus.InTime, left[0], regrows && killedAfter != null ? new HarvestsLeft(left.Length, killedAfter.Value) : null);
            if (!isRight)
                return $"after {night} nights, {actual} but the harvests are in {string.Join(", ", left)} days and it was killed after {killedAfter}";
        }

        return seedForecast != null && seedForecast != forecasts[0]
            ? $"{seedForecast} for the seed but {forecasts[0]} for the crop"
            : null;
    }

    /// <summary>Go to the next day.</summary>
    private static void NextDay()
    {
        if (Game1.dayOfMonth < WorldDate.DaysPerMonth)
            Game1.dayOfMonth++;
        else
            HarvestWorld.SetDate((Season)(((int)Game1.season + 1) % 4), 1, Game1.season == Season.Winter ? Game1.year + 1 : Game1.year);
    }

    /// <summary>Create the data for a made-up crop.</summary>
    private static CropData CreateCrop(int regrowDays, List<int> phases, params Season[] seasons)
    {
        return new CropData { DaysInPhase = phases, RegrowDays = regrowDays, Seasons = [.. seasons], HarvestItemId = "258" };
    }
}
