using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Pathoschild.Stardew.Common;
using StardewValley;
using StardewValley.Extensions;
using StardewValley.GameData.SpecialOrders;
using StardewValley.SpecialOrders;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>A range of times in the 26-hour format used by the game.</summary>
/// <param name="From">The first time.</param>
/// <param name="To">The time when it ends.</param>
internal record TimeRange(int From, int To)
{
    /// <summary>The first time of a game day.</summary>
    public const int DayStart = 600;

    /// <summary>The time when a game day ends.</summary>
    public const int DayEnd = 2600;

    /// <summary>Get whether a time is in this range.</summary>
    /// <param name="time">The time to check.</param>
    public bool Contains(int time)
    {
        return time >= this.From && time < this.To;
    }
}

/// <summary>The locations where an entry applies.</summary>
/// <param name="Here">The location where the player would be.</param>
/// <param name="Target">The location which has the entry.</param>
/// <param name="IsExact">Whether the entry only applies in these locations, instead of in any similar location.</param>
internal record ConditionLocations(GameLocation Here, GameLocation Target, bool IsExact);

/// <summary>The place whose season or weather a condition checks.</summary>
internal enum ConditionPlace
{
    /// <summary>The calendar season, which is the same everywhere.</summary>
    World,

    /// <summary>The location where the player is.</summary>
    Here,

    /// <summary>The location which has the entry. For fishing, this is another location if the fish is borrowed.</summary>
    Target
}

/// <summary>A condition for the season.</summary>
/// <param name="Place">The place whose season is checked.</param>
/// <param name="Seasons">The seasons in which the condition is met.</param>
internal record SeasonCondition(ConditionPlace Place, Season[] Seasons);

/// <summary>A condition for the weather.</summary>
/// <param name="Place">The place whose weather is checked.</param>
/// <param name="InRain">Whether the condition is met when it's raining.</param>
/// <param name="InSun">Whether the condition is met when it isn't raining.</param>
internal record WeatherCondition(ConditionPlace Place, bool InRain, bool InSun);

/// <summary>A condition for a passive festival.</summary>
/// <param name="Id">The festival's ID.</param>
/// <param name="NeedsOpen">Whether the festival must be open, instead of only being today.</param>
/// <param name="IsNegated">Whether the condition is met without the festival.</param>
internal record FestivalCondition(string Id, bool NeedsOpen, bool IsNegated);

/// <summary>A condition which is randomly true.</summary>
/// <param name="Chance">The chance that the random check passes, before any luck.</param>
/// <param name="AddsDailyLuck">Whether to add the player's daily luck to the chance.</param>
/// <param name="IsNegated">Whether the condition is met if the check fails.</param>
internal record RandomCondition(double Chance, bool AddsDailyLuck, bool IsNegated);

/// <summary>The conditions for a spawn entry in the game data, split into the parts which affect how its odds are shown.</summary>
/// <param name="Randoms">The conditions which are randomly true.</param>
/// <param name="Seasons">The conditions for the season.</param>
/// <param name="Weather">The conditions for the weather.</param>
/// <param name="Times">The times when the entry is available, or empty for any time.</param>
/// <param name="Festivals">The conditions for passive festivals.</param>
/// <param name="Others">Any other conditions.</param>
internal record SpawnConditions(RandomCondition[] Randoms, SeasonCondition[] Seasons, WeatherCondition[] Weather, TimeRange[] Times, FestivalCondition[] Festivals, SourceCondition[] Others)
{
    /*********
    ** Fields
    *********/
    /// <summary>The seasons in order.</summary>
    public static readonly Season[] AllSeasons = [Season.Spring, Season.Summer, Season.Fall, Season.Winter];

    /// <summary>The weather IDs which count as rain.</summary>
    public static readonly string[] RainWeathers = [Game1.weather_rain, Game1.weather_lightning, Game1.weather_green_rain];


