using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Extensions;
using StardewValley.GameData;
using StardewValley.GameData.Locations;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>The date, time, and weather for which to calculate fishing odds.</summary>
/// <param name="Season">The calendar season. A location can have its own season instead.</param>
/// <param name="IsRaining">Whether it's raining where the player is fishing.</param>
/// <param name="Time">The time of day.</param>
/// <param name="Festivals">The IDs of the passive festivals on this day.</param>
/// <param name="IsRainingElsewhere">Whether it's raining in the other region from which fish are borrowed, if any.</param>
internal record FishingMoment(Season Season, bool IsRaining, int Time, string[] Festivals, bool IsRainingElsewhere = false);

/// <summary>The tiles which decide what the player can catch.</summary>
/// <param name="Location">The location where the player is fishing.</param>
/// <param name="Bobber">The bobber's tile, or <c>null</c> if it isn't known.</param>
/// <param name="Player">The player's tile, or <c>null</c> for any tile where no special entry applies.</param>
internal record FishingTile(GameLocation Location, Vector2? Bobber, Point? Player);

/// <summary>One way to catch an item.</summary>
/// <param name="Spawn">The entry in the data of the location where the player is fishing.</param>
/// <param name="IsShared">Whether that entry is shared by every location.</param>
/// <param name="IsKnown">Whether the odds can be calculated.</param>
/// <param name="IsBossFish">Whether this is a legendary fish.</param>
/// <param name="IsSpent">Whether the player already caught it as often as they can.</param>
/// <param name="RequireMagicBait">Whether this needs Magic Bait.</param>
/// <param name="MinFishingLevel">The minimum fishing level.</param>
/// <param name="MaxDepth">The maximum distance from land.</param>
/// <param name="Festivals">The IDs of the passive festivals which this needs.</param>
/// <param name="Conditions">Any other conditions, except the season, weather, and time.</param>
/// <param name="MagicBaitConditions">The same as <paramref name="Conditions"/> for Magic Bait, which ignores some of them.</param>
internal record CatchWay(SpawnFishData Spawn, bool IsShared, bool IsKnown, bool IsBossFish, bool IsSpent, bool RequireMagicBait, int MinFishingLevel, int MaxDepth, string[] Festivals, SourceCondition[] Conditions, SourceCondition[] MagicBaitConditions)
{
    /// <summary>Whether this is available now or can still become available.</summary>
    public bool IsPossible => !this.IsSpent && this.MagicBaitConditions.All(p => p.IsMet || p.IsPossible);

    /// <summary>Get the conditions which apply to a fishing setup.</summary>
    /// <param name="setup">The fishing setup.</param>
    public SourceCondition[] GetConditions(FishingSetup setup)
    {
        return setup.HasMagicBait
            ? this.MagicBaitConditions
            : this.Conditions;
    }

    /// <summary>Get whether this can catch the item with a fishing setup at some time.</summary>
    /// <param name="setup">The fishing setup.</param>
    public bool AllowsSetup(FishingSetup setup)
    {
        return setup.FishingLevel >= this.MinFishingLevel && setup.Depth <= this.MaxDepth && (setup.HasMagicBait || !this.RequireMagicBait);
    }
}

/// <summary>Everything which can be caught on one tile based on <c>Data/Locations</c>.</summary>
/// <remarks>Derived from <see cref="GameLocation.GetFishFromLocationData(string, Vector2, int, Farmer, bool, bool, GameLocation)"/>.</remarks>
internal class LocationCatches
{
    /*********
    ** Fields
    *********/
    /// <summary>The item query which borrows the fish from another location.</summary>
    private const string BorrowQuery = "LOCATION_FISH";

    /// <summary>The entries which apply on this tile.</summary>
    private readonly Entry[] Entries;

    /// <summary>The cached result for <see cref="GetItemIds"/>.</summary>
    private string[]? ItemIds;

    /// <summary>The last setup for which the thresholds were calculated, and the thresholds.</summary>
    private (FishingSetup Setup, double[] Values)? LastThresholds;

    /// <summary>The odds which were already calculated, by the bait's target, number of tries, and the chance for each entry.</summary>
    private readonly Dictionary<(string?, int), Dictionary<double[], Distribution>> Cache = [];


