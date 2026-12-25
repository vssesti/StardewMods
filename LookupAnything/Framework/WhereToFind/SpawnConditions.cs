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

/// <summary>The conditions for a spawn entry in the game data, split into the parts which affect how its odds are shown.</summary>
/// <param name="Chance">The chance that random conditions are true.</param>
/// <param name="Seasons">The seasons in which the entry is available.</param>
/// <param name="InRain">Whether the entry is available when it's raining.</param>
/// <param name="InSun">Whether the entry is available when it isn't raining.</param>
/// <param name="Times">The times when the entry is available, or empty for any time.</param>
/// <param name="Others">Any other conditions.</param>
internal record SpawnConditions(double Chance, Season[] Seasons, bool InRain, bool InSun, TimeRange[] Times, SourceCondition[] Others)
{
    /*********
    ** Fields
    *********/
    /// <summary>The seasons in order.</summary>
    public static readonly Season[] AllSeasons = [Season.Spring, Season.Summer, Season.Fall, Season.Winter];

    /// <summary>The weather IDs which count as rain.</summary>
    private static readonly string[] RainWeathers = [Game1.weather_rain, Game1.weather_lightning, Game1.weather_green_rain];


    /*********
    ** Public methods
    *********/
    /// <summary>Read a game state query.</summary>
    /// <param name="condition">The game state query to read.</param>
    /// <param name="setsFlag">The mail flag set by the entry, if any. An entry which needs this flag to be unset can only happen once.</param>
    /// <param name="ignoreKeys">The query names to ignore.</param>
    /// <param name="location">The location where the entry applies, or <c>null</c> for the current location.</param>
    /// <exception cref="FormatException">The query is invalid.</exception>
    public static SpawnConditions Read(string? condition, string? setsFlag = null, ISet<string>? ignoreKeys = null, GameLocation? location = null)
    {
        SpawnConditions result = new(1, SpawnConditions.AllSeasons, true, true, [], []);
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

            switch (query[0].ToUpperInvariant())
            {
                case "RANDOM" when double.TryParse(ArgUtility.Get(query, 1), NumberStyles.Float, CultureInfo.InvariantCulture, out double chance):
                    if (query.Skip(2).Any(option => option.EqualsIgnoreCase("@addDailyLuck")))
                        chance += Game1.player.DailyLuck;
                    chance = Math.Clamp(chance, 0, 1);
                    result = result with { Chance = result.Chance * (negated ? 1 - chance : chance) };
                    break;

                case "SEASON":
                case "LOCATION_SEASON":
                    {
                        string[] names = query.Skip(query[0].EqualsIgnoreCase("SEASON") ? 1 : 2).ToArray();
                        result = result with { Seasons = result.Seasons.Where(season => names.Any(name => name.EqualsIgnoreCase(season.ToString())) != negated).ToArray() };
                    }
                    break;

                case "WEATHER" when SpawnConditions.TryGetSimpleWeather(query, out bool rain, out bool sun):
                    result = result with { InRain = result.InRain && rain != negated, InSun = result.InSun && sun != negated };
                    break;

                case "TIME" when !negated && result.Times.Length == 0 && int.TryParse(ArgUtility.Get(query, 1), out int from):
                    // the game includes the last time, and the clock moves in steps of ten minutes
                    result = result with { Times = [new TimeRange(from, int.TryParse(ArgUtility.Get(query, 2), out int to) && to < TimeRange.DayEnd ? Utility.ModifyTime(to - to % 10, 10) : TimeRange.DayEnd)] };
                    break;

                case "PLAYER_HAS_MAIL" when negated && setsFlag != null && query.Length == 3 && query[2] == setsFlag:
                    {
                        bool isUnset = SpawnConditions.IsMet(rawQueries[i], location);
                        result = result.With(new SourceCondition(I18n.Item_WhereToFind_Condition_Once(), IsMet: isUnset, IsPossible: isUnset, ShowAlways: true));
                    }
                    break;

                default:
                    result = result.With(new SourceCondition(SpawnConditions.GetText(rawQueries[i], query, negated), IsMet: SpawnConditions.IsMet(rawQueries[i], location), ShowAlways: query[0].EqualsIgnoreCase("WEATHER")));
                    break;
            }
        }

        return result;
    }

    /// <summary>Get all conditions, compared to the current date, time, and weather.</summary>
    public SourceCondition[] GetAll()
    {
        List<SourceCondition> conditions = new(this.Others);

        if (this.Seasons.Length < SpawnConditions.AllSeasons.Length)
            conditions.Add(new SourceCondition(SpawnConditions.GetSeasonText(this.Seasons), IsMet: this.Seasons.Contains(Game1.season), IsPossible: this.Seasons.Length > 0, ShowAlways: true));
        if (!this.InRain || !this.InSun)
            conditions.Add(new SourceCondition(SpawnConditions.GetWeatherText(this.InRain), IsMet: Game1.isRaining ? this.InRain : this.InSun, IsPossible: this.InRain || this.InSun, ShowAlways: true));
        if (this.Times.Length > 0)
            conditions.Add(new SourceCondition(SpawnConditions.GetTimeText(this.Times), IsMet: this.Times.Any(p => p.Contains(Game1.timeOfDay)), ShowAlways: true));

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
    /// <param name="location">The location where it applies, or <c>null</c> for the current location.</param>
    private static bool IsMet(string query, GameLocation? location)
    {
        if (location != null)
            query = Regex.Replace(query, @"\bHere\b", "Target", RegexOptions.IgnoreCase); // 'Here' is where the player is now, not where they'd be when it applies

        return GameStateQuery.CheckConditions(query, location, Game1.player);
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
            ArgUtility.Get(query, 1)?.ToUpperInvariant() is "HERE" or "TARGET"
            && (allRain || allSun)
            && names.All(name => SpawnConditions.RainWeathers.Any(name.EqualsIgnoreCase) ? allRain : allSun);
    }

    /// <summary>Get the display text for a game state query.</summary>
    /// <param name="rawQuery">The raw query.</param>
    /// <param name="query">The parsed query.</param>
    /// <param name="negated">Whether the query must be false.</param>
    private static string GetText(string rawQuery, string[] query, bool negated)
    {
        if (!negated)
        {
            switch (query[0].ToUpperInvariant())
            {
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
        Dictionary<string, SpecialOrderData> orders = DataLoader.SpecialOrders(Game1.content);
        return SpawnConditions.GetSpecialOrderText(key => orders[key].SpecialRule?.Split(',').Any(p => p.Trim() == rule) == true, rule);
    }

    /// <summary>Get the display text for a condition which needs a special order.</summary>
    /// <param name="matches">Get whether a special order ID meets the condition.</param>
    /// <param name="defaultName">The name to use if no order matches.</param>
    private static string GetSpecialOrderText(Func<string, bool> matches, string defaultName)
    {
        string[] names = DataLoader.SpecialOrders(Game1.content)
            .Where(p => matches(p.Key))
            .Select(p => SpecialOrder.MakeLocalizationReplacements(p.Value.Name))
            .Distinct()
            .DefaultIfEmpty(defaultName)
            .Select(name => $"\"{name}\"")
            .ToArray();
        return I18n.Item_WhereToFind_Condition_SpecialOrder(name: FindPlace.JoinAlternatives(names));
    }
}