    /*********
    ** Public methods
    *********/
    /// <summary>Read a game state query.</summary>
    /// <param name="condition">The game state query to read.</param>
    /// <param name="setsFlag">The mail flag set by the entry, if any. An entry which needs this flag to be unset can only happen once.</param>
    /// <param name="ignoreKeys">The query names to ignore.</param>
    /// <param name="places">The locations where the entry applies, or <c>null</c> for the current location.</param>
    /// <exception cref="FormatException">The query is invalid.</exception>
    public static SpawnConditions Read(string? condition, string? setsFlag = null, ISet<string>? ignoreKeys = null, ConditionLocations? places = null)
    {
        if (condition != null && places is { IsExact: true })
            condition = Regex.Replace(condition, @"\bPLAYER_(LOCATION_(?:CONTEXT|NAME|UNIQUE_NAME)) Current\b", "$1 Here", RegexOptions.IgnoreCase); // the player would be in that location

        SpawnConditions result = new([], [], [], [], [], []);
        if (GameStateQuery.IsImmutablyTrue(condition))
            return result;
        if (GameStateQuery.IsImmutablyFalse(condition))
            return result with { Others = [new SourceCondition("", IsMet: false, IsPossible: false)] };

        string[] rawQueries = GameStateQuery.SplitRaw(condition);
        GameStateQuery.ParsedGameStateQuery[] queries = GameStateQuery.Parse(condition);
        for (int i = 0; i < queries.Length; i++)
        {
            (string[] query, bool negated) = (queries[i].Query, queries[i].Negated);
            if (queries[i].Error is { } error)
                throw new FormatException($"Invalid condition '{condition}': {error}.");
            if (ignoreKeys?.Contains(query[0]) == true)
                continue;

            string rawQuery = rawQueries[i].Trim();
            string rawKey = negated ? rawQuery.TrimStart('!') : rawQuery;
            switch (query[0].ToUpperInvariant())
            {
                case "RANDOM" when double.TryParse(ArgUtility.Get(query, 1), NumberStyles.Float, CultureInfo.InvariantCulture, out double chance):
                    result = result with { Randoms = [.. result.Randoms, new RandomCondition(chance, AddsDailyLuck: query.Skip(2).Any(option => option.EqualsIgnoreCase("@addDailyLuck")), IsNegated: negated)] };
                    break;

                case "SEASON":
                    result = result with { Seasons = [.. result.Seasons, SpawnConditions.GetSeasons(ConditionPlace.World, query.Skip(1), negated)] };
                    break;

                case "LOCATION_SEASON" when SpawnConditions.TryGetPlace(query, out ConditionPlace place):
                    result = result with { Seasons = [.. result.Seasons, SpawnConditions.GetSeasons(place, query.Skip(2), negated)] };
                    break;

                case "WEATHER" when SpawnConditions.TryGetPlace(query, out ConditionPlace place) && SpawnConditions.TryGetSimpleWeather(query, out bool rain, out bool sun):
                    result = result with { Weather = [.. result.Weather, new WeatherCondition(place, InRain: rain != negated, InSun: sun != negated)] };
                    break;

                case "IS_PASSIVE_FESTIVAL_OPEN" when query.Length == 2:
                case "IS_PASSIVE_FESTIVAL_TODAY" when query.Length == 2:
                    result = result with { Festivals = [.. result.Festivals, new FestivalCondition(query[1], NeedsOpen: query[0].EqualsIgnoreCase("IS_PASSIVE_FESTIVAL_OPEN"), IsNegated: negated)] };
                    break;

                case "TIME" when !negated && result.Times.Length == 0 && int.TryParse(ArgUtility.Get(query, 1), out int from):
                    // the game includes the last time, and the clock moves in steps of ten minutes
                    result = result with { Times = [new TimeRange(from, int.TryParse(ArgUtility.Get(query, 2), out int to) && to < TimeRange.DayEnd ? Utility.ModifyTime(to - to % 10, 10) : TimeRange.DayEnd)] };
                    break;

                case "PLAYER_HAS_MAIL" when negated && setsFlag != null && query.Length == 3 && query[2] == setsFlag:
                    {
                        bool isUnset = SpawnConditions.IsMet(rawQuery, places);
                        result = result.With(new SourceCondition(I18n.Item_WhereToFind_Condition_Once(), IsMet: isUnset, IsPossible: isUnset, ShowAlways: true) { Query = rawKey, IsNegated = true, IsOnce = true });
                    }
                    break;

                default:
                    {
                        bool isMet = SpawnConditions.IsMet(rawQuery, places);
                        bool canChange = places is not { IsExact: true } || !SpawnConditions.IsFixed(query);
                        result = result.With(new SourceCondition(SpawnConditions.GetText(rawQuery, query, negated), IsMet: isMet, IsPossible: isMet || canChange, ShowAlways: query[0].EqualsIgnoreCase("WEATHER")) { Query = rawKey, IsNegated = negated });
                    }
                    break;
            }
        }

        return result;
    }