    /*********
    ** Public methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="locationId">The location's ID in the data.</param>
    /// <param name="location">The location which has the entries, or <c>null</c> if it isn't loaded.</param>
    /// <param name="tile">Where the player is fishing.</param>
    /// <param name="reader">Reads sources, and skips the ones which can't be read.</param>
    public LocationCatches(string locationId, GameLocation? location, FishingTile tile, SourceReader reader)
        : this(locationId, location, tile, reader, inheritedIds: []) { }

    /// <summary>Get the entries which can apply in a location, including those which only apply in part of it.</summary>
    /// <param name="locationId">The location's ID in the data.</param>
    /// <param name="location">The location, or <c>null</c> if it isn't loaded.</param>
    /// <param name="isBorrowed">Whether to only include entries which another location can borrow.</param>
    public static IEnumerable<(SpawnFishData Spawn, bool IsShared)> GetSpawns(string locationId, GameLocation? location, bool isBorrowed)
    {
        List<SpawnFishData> shared = Game1.locationData.TryGetValue("Default", out LocationData? sharedData) ? sharedData.Fish ?? [] : [];
        List<SpawnFishData> own = (location?.GetData() ?? GameLocation.GetData(locationId))?.Fish ?? [];

        return shared
            .Select(spawn => (spawn, true))
            .Concat(own.Select(spawn => (spawn, false)))
            .Where(p => p.spawn != null && (p.spawn.CanBeInherited || !isBorrowed));
    }

    /// <summary>Get the location from which an item query borrows fish.</summary>
    /// <param name="query">The item ID or query.</param>
    /// <param name="arguments">The query arguments, starting with the location ID.</param>
    public static bool TryGetBorrowed(string? query, out string[] arguments)
    {
        arguments = [];
        if (query is null || !query.StartsWithIgnoreCase(LocationCatches.BorrowQuery + " "))
            return false;

        arguments = ArgUtility.SplitBySpace(query)[1..];
        return arguments.Length == 4 ? true : throw new FormatException($"Invalid item query '{query}': expected a location ID, X position, Y position, and depth.");
    }

    /// <summary>Get whether a limit in the data only allows part of a location.</summary>
    /// <param name="area">The allowed tile area, if any.</param>
    /// <param name="location">The location which contains the tiles.</param>
    public static bool IsSpot(Rectangle? area, GameLocation location)
    {
        return area.HasValue && location.map?.Layers[0] is { } layer && !area.Value.Contains(new Rectangle(0, 0, layer.LayerWidth, layer.LayerHeight));
    }

    /// <summary>Get the ways to catch an item, starting with those which the game tries first.</summary>
    /// <param name="itemId">The qualified item ID.</param>
    /// <param name="player">The player's values.</param>
    public IEnumerable<CatchWay> GetWays(string itemId, PlayerValues player)
    {
        return this.Entries
            .SelectMany(entry => entry.GetWays(itemId, player))
            .OrderBy(p => p.Spawn.Precedence);
    }

    /// <summary>Get the qualified IDs of the items which can be caught now or later.</summary>
    public string[] GetItemIds()
    {
        return this.ItemIds ??= this.Entries.SelectMany(entry => entry.GetItemIds()).Distinct().ToArray();
    }

    /// <summary>Get the times when the odds can change.</summary>
    public IEnumerable<int> GetTimes()
    {
        return this.Entries.SelectMany(entry => entry.GetTimes()).Distinct();
    }

    /// <summary>Get whether the calendar season can affect the odds, even if the location where the player is fishing has a fixed season.</summary>
    public bool UsesCalendarSeason()
    {
        return this.Entries.Any(entry => entry.UsesCalendarSeason());
    }

    /// <summary>Get the region with its own weather from which fish are borrowed, if its weather matters.</summary>
    public LocationClimate? GetOtherRegion()
    {
        return this.Entries.Select(entry => entry.GetOtherRegion()).FirstOrDefault(p => p != null);
    }

    /// <summary>Add a value which identifies the entries that are available at a moment. The odds are the same for every moment with the same value.</summary>
    /// <param name="moment">The date, time, and weather.</param>
    /// <param name="itemId">The qualified ID of the item to find.</param>
    /// <param name="key">The value to extend. This uses <c>1</c> or <c>0</c> for something which competes with the item and is available or not, and letters for anything else.</param>
    public void AddMomentKey(FishingMoment moment, string itemId, StringBuilder key)
    {
        foreach (Entry entry in this.Entries)
            entry.AddMomentKey(moment, itemId, key);
    }

    /// <summary>Get whether <see cref="GetExtremes"/> can be used for an item.</summary>
    /// <param name="setup">The fishing setup.</param>
    /// <param name="itemId">The qualified ID of the item to find.</param>
    /// <remarks>
    ///   There are two cases where fewer other catches can lower the odds for an item:
    ///   <list type="bullet">
    ///     <item>With bait for another fish, the game skips the first two catches which aren't that fish and gives the third one. The item can then be one of those skipped.</item>
    ///     <item>If fish are borrowed from another location, something else can be caught there instead, and it can have fewer requirements in this location.</item>
    ///   </list>
    /// </remarks>
    public bool CanUseExtremes(FishingSetup setup, string itemId)
    {
        return (setup.Rod.TargetId is null || setup.Rod.TargetId == itemId) && !this.Entries.Any(entry => entry.IsBorrowing);
    }

    /// <summary>Get the moments which can have the highest or lowest odds for an item, given one moment for each value from <see cref="AddMomentKey"/>. This is only valid if <see cref="CanUseExtremes"/> is true.</summary>
    /// <param name="moments">The moments and their values.</param>
    /// <remarks>The odds for an item can't get lower if fewer other catches compete with it. So if everything that competes at one moment also does at another one, and nothing else is different, the first one is at least as good.</remarks>
    public static FishingMoment[] GetExtremes((FishingMoment Moment, string Key)[] moments)
    {
        return moments
            .Where(p => !moments.Any(other => HasFewer(other.Key, p.Key)) || !moments.Any(other => HasFewer(p.Key, other.Key)))
            .Select(p => p.Moment)
            .ToArray();

        static bool HasFewer(string key, string than)
        {
            bool isFewer = false;
            for (int i = 0; i < key.Length; i++)
            {
                if (key[i] == than[i])
                    continue;
                if (key[i] != '0' || than[i] != '1')
                    return false;
                isFewer = true;
            }
            return isFewer;
        }
    }

    /// <summary>Get the chance to catch each item. If the chances add up to less than one, the game doesn't find any match in the remaining cases.</summary>
    /// <param name="setup">The fishing setup.</param>
    /// <param name="moment">The date, time, and weather.</param>
    /// <param name="assume">Whether to assume that other conditions are true or false, instead of checking them now.</param>
    /// <param name="onlyFor">The qualified ID of the only item for which to get the odds, or <c>null</c> for all items.</param>
    /// <returns>Returns the odds, or <c>null</c> if the game never tries the item in <paramref name="onlyFor"/>.</returns>
    public IReadOnlyDictionary<string, double>? GetOdds(FishingSetup setup, FishingMoment moment, IReadOnlyDictionary<string, bool>? assume, string? onlyFor = null)
    {
        double[] thresholds = this.GetThresholds(setup, moment, assume);
        if (thresholds.Length == 1)
            return this.GetOdds(setup, moment, assume, onlyFor, seed: 0.5, new EntryCatch?[this.Entries.Length])?.Odds;

        // Entries can use a random number based on the number of fish caught. That number is the same for every entry in one cast, so handle each possible outcome separately.
        Dictionary<string, double>? odds = null;
        double previous = 0;
        EntryCatch?[] reuse = new EntryCatch?[this.Entries.Length];
        foreach (double threshold in thresholds)
        {
            if (this.GetOdds(setup, moment, assume, onlyFor, seed: (previous + threshold) / 2, reuse) is { } part)
            {
                odds ??= [];
                foreach ((string id, double chance) in part.Odds)
                    odds[id] = odds.GetValueOrDefault(id) + chance * (threshold - previous);
            }
            previous = threshold;
        }
        return odds;
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="locationId">The location's ID in the data.</param>
    /// <param name="location">The location which has the entries, or <c>null</c> if it isn't loaded.</param>
    /// <param name="tile">Where the player is fishing.</param>
    /// <param name="reader">Reads sources, and skips the ones which can't be read.</param>
    /// <param name="inheritedIds">The IDs of the locations from which entries are being borrowed, ending with this one. This is empty for the location where the player is fishing.</param>
    private LocationCatches(string locationId, GameLocation? location, FishingTile tile, SourceReader reader, string[] inheritedIds)
    {
        LocationClimate here = LocationClimate.Get(tile.Location);
        LocationClimate target = location is null || location == tile.Location ? here : LocationClimate.Get(location);

        string? areaId = null;
        location?.TryGetFishAreaForTile(tile.Bobber ?? new Vector2(-1), out areaId, out _);

        this.Entries = LocationCatches.GetSpawns(locationId, location, isBorrowed: inheritedIds.Length > 0)
            .Where(p => LocationCatches.IsHere(p.Spawn, tile, areaId))
            .Select(p => reader.TryRead(
                $"fish '{p.Spawn.Id}' in location '{(p.IsShared ? "Default" : locationId)}'",
                () => new Entry(p.Spawn, p.IsShared, here, target, tile, isOutsideMainArea: tile.Bobber is null && LocationCatches.IsLimited(p.Spawn, areaId), id => LocationCatches.GetBorrowed(id, tile, reader, inheritedIds))
            ))
            .Where(p => p != null)
            .ToArray()!;
    }

    /// <summary>Get whether an entry applies on a tile.</summary>
    /// <param name="spawn">The entry to check.</param>
    /// <param name="tile">Where the player is fishing.</param>
    /// <param name="areaId">The fishing area which contains the tile.</param>
    private static bool IsHere(SpawnFishData spawn, FishingTile tile, string? areaId)
    {
        if (tile.Bobber is not { } bobber)
            return true;

        return
            (spawn.FishAreaId is null || spawn.FishAreaId == areaId)
            && (spawn.BobberPosition is not { } bobberArea || bobberArea.Contains((int)bobber.X, (int)bobber.Y))
            && (spawn.PlayerPosition is not { } playerArea || (tile.Player.HasValue ? playerArea.Contains(tile.Player.Value) : !LocationCatches.IsSpot(playerArea, tile.Location)));
    }

    /// <summary>Get whether an entry only applies in part of a location.</summary>
    /// <param name="spawn">The entry to check.</param>
    /// <param name="mainAreaId">The main fishing area.</param>
    private static bool IsLimited(SpawnFishData spawn, string? mainAreaId)
    {
        return (spawn.FishAreaId != null && spawn.FishAreaId != mainAreaId) || spawn.PlayerPosition.HasValue || spawn.BobberPosition.HasValue;
    }

    /// <summary>Get the values of the shared random number up to which the same entries are tried.</summary>
    /// <param name="setup">The fishing setup.</param>
    /// <param name="moment">The date, time, and weather.</param>
    /// <param name="assume">Whether to assume that other conditions are true or false.</param>
    private double[] GetThresholds(FishingSetup setup, FishingMoment moment, IReadOnlyDictionary<string, bool>? assume)
    {
        if (this.LastThresholds?.Setup != (object)setup || this.Entries.Any(p => p.HasSeededModifiers()))
        {
            double[] values = this.Entries
                .SelectMany(entry => entry.GetSeededChances(setup, moment, assume))
                .Append(1)
                .Where(p => p is > 0 and <= 1)
                .Distinct()
                .OrderBy(p => p)
                .ToArray();
            this.LastThresholds = (setup, values);
        }
        return this.LastThresholds.Value.Values;
    }

    /// <summary>Get the entries which an item query borrows from another location, if any.</summary>
    /// <param name="query">The item ID or query.</param>
    /// <param name="tile">Where the player is fishing.</param>
    /// <param name="reader">Reads sources, and skips the ones which can't be read.</param>
    /// <param name="inheritedIds">The IDs of the locations from which entries are being borrowed.</param>
    /// <exception cref="FormatException">The query is invalid.</exception>
    private static Borrowed? GetBorrowed(string? query, FishingTile tile, SourceReader reader, string[] inheritedIds)
    {
        if (!LocationCatches.TryGetBorrowed(query, out string[] arguments))
            return null;

        if (inheritedIds.Contains(arguments[0]))
            throw new FormatException($"Item query '{query}' borrows from a location which borrows from this one.");

        Vector2 bobber = tile.Bobber ?? Vector2.Zero;
        int x = GetNumber(arguments[1], "BOBBER_X", (int)bobber.X);
        int y = GetNumber(arguments[2], "BOBBER_Y", (int)bobber.Y);
        int depth = GetNumber(arguments[3], "WATER_DEPTH", -1);

        return new Borrowed(
            new LocationCatches(arguments[0], Game1.getLocationFromName(arguments[0]), tile with { Bobber = new Vector2(x, y) }, reader, [.. inheritedIds, arguments[0]]),
            Depth: depth >= 0 ? depth : null
        );

        int GetNumber(string raw, string token, int tokenValue)
        {
            if (raw == token)
                return tokenValue;
            return int.TryParse(raw, out int value)
                ? value
                : throw new FormatException($"Invalid item query '{query}': can't read '{raw}' as a number.");
        }
    }

    /// <summary>Get the chance to catch each item for one value of the shared random number.</summary>
    /// <param name="setup">The fishing setup.</param>
    /// <param name="moment">The date, time, and weather.</param>
    /// <param name="assume">Whether to assume that other conditions are true or false.</param>
    /// <param name="onlyFor">The qualified ID of the only item for which to get the odds, or <c>null</c> for all items.</param>
    /// <param name="seed">The random number which is the same for every entry in one cast.</param>
    /// <param name="reuse">The results for each entry which doesn't use that random number, if they're already known.</param>
    private Distribution? GetOdds(FishingSetup setup, FishingMoment moment, IReadOnlyDictionary<string, bool>? assume, string? onlyFor, double seed, EntryCatch?[] reuse)
    {
        List<CatchEntry> entries = new(this.Entries.Length);
        List<double> key = new(this.Entries.Length * 2);
        bool isTried = onlyFor is null;
        for (int i = 0; i < this.Entries.Length; i++)
        {
            Entry entry = this.Entries[i];
            EntryCatch result = reuse[i] ?? entry.GetCatch(setup, moment, assume, seed);
            if (!entry.UsesSeed)
                reuse[i] = result;

            key.AddRange(result.Key);
            if (result.Items != null)
            {
                entries.Add(new CatchEntry(entry.Spawn.Precedence, result.Items));
                if (!isTried)
                    isTried = Array.Exists(result.Items, p => p.Id == onlyFor && p.Chance > 0);
            }
        }
        if (!isTried)
            return null;

        if (!this.Cache.TryGetValue((setup.Rod.TargetId, setup.Tries), out Dictionary<double[], Distribution>? cache))
            this.Cache[(setup.Rod.TargetId, setup.Tries)] = cache = new(new NumbersComparer());
        double[] cacheKey = key.ToArray();
        if (!cache.TryGetValue(cacheKey, out Distribution? odds))
            cache[cacheKey] = odds = new Distribution(CatchOdds.Calculate(entries, setup.Rod.TargetId, setup.Tries));
        return odds;
    }


    /*********
    ** Private types
    *********/
    /// <summary>The entries borrowed from another location.</summary>
    /// <param name="Catches">The borrowed entries.</param>
    /// <param name="Depth">The distance from land to use, or <c>null</c> for the real one.</param>
    private record Borrowed(LocationCatches Catches, int? Depth)
    {
        /// <summary>Get the setup to use for the borrowed entries.</summary>
        /// <param name="setup">The player's setup.</param>
        public FishingSetup GetSetup(FishingSetup setup)
        {
            return this.Depth.HasValue
                ? setup with { Depth = this.Depth.Value }
                : setup;
        }
    }

