using System;
using StardewValley;
using StardewValley.Extensions;
using StardewValley.GameData.Crops;
using StardewValley.TerrainFeatures;

namespace Pathoschild.Stardew.LookupAnything.Framework;

/// <summary>Whether a crop can be harvested before its season ends.</summary>
internal enum HarvestStatus
{
    /// <summary>The crop reaches its next harvest.</summary>
    InTime,

    /// <summary>The season kills the crop before its next harvest.</summary>
    TooLate,

    /// <summary>The seed can't be planted today.</summary>
    NotInSeason
}

/// <summary>How often a crop can still be harvested.</summary>
/// <param name="Count">The number of harvests, if each one is picked on the day it is ready.</param>
/// <param name="LastSeason">The season whose end kills the crop.</param>
internal record HarvestsLeft(int Count, Season LastSeason);

/// <summary>When a crop can be harvested, if it's watered every day.</summary>
/// <param name="Status">Whether the crop can be harvested before its season ends.</param>
/// <param name="DaysLeft">The days until the next harvest, which is zero if the crop is ready.</param>
/// <param name="HarvestsLeft">The harvests left, or <c>null</c> if the crop doesn't regrow or no season kills it.</param>
internal record HarvestForecast(HarvestStatus Status, int DaysLeft, HarvestsLeft? HarvestsLeft = null)
{
    /*********
    ** Fields
    *********/
    /// <summary>The map property which sets a location's season.</summary>
    private const string SeasonOverrideProperty = "SeasonOverride";


    /*********
    ** Public methods
    *********/
    /// <summary>Get the forecast for a seed which the player plants today without fertilizer, or <c>null</c> if the item doesn't grow into a known crop.</summary>
    /// <param name="seed">The item to check.</param>
    public static HarvestForecast? GetForSeed(Item seed)
    {
        if (!seed.HasTypeObject() || !Crop.TryGetData(seed.ItemId, out CropData? data))
            return null;

        GameLocation place = HarvestForecast.GetPlaceForSeeds();
        if (HarvestForecast.HasSeasonLimit(place) && data.Seasons?.Contains(place.GetSeason()) != true)
            return new HarvestForecast(HarvestStatus.NotInSeason, 0);

        return HarvestForecast.GetForecast(HarvestForecast.Plant(seed.ItemId), data, place);
    }

    /// <summary>Get the location where the player is assumed to plant a seed.</summary>
    /// <remarks>Seeds are often bought or sorted away from the field, so only a place where they always grow counts instead of the farm.</remarks>
    public static GameLocation GetPlaceForSeeds()
    {
        GameLocation here = Game1.currentLocation;
        return here.SeedsIgnoreSeasonsHere() || here.InIslandContext()
            ? here
            : Game1.getFarm();
    }

    /// <summary>Get the forecast for a planted crop, or <c>null</c> if it doesn't grow any further.</summary>
    /// <param name="crop">The crop to check.</param>
    public static HarvestForecast? GetForCrop(Crop crop)
    {
        return !crop.dead.Value && !crop.forageCrop.Value && crop.GetData() is { } data
            ? HarvestForecast.GetForecast(crop, data, crop.currentLocation)
            : null;
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Create a crop as if the player planted it, without changing the game.</summary>
    /// <param name="seedId">The unqualified item ID of the seed.</param>
    /// <remarks>This leaves out the crop's look, for which the game uses random numbers and logs a warning if another mod's data is wrong.</remarks>
    private static Crop Plant(string seedId)
    {
        Crop crop = new();
        crop.netSeedIndex.Value = seedId;
        crop.ResetPhaseDays();

        // soil without a location can't affect the soil around it, and never counts as near water
        HoeDirt soil = new() { Location = null, crop = crop };
        soil.applySpeedIncreases(Game1.player);
        return crop;
    }

    /// <summary>Get the forecast for a crop in a given place, or <c>null</c> if it never gets to its next harvest.</summary>
    /// <param name="crop">The crop to check.</param>
    /// <param name="data">The crop's data.</param>
    /// <param name="place">The location whose season applies.</param>
    private static HarvestForecast? GetForecast(Crop crop, CropData data, GameLocation place)
    {
        if (HarvestForecast.GetDaysLeft(crop) is not { } daysLeft)
            return null;
        if (HarvestForecast.GetSeasonEnd(data, place) is not { } end)
            return new HarvestForecast(HarvestStatus.InTime, daysLeft);
        if (daysLeft > end.DaysLeft)
            return new HarvestForecast(HarvestStatus.TooLate, daysLeft);

        return new HarvestForecast(HarvestStatus.InTime, daysLeft, data.RegrowDays > 0
            ? new HarvestsLeft(1 + (end.DaysLeft - daysLeft) / data.RegrowDays, end.Season)
            : null
        );
    }

    /// <summary>Get the days until the next harvest by the rules of <see cref="Crop.newDay"/>, or <c>null</c> if the crop never gets there.</summary>
    /// <param name="crop">The crop to check.</param>
    private static int? GetDaysLeft(Crop crop)
    {
        int phase = crop.currentPhase.Value;
        int lastPhase = crop.phaseDays.Count - 1;

        if (phase >= lastPhase)
            return crop.fullyGrown.Value ? Math.Max(0, crop.dayOfCurrentPhase.Value) : 0;
        if (crop.fullyGrown.Value)
            return null;

        // the current phase takes at least one night, but the game skips later phases without any days
        int days = Math.Max(1, crop.phaseDays[phase] - crop.dayOfCurrentPhase.Value);
        for (int i = phase + 1; i < lastPhase; i++)
            days += Math.Max(0, crop.phaseDays[i]);
        return days;
    }

    /// <summary>Get the last day on which a crop is alive, or <c>null</c> if no season kills it.</summary>
    /// <param name="data">The crop's data.</param>
    /// <param name="place">The location whose season applies.</param>
    private static (int DaysLeft, Season Season)? GetSeasonEnd(CropData data, GameLocation place)
    {
        if (!HarvestForecast.HasSeasonLimit(place))
            return null;

        Season season = place.GetSeason();
        bool CanGrowIn(Season value) => data.Seasons?.Contains(value) == true;

        if (!CanGrowIn(season))
            return (0, season); // dies tonight
        if (HarvestForecast.HasFixedSeason(place))
            return null;

        int daysLeft = WorldDate.DaysPerMonth - Game1.dayOfMonth;
        for (int i = 1; i < WorldDate.MonthsPerYear; i++)
        {
            Season next = (Season)(((int)season + 1) % WorldDate.MonthsPerYear);
            if (!CanGrowIn(next))
                return (daysLeft, season);
            season = next;
            daysLeft += WorldDate.DaysPerMonth;
        }
        return null;
    }

    /// <summary>Get whether crops die in a place when their season ends.</summary>
    /// <param name="place">The location to check.</param>
    private static bool HasSeasonLimit(GameLocation place)
    {
        return place.IsOutdoors && !place.SeedsIgnoreSeasonsHere();
    }

    /// <summary>Get whether a place has the same season all year, by the rules of <see cref="GameLocation.GetSeason"/>.</summary>
    /// <param name="place">The location to check.</param>
    private static bool HasFixedSeason(GameLocation? place)
    {
        for (; place != null; place = place.GetParentLocation())
        {
            if (place.GetLocationContext()?.SeasonOverride != null)
                return true;
            if (place.Map?.Properties.TryGetValue(HarvestForecast.SeasonOverrideProperty, out var value) == true && Utility.TryParseEnum(value, out Season _))
                return true;
        }
        return false;
    }
}