    /// <summary>Get the chance that every random condition is true.</summary>
    /// <param name="player">The player's values.</param>
    public double GetChance(PlayerValues player)
    {
        double total = 1;
        foreach (RandomCondition random in this.Randoms)
        {
            double chance = Math.Clamp(random.Chance + (random.AddsDailyLuck ? player.DailyLuck : 0), 0, 1);
            total *= random.IsNegated ? 1 - chance : chance;
        }
        return total;
    }

    /// <summary>Get all conditions, compared to the current date, time, and weather.</summary>
    public SourceCondition[] GetAll()
    {
        List<SourceCondition> conditions = new(this.Others);

        Season[] seasons = SpawnConditions.AllSeasons.Where(season => this.Seasons.All(p => p.Seasons.Contains(season))).ToArray();
        if (seasons.Length < SpawnConditions.AllSeasons.Length)
            conditions.Add(new SourceCondition(SpawnConditions.GetSeasonText(seasons), IsMet: seasons.Contains(Game1.season), IsPossible: seasons.Length > 0, ShowAlways: true));

        bool inRain = this.Weather.All(p => p.InRain);
        bool inSun = this.Weather.All(p => p.InSun);
        if (!inRain || !inSun)
            conditions.Add(new SourceCondition(SpawnConditions.GetWeatherText(inRain), IsMet: Game1.isRaining ? inRain : inSun, IsPossible: inRain || inSun, ShowAlways: true));

        if (this.Times.Length > 0)
            conditions.Add(new SourceCondition(SpawnConditions.GetTimeText(this.Times), IsMet: this.Times.Any(p => p.Contains(Game1.timeOfDay)), ShowAlways: true));

        foreach (FestivalCondition festival in this.Festivals)
        {
            bool isNow = festival.NeedsOpen ? Utility.IsPassiveFestivalOpen(festival.Id) : Utility.IsPassiveFestivalDay(festival.Id);
            string text = PassiveFestival.Get(festival.Id)?.GetText() ?? festival.Id;
            conditions.Add(new SourceCondition(festival.IsNegated ? I18n.ConditionOrContextTag_Negate(value: text) : text, IsMet: isNow != festival.IsNegated, ShowAlways: !festival.IsNegated));
        }

        return conditions.ToArray();
    }

    /// <summary>Get the display text for a set of seasons.</summary>
    /// <param name="seasons">The seasons to list.</param>
    public static string GetSeasonText(IEnumerable<Season> seasons)
    {
        return I18n.Item_WhereToFind_Condition_Seasons(seasons: FindPlace.JoinAlternatives(seasons.Select(p => Utility.getSeasonNameFromNumber((int)p)).ToArray()));
    }

    /// <summary>Get the display text for the weather.</summary>
    /// <param name="rain">Whether it must be raining. If false, it must not be raining.</param>
    public static string GetWeatherText(bool rain)
    {
        return rain
            ? I18n.Item_WhereToFind_Condition_Rain()
            : I18n.Item_WhereToFind_Condition_NoRain();
    }

    /// <summary>Get the display text for the weather in another region.</summary>
    /// <param name="rain">Whether it must be raining. If false, it must not be raining.</param>
    /// <param name="locationName">The display name of a location in that region.</param>
    public static string GetWeatherText(bool rain, string locationName)
    {
        return rain
            ? I18n.Item_WhereToFind_Condition_RainElsewhere(place: locationName)
            : I18n.Item_WhereToFind_Condition_NoRainElsewhere(place: locationName);
    }

    /// <summary>Get the display text for a set of times.</summary>
    /// <param name="times">The times to list.</param>
    public static string GetTimeText(IEnumerable<TimeRange> times)
    {
        return FindPlace.JoinAlternatives(times.Select(p => I18n.Generic_Range(min: CommonHelper.FormatTime(p.From), max: CommonHelper.FormatTime(p.To)).ToString()).ToArray());
    }

    /// <summary>Get a condition which is met during a special order.</summary>
    /// <param name="id">The special order's ID.</param>
    public static SourceCondition DuringSpecialOrder(string id)
    {
        return new SourceCondition(SpawnConditions.GetSpecialOrderText(key => key == id, id), IsMet: Game1.player.team.SpecialOrderActive(id));
    }