    /// <summary>What an entry catches if the game tries it.</summary>
    /// <param name="Items">The chance to catch each item, or <c>null</c> if it never catches anything.</param>
    /// <param name="Key">Numbers which identify this result, compared to other results for the same entry.</param>
    private record EntryCatch((string Id, double Chance)[]? Items, List<double> Key);

    /// <summary>The chance to catch each item.</summary>
    /// <param name="odds">The chance for each qualified item ID.</param>
    private class Distribution(Dictionary<string, double> odds)
    {
        /// <summary>The ID for the next distribution.</summary>
        private static int NextId;

        /// <summary>A number which identifies this distribution.</summary>
        public int Id { get; } = Distribution.NextId++;

        /// <summary>The chance for each qualified item ID.</summary>
        public Dictionary<string, double> Odds { get; } = odds;
    }

    /// <summary>Compares lists of numbers by their values.</summary>
    private class NumbersComparer : IEqualityComparer<double[]>
    {
        public bool Equals(double[]? x, double[]? y)
        {
            return x.AsSpan().SequenceEqual(y);
        }

        public int GetHashCode(double[] numbers)
        {
            HashCode hash = new();
            foreach (double number in numbers)
                hash.Add(number);
            return hash.ToHashCode();
        }
    }

    /// <summary>An entry in the location data.</summary>
    private class Entry
    {
        /*********
        ** Fields
        *********/
        /// <summary>Whether the entry is shared by every location.</summary>
        private readonly bool IsShared;

