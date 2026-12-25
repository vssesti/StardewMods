using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.Extensions;
using StardewValley.GameData.LocationContexts;
using StardewValley.Locations;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>The season and weather in a location.</summary>
/// <param name="Location">The location.</param>
/// <param name="ContextId">The region which has its own weather, like Ginger Island.</param>
/// <param name="FixedSeason">The location's season, or <c>null</c> if it follows the calendar.</param>
internal record LocationClimate(GameLocation Location, string ContextId, Season? FixedSeason)
{
    /*********
    ** Public methods
    *********/
    /// <summary>Get the season and weather in a location.</summary>
    /// <param name="location">The location.</param>
    /// <remarks>Derived from <see cref="GameLocation.GetSeason"/>.</remarks>
    public static LocationClimate Get(GameLocation location)
    {
        Season? fixedSeason = null;
        for (GameLocation? current = location; current != null && fixedSeason is null; current = current.GetParentLocation())
        {
            fixedSeason = current.map != null && current.TryGetMapProperty("SeasonOverride", out string? rawSeason) && Utility.TryParseEnum(rawSeason, out Season season)
                ? season
                : current.GetLocationContext()?.SeasonOverride;
        }

        return new LocationClimate(location, location.GetLocationContextId(), fixedSeason);
    }

    /// <summary>Get the season in this location.</summary>
    /// <param name="moment">The current moment.</param>
    public Season GetSeason(FishingMoment moment)
    {
        return this.FixedSeason ?? moment.Season;
    }

    /// <summary>Get whether the weather can be rain or dry in this location.</summary>
    /// <param name="festival">The passive festival during which to check the weather, if any.</param>
    /// <returns>Returns the possible values for whether it's raining.</returns>
    public bool[] GetWeathers(PassiveFestival? festival)
    {
        // A passive festival which replaces a location in the valley is always sunny. See Game1.getWeatherModificationsForDate.
        if (festival != null && this.ContextId == LocationContexts.DefaultId && festival.GetReplacedLocations().Any(p => Game1.getLocationFromName(p.Key)?.InValleyContext() == true))
            return [false];

        bool canRain = LocationClimate.CanHaveWeather(this.ContextId, rain: true, []);
        bool canBeDry = LocationClimate.CanHaveWeather(this.ContextId, rain: false, []);
        return canRain == canBeDry
            ? [false, true]
            : [canRain];
    }

    /// <summary>Get the seasons in which the location's water can be fished.</summary>
    /// <remarks>Derived from <see cref="Railroad.isTileFishable"/>.</remarks>
    public Season[] GetFishableSeasons()
    {
        return this.Location is Railroad
            ? [Season.Spring, Season.Summer, Season.Fall]
            : SpawnConditions.AllSeasons;
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get whether a region can have a type of weather.</summary>
    /// <param name="contextId">The region's ID.</param>
    /// <param name="rain">Whether to check for rain, instead of any weather without rain.</param>
    /// <param name="checkedIds">The regions which were already checked.</param>
    private static bool CanHaveWeather(string contextId, bool rain, HashSet<string> checkedIds)
    {
        if (!checkedIds.Add(contextId) || !Game1.locationContextData.TryGetValue(contextId, out LocationContextData? context))
            return false;

        if (context.CopyWeatherFromLocation != null)
            return LocationClimate.CanHaveWeather(context.CopyWeatherFromLocation, rain, checkedIds);

        return
            context.WeatherConditions?.Any(p => SpawnConditions.RainWeathers.Any(p.Weather.EqualsIgnoreCase) == rain) == true
            || (rain && Game1.locationContextData.Any(p => p.Value.AllowRainTotem && (p.Value.RainTotemAffectsContext ?? p.Key) == contextId));
    }
}