    /// <summary>Get a condition which is met during any special order which has a given rule.</summary>
    /// <param name="rule">The special order rule.</param>
    public static SourceCondition DuringSpecialOrderWithRule(string rule)
    {
        return new SourceCondition(SpawnConditions.GetSpecialOrderRuleText(rule), IsMet: Game1.player.team.SpecialOrderRuleActive(rule));
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get a copy with an extra condition.</summary>
    /// <param name="condition">The condition to add.</param>
    private SpawnConditions With(SourceCondition condition)
    {
        return this with { Others = [.. this.Others, condition] };
    }

    /// <summary>Get whether a game state query is true now.</summary>
    /// <param name="query">The query to check.</param>
    /// <param name="places">The locations where it applies, or <c>null</c> for the current location.</param>
    private static bool IsMet(string query, ConditionLocations? places)
    {
        if (places != null)
            query = Regex.Replace(query, @"\bHere\b", places.Here == places.Target ? "Target" : places.Here.NameOrUniqueName, RegexOptions.IgnoreCase); // 'Here' is where the player is now, not where they'd be when it applies

        return
            GameStateQuery.CheckConditions(query, places?.Target, Game1.player)
            || (query == "IS_ISLAND_NORTH_BRIDGE_FIXED" && Game1.MasterPlayer.hasOrWillReceiveMail("Island_UpgradeBridge")); // the game doesn't send the bridge to other players until they visit it
    }

    /// <summary>Get whether a query always has the same result in a location, e.g. because it checks the location's name.</summary>
    /// <param name="query">The parsed query.</param>
    private static bool IsFixed(string[] query)
    {
        if (query[0].EqualsIgnoreCase("ANY"))
            return query.Skip(1).All(raw => GameStateQuery.Parse(raw).All(p => p.Error is null && SpawnConditions.IsFixed(p.Query)));

        return
            query[0].StartsWithIgnoreCase("LOCATION_")
            && !query[0].EqualsIgnoreCase("LOCATION_ACCESSIBLE")
            && !query[0].EqualsIgnoreCase("LOCATION_SEASON")
            && SpawnConditions.TryGetPlace(query, out _);
    }

    /// <summary>Get the place checked by a condition, if it depends on where the entry applies.</summary>
    /// <param name="query">The parsed query, whose first argument is the location.</param>
    /// <param name="place">The place which is checked.</param>
    private static bool TryGetPlace(string[] query, out ConditionPlace place)
    {
        string? name = ArgUtility.Get(query, 1);
        place = name.EqualsIgnoreCase("Target") ? ConditionPlace.Target : ConditionPlace.Here;
        return place == ConditionPlace.Target || name.EqualsIgnoreCase("Here");
    }

    /// <summary>Get a condition for the season.</summary>
    /// <param name="place">The place whose season is checked.</param>
    /// <param name="names">The season names in the query.</param>
    /// <param name="negated">Whether it must not be one of those seasons.</param>
    private static SeasonCondition GetSeasons(ConditionPlace place, IEnumerable<string> names, bool negated)
    {
        return new SeasonCondition(place, SpawnConditions.AllSeasons.Where(season => names.Any(name => name.EqualsIgnoreCase(season.ToString())) != negated).ToArray());
    }

    /// <summary>Get whether a weather query only depends on whether it's raining.</summary>
    /// <param name="query">The parsed query.</param>
    /// <param name="rain">Whether the query is true when it's raining.</param>
    /// <param name="sun">Whether the query is true when it isn't raining.</param>
    private static bool TryGetSimpleWeather(string[] query, out bool rain, out bool sun)
    {
        string[] names = query.Skip(2).ToArray();
        bool HasAll(params string[] weathers) => weathers.All(weather => names.Any(weather.EqualsIgnoreCase));

        bool allRain = HasAll(Game1.weather_rain, Game1.weather_lightning); // data often leaves out the rare green rain
        bool allSun = HasAll(Game1.weather_sunny, Game1.weather_debris, Game1.weather_snow);

        (rain, sun) = (allRain, allSun);
        return
            (allRain || allSun)
            && names.All(name => SpawnConditions.RainWeathers.Any(name.EqualsIgnoreCase) ? allRain : allSun);
    }

    /// <summary>Get the display text for a game state query.</summary>
    /// <param name="rawQuery">The raw query.</param>
    /// <param name="query">The parsed query.</param>
    /// <param name="negated">Whether the query must be false.</param>
    private static string GetText(string rawQuery, string[] query, bool negated)
    {
        if (negated)
        {
            switch (query[0].ToUpperInvariant())
            {
                case "IS_FESTIVAL_DAY" when query.Length == 1:
                    return I18n.Item_WhereToFind_Condition_NotFestivalDay();

                case "PLAYER_HAS_ITEM" when query.Length == 3 && query[1].EqualsIgnoreCase("Current") && ItemRegistry.GetData(query[2]) is { } item:
                    return I18n.Item_WhereToFind_Condition_WithoutItem(name: item.DisplayName);

                case "PLAYER_HAS_MAIL" when query.Length == 3 && query[2] == "henchmanGone":
                    return I18n.Item_WhereToFind_Condition_BeforeHenchmanLeaves(mayonnaise: ItemRegistry.GetDataOrErrorItem("(O)308").DisplayName);

                case "PLAYER_SPECIAL_ORDER_RULE_ACTIVE" when query.Length == 3:
                    return I18n.Item_WhereToFind_Condition_NotSpecialOrder(name: SpawnConditions.GetSpecialOrderRuleNames(query[2]));
            }
        }
        else
        {
            switch (query[0].ToUpperInvariant())
            {
                case "IS_ISLAND_NORTH_BRIDGE_FIXED":
                    return I18n.Item_WhereToFind_Condition_DigSiteBridgeRepaired();

                case "PLAYER_HAS_MAIL" when query.Length == 3 && query[2] == "cursed_doll":
                    return I18n.Item_WhereToFind_Condition_SecretChannelWatched(season: Utility.getSeasonNameFromNumber((int)Season.Fall));

                case "PLAYER_HAS_MAIL" when query.Length == 3 && query[2] == "islandNorthCaveOpened":
                    return I18n.Item_WhereToFind_Condition_SnailFreed();

                case "PLAYER_STAT" when query.Length == 4 && query[2].EqualsIgnoreCase("GeodesCracked"):
                    return I18n.Item_WhereToFind_Condition_GeodesOpened(count: query[3]);

                case "WEATHER":
                    return I18n.Item_WhereToFind_Condition_Weather(weathers: FindPlace.JoinAlternatives(query.Skip(2).ToArray()));

                case "PLAYER_SPECIAL_ORDER_ACTIVE" when query.Length == 3:
                    return SpawnConditions.GetSpecialOrderText(key => key == query[2], query[2]);

                case "PLAYER_SPECIAL_ORDER_RULE_ACTIVE" when query.Length == 3:
                    return SpawnConditions.GetSpecialOrderRuleText(query[2]);
            }
        }

        return HumanReadableConditionParser.Format(rawQuery);
    }

    /// <summary>Get the display text for a condition which needs a special order with a given rule.</summary>
    /// <param name="rule">The special order rule.</param>
    private static string GetSpecialOrderRuleText(string rule)
    {
        return I18n.Item_WhereToFind_Condition_SpecialOrder(name: SpawnConditions.GetSpecialOrderRuleNames(rule));
    }

    /// <summary>Get the display names of the special orders with a given rule.</summary>
    /// <param name="rule">The special order rule.</param>
    private static string GetSpecialOrderRuleNames(string rule)
    {
        Dictionary<string, SpecialOrderData> orders = DataLoader.SpecialOrders(Game1.content);
        return SpawnConditions.GetSpecialOrderNames(key => orders[key].SpecialRule?.Split(',').Any(p => p.Trim() == rule) == true, rule);
    }

    /// <summary>Get the display text for a condition which needs a special order.</summary>
    /// <param name="matches">Get whether a special order ID meets the condition.</param>
    /// <param name="defaultName">The name to use if no order matches.</param>
    private static string GetSpecialOrderText(Func<string, bool> matches, string defaultName)
    {
        return I18n.Item_WhereToFind_Condition_SpecialOrder(name: SpawnConditions.GetSpecialOrderNames(matches, defaultName));
    }

    /// <summary>Get the display names of matching special orders.</summary>
    /// <param name="matches">Get whether to include a special order ID.</param>
    /// <param name="defaultName">The name to use if no order matches.</param>
    private static string GetSpecialOrderNames(Func<string, bool> matches, string defaultName)
    {
        string[] names = DataLoader.SpecialOrders(Game1.content)
            .Where(p => matches(p.Key))
            .Select(p => SpecialOrder.MakeLocalizationReplacements(p.Value.Name))
            .Distinct()
            .DefaultIfEmpty(defaultName)
            .Select(name => $"\"{name}\"")
            .ToArray();
        return FindPlace.JoinAlternatives(names);
    }
}