        /// <summary>The season and weather in the location where the player is fishing.</summary>
        private readonly LocationClimate HereClimate;

        /// <summary>The season and weather in the location which has the entry.</summary>
        private readonly LocationClimate TargetClimate;

        /// <summary>The items which can be caught, with their requirements in <c>Data/Fish</c> if any.</summary>
        private readonly (SpawnItem Item, double Share, FishRequirements? Requirements)[] Items;

        /// <summary>The entries borrowed from other locations.</summary>
        private readonly Borrowed[] BorrowedItems;

        /// <summary>The share of the entry's catches for each item ID or query.</summary>
        private readonly double ShareById;

        /// <summary>The conditions for any bait except Magic Bait.</summary>
        private readonly SpawnConditions Conditions;

        /// <summary>The conditions for Magic Bait.</summary>
        private readonly SpawnConditions MagicBaitConditions;

        /// <summary>The changes to the chance, and when they apply.</summary>
        private readonly (QuantityModifier Modifier, SpawnConditions Conditions)[] Modifiers;

        /// <summary>The requirements in <c>Data/Fish</c> for borrowed items.</summary>
        private readonly Dictionary<string, FishRequirements?> BorrowedRequirements = [];

        /// <summary>The last item for which a moment was identified, and whether this can catch it.</summary>
        private (string ItemId, bool CanCatch)? LastCanCatch;

        /// <summary>The last setup for which the chance was calculated, and the chance.</summary>
        private (FishingSetup Setup, double Chance)? LastChance;


        /*********
        ** Accessors
        *********/
        /// <summary>The raw data.</summary>
        public SpawnFishData Spawn { get; }

        /// <summary>Whether this uses the random number that is the same for every entry in one cast.</summary>
        public bool UsesSeed { get; }

        /// <summary>Whether this borrows fish from another location.</summary>
        public bool IsBorrowing => this.BorrowedItems.Length > 0;


