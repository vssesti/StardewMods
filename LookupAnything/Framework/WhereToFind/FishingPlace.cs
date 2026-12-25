using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.GameData.Locations;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>A place where every cast can catch the same things.</summary>
/// <param name="Tile">The tile with the deepest water in the place.</param>
/// <param name="Depth">The distance from that tile to the nearest land.</param>
/// <param name="Climate">The season and weather in the location.</param>
/// <param name="Name">The place's display name.</param>
/// <param name="Size">The number of water tiles in the place.</param>
/// <param name="SpotEntries">If this is a special spot, the entries which only apply there. The place is only listed for their items.</param>
/// <param name="Festival">The passive festival during which the location exists, if it isn't always there.</param>
/// <param name="ReplacedBy">The passive festivals which replace the location with another one.</param>
/// <param name="OpenTime">The time when the player can enter the location.</param>
internal record FishingPlace(FishingTile Tile, int Depth, LocationClimate Climate, FishingArea Name, int Size, HashSet<SpawnFishData>? SpotEntries = null, PassiveFestival? Festival = null, PassiveFestival[]? ReplacedBy = null, int OpenTime = TimeRange.DayStart)
{
    /*********
    ** Fields
    *********/
    /// <summary>The items which can be caught here now or later, if they're known.</summary>
    private HashSet<string>? ItemIds;


    /*********
    ** Accessors
    *********/
    /// <summary>The location.</summary>
    public GameLocation Location => this.Tile.Location;

    /// <summary>Whether the location is on the player's farm.</summary>
    public bool IsFarm => this.Location is Farm;


    /*********
    ** Public methods
    *********/
    /// <summary>Get whether an item might be caught here now or later.</summary>
    /// <param name="itemId">The qualified item ID.</param>
    /// <param name="getItemIds">Get the items which can be caught here. This is only used once, since the places are found again when the data changes.</param>
    public bool CanCatch(string itemId, Func<IEnumerable<string>> getItemIds)
    {
        this.ItemIds ??= [.. getItemIds(), "(O)79", "(O)842"]; // the notes depend on which ones the player has
        return this.ItemIds.Contains(itemId);
    }

    /// <summary>Get the moments when the player can fish here.</summary>
    /// <param name="catches">Everything which can be caught here.</param>
    /// <param name="festival">The passive festival for which to get the moments, or <c>null</c> for any other day.</param>
    public FishingMoments GetMoments(LocationCatches[] catches, PassiveFestival? festival)
    {
        festival ??= this.Festival;

        // get options
        int startTime = festival != null && this.Festival is null ? festival.Data.StartTime : TimeRange.DayStart;
        Season[] seasons;
        if (festival != null)
            seasons = [festival.Data.Season];
        else if (this.Climate.FixedSeason != null && !catches.Any(p => p.UsesCalendarSeason()))
            seasons = [Game1.season];
        else
            seasons = this.Climate.GetFishableSeasons();
        bool[] weathers = this.Climate.GetWeathers(festival);
        LocationClimate? otherRegion = catches.Select(p => p.GetOtherRegion()).FirstOrDefault(p => p != null);
        int[] times = catches
            .SelectMany(p => p.GetTimes())
            .Append(this.OpenTime)
            .Where(time => time > startTime && time < TimeRange.DayEnd)
            .Append(startTime)
            .Distinct()
            .OrderBy(p => p)
            .ToArray();

        // get moments
        string[] festivals = festival != null ? [festival.Id] : [];
        FishingMoment[] possible = (
            from season in seasons
            from isRaining in weathers
            from isRainingElsewhere in otherRegion?.GetWeathers(festival) ?? [false]
            from time in times
            where time >= this.OpenTime
            select new FishingMoment(season, isRaining, time, festivals, isRainingElsewhere)
        ).ToArray();

        return new FishingMoments(possible, this.GetNow(festival, otherRegion), Seasons: seasons.Length > 1 ? SpawnConditions.AllSeasons : seasons, times, otherRegion);
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the current moment, or <c>null</c> if the player can't fish here now.</summary>
    /// <param name="festival">The passive festival for which to get the moments, or <c>null</c> for any other day.</param>
    /// <param name="otherRegion">The region with its own weather from which fish are borrowed, if any.</param>
    private FishingMoment? GetNow(PassiveFestival? festival, LocationClimate? otherRegion)
    {
        if (
            festival?.IsToday() == false
            || this.ReplacedBy?.Any(p => p.IsToday()) == true
            || Game1.timeOfDay < this.OpenTime
            || !this.Climate.GetFishableSeasons().Contains(this.Location.GetSeason())
        )
            return null;

        return new FishingMoment(Game1.season, this.Location.IsRainingHere(), Game1.timeOfDay, Game1.netWorldState.Value.ActivePassiveFestivals.ToArray(), IsRainingElsewhere: otherRegion?.Location.IsRainingHere() == true);
    }
}

/// <summary>The moments when the player can fish in a place.</summary>
/// <param name="Possible">Every possible moment.</param>
/// <param name="Now">The current moment, or <c>null</c> if the player can't fish there now.</param>
/// <param name="Seasons">The seasons to compare with. If an item is only available in some of them, they should be mentioned.</param>
/// <param name="Times">The times when anything can change. If an item is only available at some of them, they should be mentioned.</param>
/// <param name="OtherRegion">The region with its own weather from which fish are borrowed, if any.</param>
internal record FishingMoments(FishingMoment[] Possible, FishingMoment? Now, Season[] Seasons, int[] Times, LocationClimate? OtherRegion)
{
    /// <summary>Get the display text for the seasons, weather, and times when an item can be caught, except those which don't matter.</summary>
    /// <param name="available">When the item can be caught.</param>
    public IEnumerable<string> GetText(IReadOnlyCollection<FishingMoment> available)
    {
        if (available.Count == 0)
            yield break;

        // seasons
        Season[] seasons = this.Seasons.Where(season => available.Any(p => p.Season == season)).ToArray();
        if (seasons.Length < this.Seasons.Length)
            yield return SpawnConditions.GetSeasonText(seasons);

        // weather
        bool[] weathers = available.Select(p => p.IsRaining).Distinct().ToArray();
        if (weathers.Length < this.Possible.Select(p => p.IsRaining).Distinct().Count())
            yield return SpawnConditions.GetWeatherText(rain: weathers[0]);

        bool[] weathersElsewhere = available.Select(p => p.IsRainingElsewhere).Distinct().ToArray();
        if (weathersElsewhere.Length < this.Possible.Select(p => p.IsRainingElsewhere).Distinct().Count())
            yield return SpawnConditions.GetWeatherText(rain: weathersElsewhere[0], locationName: PlaceNames.GetLocationName(this.OtherRegion!.Location));

        // times
        HashSet<int> availableTimes = available.Select(p => p.Time).ToHashSet();
        if (!this.Times.All(availableTimes.Contains))
        {
            var ranges = new List<TimeRange>();
            for (int i = 0; i < this.Times.Length; i++)
            {
                if (!availableTimes.Contains(this.Times[i]))
                    continue;

                int end = i + 1 < this.Times.Length ? this.Times[i + 1] : TimeRange.DayEnd;
                if (ranges.LastOrDefault() is { } last && last.To == this.Times[i])
                    ranges[^1] = last with { To = end };
                else
                    ranges.Add(new TimeRange(this.Times[i], end));
            }
            yield return SpawnConditions.GetTimeText(ranges);
        }
    }
}
