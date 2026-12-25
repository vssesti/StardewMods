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
        // A passive festival which replaces a location is always sunny in that region. See Game1.getWeatherModificationsForDate and LocationWeather.UpdateDailyWeather.
        if (festival?.GetReplacedLocations().Any(p => Game1.getLocationFromName(p.Key)?.GetLocationContextId() == this.ContextId) == true)
            return [false];

        // find the region which decides the weather
        string contextId = this.ContextId;
        Game1.locationContextData.TryGetValue(contextId, out LocationContextData? context);
        HashSet<string> checkedIds = [];
        while (context?.CopyWeatherFromLocation != null && checkedIds.Add(contextId))
        {
            contextId = context.CopyWeatherFromLocation;
            Game1.locationContextData.TryGetValue(contextId, out context);
        }

        // The game uses the first matching weather, else it's sunny.
        bool canRain = Game1.locationContextData.Any(p => p.Value.AllowRainTotem && (p.Value.RainTotemAffectsContext ?? p.Key) == contextId);
        bool canBeDry = false;
        bool hasLastWeather = false;
        foreach (var condition in context?.WeatherConditions ?? [])
        {
            if (SpawnConditions.RainWeathers.Any(condition.Weather.EqualsIgnoreCase))
                canRain = true;
            else
                canBeDry = true;

            hasLastWeather = GameStateQuery.IsImmutablyTrue(condition.Condition);
            if (hasLastWeather)
                break;
        }
        canBeDry = canBeDry || !hasLastWeather;

        return canRain
            ? canBeDry ? [false, true] : [true]
            : [false];
    }

    /// <summary>Get the seasons in which the location's water can be fished.</summary>
    /// <remarks>Derived from <see cref="Railroad.isTileFishable"/>.</remarks>
    public Season[] GetFishableSeasons()
    {
        return this.Location is Railroad
            ? [Season.Spring, Season.Summer, Season.Fall]
            : SpawnConditions.AllSeasons;
    }
}