        /*********
        ** Public methods
        *********/
        /// <summary>Construct an instance.</summary>
        /// <param name="spawn">The raw data.</param>
        /// <param name="isShared">Whether the entry is shared by every location.</param>
        /// <param name="here">The season and weather in the location where the player is fishing.</param>
        /// <param name="target">The season and weather in the location which has the entry.</param>
        /// <param name="tile">Where the player is fishing.</param>
        /// <param name="isOutsideMainArea">Whether the entry only applies in another part of the location than its main fishing area.</param>
        /// <param name="getBorrowed">Get the entries which an item query borrows from another location, if any.</param>
        /// <exception cref="FormatException">The data is invalid.</exception>
        public Entry(SpawnFishData spawn, bool isShared, LocationClimate here, LocationClimate target, FishingTile tile, bool isOutsideMainArea, Func<string?, Borrowed?> getBorrowed)
        {
            this.Spawn = spawn;
            this.IsShared = isShared;
            this.HereClimate = here;
            this.TargetClimate = target;

            // conditions
            ConditionLocations places = new(tile.Location, target.Location, IsExact: tile.Bobber.HasValue);
            this.Conditions = SpawnConditions.Read(spawn.Condition, spawn.SetFlagOnCatch, places: places);
            this.MagicBaitConditions = spawn.Condition != null
                ? SpawnConditions.Read(spawn.Condition, spawn.SetFlagOnCatch, GameStateQuery.MagicBaitIgnoreQueryKeys, places)
                : this.Conditions;
            if (isOutsideMainArea)
            {
                SourceCondition condition = new("", IsMet: false) { Query = $"other area {spawn.Id}", IsPlace = true };
                this.Conditions = this.Conditions with { Others = [.. this.Conditions.Others, condition] };
                this.MagicBaitConditions = this.MagicBaitConditions with { Others = [.. this.MagicBaitConditions.Others, condition] };
            }

            // items
            string?[] ids = SpawnItems.GetIds(spawn);
            this.ShareById = 1d / ids.Length;
            List<Borrowed> borrowed = [];
            List<(SpawnItem, double, FishRequirements?)> items = [];
            foreach (string? id in ids)
            {
                if (spawn.PerItemCondition is null && getBorrowed(id) is { } from)
                    borrowed.Add(from);
                else
                {
                    SpawnItem[] found = SpawnItems.GetItems(Entry.FormatQuery(id, tile.Bobber ?? Vector2.Zero), spawn.PerItemCondition, target.Location);
                    items.AddRange(found.Select(item => (item, (item.Share ?? 1d / found.Length) * this.ShareById, this.ReadRequirements(item.ItemId))));
                }
            }
            this.BorrowedItems = borrowed.ToArray();
            this.Items = items.ToArray();

            this.UsesSeed = spawn.UseFishCaughtSeededRandom || borrowed.Any(p => p.Catches.Entries.Any(entry => entry.UsesSeed));

            // changes to the chance
            this.Modifiers = (spawn.ChanceModifiers ?? [])
                .Select(modifier => (
                    new QuantityModifier { Id = modifier.Id, Modification = modifier.Modification, Amount = modifier.Amount, RandomAmount = modifier.RandomAmount },
                    SpawnConditions.Read(modifier.Condition, places: places)
                ))
                .ToArray();
        }

        /// <summary>Get the ways in which this entry can catch an item.</summary>
        /// <param name="itemId">The qualified item ID.</param>
        /// <param name="player">The player's values.</param>
        public IEnumerable<CatchWay> GetWays(string itemId, PlayerValues player)
        {
            foreach ((SpawnItem item, _, FishRequirements? requirements) in this.Items)
            {
                if (item.ItemId == itemId)
                    yield return this.GetWay(itemId, item, requirements, null, player);
            }

            foreach (Borrowed borrowed in this.BorrowedItems)
            {
                foreach (CatchWay way in borrowed.Catches.GetWays(itemId, player))
                    yield return this.GetWay(itemId, null, this.GetBorrowedRequirements(itemId), (way, borrowed.Depth), player);
            }
        }

        /// <summary>Get the times when the odds can change.</summary>
        public IEnumerable<int> GetTimes()
        {
            return this.GetAllConditions().SelectMany(p => p.Times)
                .Concat(this.Items.Where(_ => !this.Spawn.IgnoreFishDataRequirements).SelectMany(p => p.Requirements?.Times ?? []))
                .SelectMany(range => new[] { range.From, range.To })
                .Concat(this.GetAllConditions().SelectMany(p => p.Festivals).Where(p => p.NeedsOpen).Select(p => PassiveFestival.Get(p.Id)?.Data.StartTime).OfType<int>())
                .Concat(this.BorrowedItems.SelectMany(p => p.Catches.GetTimes()));
        }

        /// <summary>Get whether the calendar season can affect the odds, even if the location where the player is fishing has a fixed season.</summary>
        public bool UsesCalendarSeason()
        {
            return
                this.GetAllConditions().SelectMany(p => p.Seasons).Any(p => p.Place == ConditionPlace.World || (p.Place == ConditionPlace.Target && this.TargetClimate.FixedSeason is null))
                || (this.Spawn.Season.HasValue && this.TargetClimate.FixedSeason is null)
                || this.BorrowedItems.Any(p => p.Catches.UsesCalendarSeason());
        }

        /// <summary>Get the region with its own weather from which fish are borrowed, if its weather matters.</summary>
        public LocationClimate? GetOtherRegion()
        {
            bool usesWeather =
                this.TargetClimate.ContextId != this.HereClimate.ContextId
                && (
                    this.GetAllConditions().Any(p => p.Weather.Any(weather => weather.Place == ConditionPlace.Target))
                    || (!this.Spawn.IgnoreFishDataRequirements && this.GetItemIds().Any(id => this.GetBorrowedRequirements(id) is { } requirements && requirements.InRain != requirements.InSun))
                );
            return usesWeather
                ? this.TargetClimate
                : this.BorrowedItems.Select(p => p.Catches.GetOtherRegion()).FirstOrDefault(p => p != null);
        }

        /// <summary>Add a value which identifies the items that are available at a moment.</summary>
        /// <param name="moment">The date, time, and weather.</param>
        /// <param name="itemId">The qualified ID of the item to find.</param>
        /// <param name="key">The value to extend.</param>
        public void AddMomentKey(FishingMoment moment, string itemId, StringBuilder key)
        {
            if (this.LastCanCatch?.ItemId != itemId)
                this.LastCanCatch = (itemId, this.GetItemIds().Contains(itemId));
            bool isCompetitor = !this.LastCanCatch.Value.CanCatch;

            // Magic Bait ignores most conditions, so it needs its own value
            Add(this.IsAvailable(this.Conditions, moment, ignoreSeasonField: false), isCompetitor);
            if (this.MagicBaitConditions.Festivals.Length > 0)
                Add(this.IsAvailable(this.MagicBaitConditions, moment, ignoreSeasonField: true), isCompetitor);

            foreach ((_, SpawnConditions conditions) in this.Modifiers)
                Add(this.IsAvailable(conditions, moment, ignoreSeasonField: true), false); // can raise or lower the chance

            if (!this.Spawn.IgnoreFishDataRequirements)
            {
                foreach ((SpawnItem item, _, FishRequirements? requirements) in this.Items)
                {
                    if (requirements != null)
                        Add(this.IsAvailable(requirements, moment), item.ItemId != itemId);
                }
            }
            foreach (Borrowed borrowed in this.BorrowedItems)
            {
                borrowed.Catches.AddMomentKey(moment, itemId, key);
                if (!this.Spawn.IgnoreFishDataRequirements)
                {
                    foreach (string id in borrowed.Catches.GetItemIds())
                    {
                        if (this.GetBorrowedRequirements(id) is { } requirements)
                            Add(this.IsAvailable(requirements, moment), id != itemId);
                    }
                }
            }

            void Add(bool isAvailable, bool competes)
            {
                key.Append(competes
                    ? isAvailable ? '1' : '0'
                    : isAvailable ? 'y' : 'n'
                );
            }
        }

        /// <summary>Get the qualified IDs of the items which this entry can catch.</summary>
        public IEnumerable<string> GetItemIds()
        {
            return this.Items.Select(p => p.Item.ItemId).Concat(this.BorrowedItems.SelectMany(p => p.Catches.GetItemIds()));
        }

        /// <summary>Get whether a chance which uses the random number that is the same for every entry in one cast can be different at another moment.</summary>
        public bool HasSeededModifiers()
        {
            return (this.Spawn.UseFishCaughtSeededRandom && this.Modifiers.Length > 0) || this.BorrowedItems.Any(p => p.Catches.Entries.Any(entry => entry.HasSeededModifiers()));
        }

        /// <summary>Get the chances which use the random number that is the same for every entry in one cast.</summary>
        /// <param name="setup">The fishing setup.</param>
        /// <param name="moment">The date, time, and weather.</param>
        /// <param name="assume">Whether to assume that other conditions are true or false.</param>
        public IEnumerable<double> GetSeededChances(FishingSetup setup, FishingMoment moment, IReadOnlyDictionary<string, bool>? assume)
        {
            if (this.Spawn.UseFishCaughtSeededRandom)
                yield return this.GetChance(setup, moment, assume);
            foreach (Borrowed borrowed in this.BorrowedItems)
            {
                foreach (Entry entry in borrowed.Catches.Entries)
                {
                    foreach (double chance in entry.GetSeededChances(borrowed.GetSetup(setup), moment, assume))
                        yield return chance;
                }
            }
        }

        /// <summary>Get the chance to catch each item if the game tries this entry.</summary>
        /// <param name="setup">The fishing setup.</param>
        /// <param name="moment">The date, time, and weather.</param>
        /// <param name="assume">Whether to assume that other conditions are true or false.</param>
        /// <param name="seed">The random number which is the same for every entry in one cast.</param>
        public EntryCatch GetCatch(FishingSetup setup, FishingMoment moment, IReadOnlyDictionary<string, bool>? assume, double seed)
        {
            List<double> key = [];
            SpawnConditions conditions = setup.HasMagicBait ? this.MagicBaitConditions : this.Conditions;
            double chance = this.IsAvailable(conditions, setup, moment, assume)
                ? this.GetChance(setup, moment, assume)
                : 0;
            if (this.Spawn.UseFishCaughtSeededRandom)
                chance = seed < chance ? 1 : 0;
            chance *= conditions.GetChance(setup.Player);
            if (chance <= 0)
            {
                key.Add(-1);
                return new EntryCatch(null, key);
            }

            bool isTarget = this.Spawn.ItemId == setup.Rod.TargetId;
            (string, double)[] items = new (string, double)[this.Items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                (SpawnItem item, double share, FishRequirements? requirements) = this.Items[i];
                double itemChance = item.Condition?.IsMetIf(assume) == false || this.IsLimitReached(item.ItemId)
                    ? 0
                    : chance * share * this.GetRequirementsChance(requirements, setup, moment, assume, isTarget);
                items[i] = (item.ItemId, itemChance);
                key.Add(itemChance);
            }
            if (this.BorrowedItems.Length == 0)
                return new EntryCatch(items, key);

            List<(string, double)> allItems = new(items);
            foreach (Borrowed borrowed in this.BorrowedItems)
            {
                if (borrowed.Catches.GetOdds(borrowed.GetSetup(setup), moment, assume, null, seed, new EntryCatch?[borrowed.Catches.Entries.Length]) is not { } odds)
                    continue;

                key.Add(-2 - odds.Id);
                foreach ((string id, double borrowedChance) in odds.Odds)
                {
                    double itemChance = this.IsLimitReached(id)
                        ? 0
                        : chance * this.ShareById * borrowedChance * this.GetRequirementsChance(this.GetBorrowedRequirements(id), setup, moment, assume, isTarget);
                    allItems.Add((id, itemChance));
                    key.Add(itemChance);
                }
            }
            return new EntryCatch(allItems.ToArray(), key);
        }


        /*********
        ** Private methods
        *********/
        /// <summary>Get the conditions for this entry and for each change to its chance.</summary>
        private IEnumerable<SpawnConditions> GetAllConditions()
        {
            return this.Modifiers.Select(p => p.Conditions).Prepend(this.Conditions);
        }

        /// <summary>Get one way in which this entry can catch an item.</summary>
        /// <param name="itemId">The qualified item ID.</param>
        /// <param name="item">The item in this entry, if it isn't borrowed.</param>
        /// <param name="requirements">The item's requirements in <c>Data/Fish</c>, if any.</param>
        /// <param name="inner">The way to catch the item in the location from which it's borrowed and the fixed depth to use there, if any.</param>
        /// <param name="player">The player's values.</param>
        private CatchWay GetWay(string itemId, SpawnItem? item, FishRequirements? requirements, (CatchWay Way, int? Depth)? inner, PlayerValues player)
        {
            bool isLimitReached = this.IsLimitReached(itemId);
            bool isRandomChance = this.Modifiers.Any(p => p.Conditions.GetChance(player) < 1 || p.Modifier.RandomAmount?.Count > 0);

            return new CatchWay(
                this.Spawn,
                IsShared: this.IsShared,
                IsKnown: !isRandomChance && (item != null ? item.Share.HasValue : inner!.Value.Way.IsKnown),
                IsBossFish: this.Spawn.IsBossFish || inner?.Way.IsBossFish == true,
                IsSpent: isLimitReached || inner?.Way.IsSpent == true || this.Conditions.Others.Any(p => p.IsOnce && !p.IsMet),
                RequireMagicBait: this.Spawn.RequireMagicBait || inner?.Way.RequireMagicBait == true,
                MinFishingLevel: Math.Max(Math.Max(this.Spawn.MinFishingLevel, inner?.Way.MinFishingLevel ?? 0), this.Spawn.IgnoreFishDataRequirements ? 0 : requirements?.MinFishingLevel ?? 0),
                MaxDepth: Math.Min(this.Spawn.MaxDistanceFromShore >= 0 ? this.Spawn.MaxDistanceFromShore : int.MaxValue, inner is { Depth: null } ? inner.Value.Way.MaxDepth : int.MaxValue),
                Festivals: [.. this.Conditions.Festivals.Where(p => !p.IsNegated).Select(p => p.Id), .. inner?.Way.Festivals ?? []],
                Conditions: GetConditions(this.Conditions, inner?.Way.Conditions),
                MagicBaitConditions: GetConditions(this.MagicBaitConditions, inner?.Way.MagicBaitConditions)
            );

            SourceCondition[] GetConditions(SpawnConditions own, SourceCondition[]? borrowed)
            {
                List<SourceCondition> conditions = new(own.Others);
                if (item?.Condition != null)
                    conditions.Add(item.Condition);
                if (borrowed != null)
                    conditions.AddRange(borrowed);
                if (this.Spawn.CatchLimit == 1)
                    conditions.Add(new SourceCondition(I18n.Item_WhereToFind_Condition_Once(), IsMet: !isLimitReached, IsPossible: !isLimitReached, ShowAlways: true) { IsOnce = true });
                return conditions.ToArray();
            }
        }

        /// <summary>Get whether the game would try this entry before any random chance.</summary>
        /// <param name="conditions">The conditions for the player's bait.</param>
        /// <param name="setup">The fishing setup.</param>
        /// <param name="moment">The date, time, and weather.</param>
        /// <param name="assume">Whether to assume that other conditions are true or false.</param>
        private bool IsAvailable(SpawnConditions conditions, FishingSetup setup, FishingMoment moment, IReadOnlyDictionary<string, bool>? assume)
        {
            SpawnFishData spawn = this.Spawn;
            if (
                setup.FishingLevel < spawn.MinFishingLevel
                || setup.Depth < spawn.MinDistanceFromShore
                || (spawn.MaxDistanceFromShore > -1 && setup.Depth > spawn.MaxDistanceFromShore)
                || (spawn.RequireMagicBait && !setup.HasMagicBait)
                || !this.IsAvailable(conditions, moment, ignoreSeasonField: setup.HasMagicBait)
            )
                return false;

            foreach (SourceCondition condition in conditions.Others)
            {
                if (!condition.IsMetIf(assume))
                    return false;
            }
            return true;
        }

        /// <summary>Get whether the season, weather, time, and passive festivals match this entry.</summary>
        /// <param name="conditions">The conditions for the player's bait.</param>
        /// <param name="moment">The date, time, and weather.</param>
        /// <param name="ignoreSeasonField">Whether to ignore the season in the entry's own field.</param>
        private bool IsAvailable(SpawnConditions conditions, FishingMoment moment, bool ignoreSeasonField)
        {
            if (this.Spawn.Season.HasValue && !ignoreSeasonField && this.Spawn.Season != this.TargetClimate.GetSeason(moment))
                return false;

            foreach (SeasonCondition condition in conditions.Seasons)
            {
                Season season = condition.Place switch
                {
                    ConditionPlace.Here => this.HereClimate.GetSeason(moment),
                    ConditionPlace.Target => this.TargetClimate.GetSeason(moment),
                    _ => moment.Season
                };
                if (Array.IndexOf(condition.Seasons, season) == -1)
                    return false;
            }
            foreach (WeatherCondition condition in conditions.Weather)
            {
                if (!this.IsWeather(condition.InRain, condition.InSun, moment, condition.Place == ConditionPlace.Here ? this.HereClimate : this.TargetClimate))
                    return false;
            }
            foreach (FestivalCondition condition in conditions.Festivals)
            {
                bool isActive = moment.Festivals.Contains(condition.Id) && (!condition.NeedsOpen || moment.Time >= PassiveFestival.Get(condition.Id)?.Data.StartTime);
                if (isActive == condition.IsNegated)
                    return false;
            }
            return conditions.Times.Length == 0 || Entry.IsTime(conditions.Times, moment.Time);
        }

        /// <summary>Get whether a fish bites in the current weather and at the current time.</summary>
        /// <param name="requirements">The fish requirements.</param>
        /// <param name="moment">The date, time, and weather.</param>
        private bool IsAvailable(FishRequirements requirements, FishingMoment moment)
        {
            return Entry.IsTime(requirements.Times, moment.Time) && this.IsWeather(requirements.InRain, requirements.InSun, moment, this.TargetClimate);
        }

        /// <summary>Get whether any time range contains a time.</summary>
        /// <param name="ranges">The time ranges.</param>
        /// <param name="time">The time to check.</param>
        private static bool IsTime(TimeRange[] ranges, int time)
        {
            foreach (TimeRange range in ranges)
            {
                if (range.Contains(time))
                    return true;
            }
            return false;
        }

        /// <summary>Get whether the weather in a location matches.</summary>
        /// <param name="inRain">Whether rain matches.</param>
        /// <param name="inSun">Whether any weather without rain matches.</param>
        /// <param name="moment">The date, time, and weather.</param>
        /// <param name="climate">The location to check.</param>
        private bool IsWeather(bool inRain, bool inSun, FishingMoment moment, LocationClimate climate)
        {
            if (climate.ContextId == this.HereClimate.ContextId)
                return moment.IsRaining ? inRain : inSun;
            return moment.IsRainingElsewhere ? inRain : inSun;
        }

        /// <summary>Get the chance to try this entry.</summary>
        /// <param name="setup">The fishing setup.</param>
        /// <param name="moment">The date, time, and weather.</param>
        /// <param name="assume">Whether to assume that other conditions are true or false.</param>
        private double GetChance(FishingSetup setup, FishingMoment moment, IReadOnlyDictionary<string, bool>? assume)
        {
            if (this.LastChance?.Setup != (object)setup || this.Modifiers.Length > 0)
            {
                bool isTarget = this.Spawn.ItemId == setup.Rod.TargetId; // the game also applies the bait bonus if both are null, i.e. an entry with several items and no targeted bait
                double chance = this.Spawn.GetChance(setup.Rod.HasCuriosityLure, setup.Player.DailyLuck, setup.Player.LuckLevel, (value, _, mode) => this.ApplyModifiers(value, mode, moment, assume), isTarget);
                this.LastChance = (setup, Math.Clamp(chance, 0, 1));
            }
            return this.LastChance.Value.Chance;
        }

        /// <summary>Get the chance that a fish passes its requirements in <c>Data/Fish</c>.</summary>
        /// <param name="requirements">The fish requirements, if any.</param>
        /// <param name="setup">The fishing setup.</param>
        /// <param name="moment">The date, time, and weather.</param>
        /// <param name="assume">Whether to assume that other conditions are true or false.</param>
        /// <param name="isTarget">Whether the bait targets this fish.</param>
        private double GetRequirementsChance(FishRequirements? requirements, FishingSetup setup, FishingMoment moment, IReadOnlyDictionary<string, bool>? assume, bool isTarget)
        {
            if (requirements is null)
                return 1;
            if (!requirements.CanUseRod(setup, this.Spawn.CanUseTrainingRod))
                return 0;
            if (this.Spawn.IgnoreFishDataRequirements)
                return 1;

            if (setup.FishingLevel < requirements.MinFishingLevel)
                return 0;
            if (!setup.HasMagicBait && !this.IsAvailable(requirements, moment))
                return 0;

            double chance = requirements.GetChance(setup, this.Spawn.CuriosityLureBuff, isTarget);
            if (this.Spawn.ApplyDailyLuck)
                chance += setup.Player.DailyLuck;
            return Math.Clamp(this.ApplyModifiers((float)chance, this.Spawn.ChanceModifierMode, moment, assume), 0, 1);
        }

        /// <summary>Get the requirements in <c>Data/Fish</c> for a borrowed item, if any.</summary>
        /// <param name="itemId">The qualified item ID.</param>
        private FishRequirements? GetBorrowedRequirements(string itemId)
        {
            if (!this.BorrowedRequirements.TryGetValue(itemId, out FishRequirements? requirements))
                this.BorrowedRequirements[itemId] = requirements = this.ReadRequirements(itemId);
            return requirements;
        }

        /// <summary>Read the requirements in <c>Data/Fish</c> for an item, if any.</summary>
        /// <param name="itemId">The qualified item ID.</param>
        /// <exception cref="FormatException">The data is invalid, and this entry needs it.</exception>
        private FishRequirements? ReadRequirements(string itemId)
        {
            try
            {
                return FishRequirements.Read(itemId);
            }
            catch (FormatException) when (this.Spawn.IgnoreFishDataRequirements)
            {
                return null;
            }
        }

        /// <summary>Get whether the player already caught an item as often as this entry allows.</summary>
        /// <param name="itemId">The qualified item ID.</param>
        private bool IsLimitReached(string itemId)
        {
            return this.Spawn.CatchLimit > -1 && Game1.player.fishCaught.TryGetValue(itemId, out int[]? caught) && caught[0] >= this.Spawn.CatchLimit;
        }

        /// <summary>Replace the tokens for the bobber's position in an item query.</summary>
        /// <param name="query">The item ID or query.</param>
        /// <param name="bobber">The bobber's tile.</param>
        private static string? FormatQuery(string? query, Vector2 bobber)
        {
            return query
                ?.Replace("BOBBER_X", ((int)bobber.X).ToString())
                .Replace("BOBBER_Y", ((int)bobber.Y).ToString())
                .Replace("WATER_DEPTH", FishingSetup.MaxDepth.ToString());
        }

        /// <summary>Apply the changes in the data to a chance.</summary>
        /// <param name="chance">The chance to change.</param>
        /// <param name="mode">How to combine the changes.</param>
        /// <param name="moment">The date, time, and weather.</param>
        /// <param name="assume">Whether to assume that other conditions are true or false.</param>
        private float ApplyModifiers(float chance, QuantityModifier.QuantityModifierMode mode, FishingMoment moment, IReadOnlyDictionary<string, bool>? assume)
        {
            if (this.Modifiers.Length == 0)
                return chance;

            QuantityModifier[] active = this.Modifiers
                .Where(p => this.IsAvailable(p.Conditions, moment, ignoreSeasonField: true) && p.Conditions.Others.All(condition => condition.IsMetIf(assume)))
                .Select(p => p.Modifier)
                .ToArray();
            return Utility.ApplyQuantityModifiers(chance, active, mode, this.TargetClimate.Location, Game1.player);
        }
    }
}
