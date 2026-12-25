using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.GameData;
using StardewValley.GameData.Locations;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>The date, time, and weather for which to calculate fishing odds.</summary>
/// <param name="Season">The season.</param>
/// <param name="IsRaining">Whether it's raining.</param>
/// <param name="Time">The time of day.</param>
internal record FishingMoment(Season Season, bool IsRaining, int Time);

/// <summary>Everything which can be caught in a location based on <c>Data/Locations</c>.</summary>
/// <remarks>Derived from <see cref="GameLocation.GetFishFromLocationData(string, Microsoft.Xna.Framework.Vector2, int, Farmer, bool, bool, GameLocation)"/>.</remarks>
internal class LocationCatches
{
    /*********
    ** Fields
    *********/
    /// <summary>The entries in the data.</summary>
    private readonly Entry[] Entries;

    /// <summary>The odds which were already calculated, by the resulting entries.</summary>
    private readonly Dictionary<string, Dictionary<string, double>> Cache = [];


    /*********
    ** Public methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="locationId">The location's ID in the data.</param>
    /// <param name="location">The location with which to check conditions.</param>
    /// <param name="reader">Reads sources, and skips the ones which can't be read.</param>
    public LocationCatches(string locationId, GameLocation location, SourceReader reader)
    {
        string? defaultArea = Game1.locationData.TryGetValue(locationId, out LocationData? locationData)
            ? locationData.FishAreas?.FirstOrDefault(p => p.Value?.Position is null).Key
            : null;

        this.Entries = new[] { "Default", locationId }
            .SelectMany(id => (Game1.locationData.TryGetValue(id, out LocationData? data) ? data.Fish ?? [] : []).Select(spawn => (LocationId: id, Spawn: spawn)))
            .Where(p => p.Spawn != null)
            .Select(p => reader.TryRead($"fish '{p.Spawn.Id}' in location '{p.LocationId}'", () => new Entry(p.Spawn, location, isAnywhere: p.Spawn.FishAreaId is null || p.Spawn.FishAreaId == defaultArea)))
            .Where(p => p != null)
            .ToArray()!;
    }

    /// <summary>Get whether any entry can catch an item.</summary>
    /// <param name="itemId">The qualified item ID.</param>
    public bool CanCatch(string itemId)
    {
        return this.Entries.Any(entry => entry.Items.Any(p => p.Item.ItemId == itemId));
    }

    /// <summary>Get whether the odds for an item can be calculated.</summary>
    /// <param name="itemId">The qualified item ID.</param>
    public bool HasKnownOdds(string itemId)
    {
        return !this.Entries.Any(entry => entry.Items.Any(p => p.Item.ItemId == itemId && p.Item.Share is null));
    }

    /// <summary>Get the seasons, weather, and times which can have different odds.</summary>
    public FishingMoment[] GetMoments()
    {
        int[] times = this.Entries
            .SelectMany(entry => entry.Conditions.Times.Concat(entry.Items.SelectMany(p => p.Requirements?.Times ?? [])))
            .SelectMany(range => new[] { range.From, range.To })
            .Append(TimeRange.DayStart)
            .Where(time => time is >= TimeRange.DayStart and < TimeRange.DayEnd)
            .Distinct()
            .OrderBy(p => p)
            .ToArray();

        return (
            from season in SpawnConditions.AllSeasons
            from isRaining in new[] { false, true }
            from time in times
            select new FishingMoment(season, isRaining, time)
        ).ToArray();
    }

    /// <summary>Get the different setups to try for an item, starting with the one that the player has now.</summary>
    /// <param name="itemId">The qualified item ID.</param>
    /// <param name="current">The setup that the player has now.</param>
    public IEnumerable<FishingSetup> GetSetups(string itemId, FishingSetup current)
    {
        // current or plain rod
        FishingSetup plain = current.WithPlainRod();
        yield return current;
        yield return plain;

        // changes needed for this item
        (SpawnFishData Spawn, FishRequirements? Requirements)[] ways = (
            from entry in this.Entries
            from item in entry.Items
            where item.Item.ItemId == itemId
            select (entry.Spawn, item.Requirements)
        ).ToArray();
        foreach ((SpawnFishData spawn, FishRequirements? requirements) in ways)
        {
            int depth = spawn.MaxDistanceFromShore >= 0
                ? Math.Min(spawn.MaxDistanceFromShore, FishingSetup.MaxDepth)
                : FishingSetup.MaxDepth;
            int level = Math.Max(spawn.MinFishingLevel, requirements?.MinFishingLevel ?? 0);

            foreach (FishingSetup setup in spawn.RequireMagicBait ? [plain.WithMagicBait()] : new[] { current, plain })
            {
                yield return level > current.FishingLevel
                    ? setup with { Depth = depth, FishingLevel = level, Needs = [.. setup.Needs, I18n.Item_WhereToFind_Condition_FishingLevel(level: level)] }
                    : setup with { Depth = depth };
            }
        }
    }

    /// <summary>Get the chance to catch each item.</summary>
    /// <param name="setup">The fishing setup.</param>
    /// <param name="moment">The date, time, and weather.</param>
    /// <param name="assumeFor">The qualified ID of an item for which to assume that any other conditions are met, if any.</param>
    public Dictionary<string, double> GetOdds(FishingSetup setup, FishingMoment moment, string? assumeFor)
    {
        CatchEntry[] entries = this.Entries
            .Select(entry => entry.GetCatch(setup, moment, assumeFor))
            .Where(p => p.Items.Count > 0)
            .ToArray();

        string key = $"{setup.TargetId}|{setup.Tries}|{string.Join('|', entries.Select(entry => $"{entry.Precedence} {entry.SeededChance} {string.Join(' ', entry.Items.Select(p => $"{p.Key}={p.Value:R}"))}"))}";
        if (!this.Cache.TryGetValue(key, out Dictionary<string, double>? odds))
            this.Cache[key] = odds = CatchOdds.Calculate(entries, setup.TargetId, setup.Tries);
        return odds;
    }

    /// <summary>Get the conditions to show for an item, except the season, weather, and time.</summary>
    /// <param name="itemId">The qualified item ID.</param>
    public IEnumerable<SourceCondition> GetConditions(string itemId)
    {
        return this.Entries
            .SelectMany(entry => entry.GetConditions(itemId))
            .DistinctBy(p => p.Text);
    }


    /*********
    ** Private types
    *********/
    /// <summary>An entry in the location data.</summary>
    private class Entry
    {
        /*********
        ** Accessors
        *********/
        /// <summary>The raw data.</summary>
        public SpawnFishData Spawn { get; }

        /// <summary>The items which can be caught, with their requirements in <c>Data/Fish</c> if they apply.</summary>
        public (SpawnItem Item, FishRequirements? Requirements)[] Items { get; }

        /// <summary>The conditions for any bait except Magic Bait.</summary>
        public SpawnConditions Conditions { get; }

        /// <summary>The conditions for Magic Bait.</summary>
        private readonly SpawnConditions MagicBaitConditions;

        /// <summary>The location with which to check conditions.</summary>
        private readonly GameLocation Location;

        /// <summary>Whether the entry applies anywhere in the location, instead of only in part of it.</summary>
        private readonly bool IsAnywhere;


        /*********
        ** Public methods
        *********/
        /// <summary>Construct an instance.</summary>
        /// <param name="spawn">The raw data.</param>
        /// <param name="location">The location with which to check conditions.</param>
        /// <param name="isAnywhere">Whether the entry applies in the location's main fishing area.</param>
        public Entry(SpawnFishData spawn, GameLocation location, bool isAnywhere)
        {
            this.Spawn = spawn;
            this.Location = location;
            this.IsAnywhere = isAnywhere && !spawn.PlayerPosition.HasValue && !spawn.BobberPosition.HasValue;
            this.Conditions = SpawnConditions.Read(spawn.Condition, spawn.SetFlagOnCatch, location: location);
            this.MagicBaitConditions = SpawnConditions.Read(spawn.Condition, spawn.SetFlagOnCatch, GameStateQuery.MagicBaitIgnoreQueryKeys, location);
            this.Items = SpawnItems
                .GetItems(spawn, Entry.FormatQuery)
                .Select(item => (item, spawn.IgnoreFishDataRequirements ? null : FishRequirements.Read(item.ItemId)))
                .ToArray();
        }

        /// <summary>Get the conditions to show for an item, except the season, weather, and time.</summary>
        /// <param name="itemId">The qualified item ID.</param>
        public IEnumerable<SourceCondition> GetConditions(string itemId)
        {
            foreach ((SpawnItem item, _) in this.Items.Where(p => p.Item.ItemId == itemId))
            {
                foreach (SourceCondition condition in this.Conditions.Others)
                    yield return condition;
                if (item.Condition != null)
                    yield return item.Condition;
                if (this.Spawn.CatchLimit == 1)
                    yield return new SourceCondition(I18n.Item_WhereToFind_Condition_Once(), IsMet: true, ShowAlways: true);
            }
        }

        /// <summary>Get the chance to catch each item if the game tries this entry.</summary>
        /// <param name="setup">The fishing setup.</param>
        /// <param name="moment">The date, time, and weather.</param>
        /// <param name="assumeFor">The qualified ID of an item for which to assume that any other conditions are met, if any.</param>
        public CatchEntry GetCatch(FishingSetup setup, FishingMoment moment, string? assumeFor)
        {
            SpawnFishData spawn = this.Spawn;
            SpawnConditions conditions = setup.HasMagicBait ? this.MagicBaitConditions : this.Conditions;
            Dictionary<string, double> items = [];
            CatchEntry none = new(spawn.Precedence, items);

            // check conditions
            if (
                setup.FishingLevel < spawn.MinFishingLevel
                || setup.Depth < spawn.MinDistanceFromShore
                || (spawn.MaxDistanceFromShore > -1 && setup.Depth > spawn.MaxDistanceFromShore)
                || (spawn.RequireMagicBait && !setup.HasMagicBait)
                || (spawn.Season.HasValue && !setup.HasMagicBait && spawn.Season != moment.Season)
                || !conditions.Seasons.Contains(moment.Season)
                || !(moment.IsRaining ? conditions.InRain : conditions.InSun)
                || (conditions.Times.Length > 0 && !conditions.Times.Any(p => p.Contains(moment.Time)))
            )
                return none;
            bool canAssume = assumeFor != null && this.Items.Any(p => p.Item.ItemId == assumeFor);
            if (!canAssume && !this.IsAnywhere)
                return none;
            if (conditions.Others.Any(p => !p.IsMet && !(canAssume && p.IsPossible)))
                return none;

            // get chance for this entry
            bool isTarget = spawn.ItemId == setup.TargetId; // the game also applies the bait bonus if both are null, i.e. an entry with several items and no targeted bait
            double chance = spawn.GetChance(setup.HasCuriosityLure, Game1.player.DailyLuck, Game1.player.LuckLevel, this.ApplyModifiers, isTarget);
            chance = Math.Clamp(chance, 0, 1);

            // get chance for each item
            foreach ((SpawnItem item, FishRequirements? requirements) in this.Items)
            {
                if (item.Condition is { IsMet: false } && !canAssume)
                    continue;
                if (spawn.CatchLimit > -1 && Game1.player.fishCaught.TryGetValue(item.ItemId, out int[]? caught) && caught[0] >= spawn.CatchLimit)
                    continue;

                double itemChance = (item.Share ?? 1d / this.Items.Length) * conditions.Chance;
                if (!spawn.UseFishCaughtSeededRandom)
                    itemChance *= chance;
                if (requirements != null)
                    itemChance *= this.GetRequirementsChance(requirements, setup, moment, isTarget);

                if (itemChance > 0)
                    items[item.ItemId] = items.GetValueOrDefault(item.ItemId) + itemChance;
            }

            return new CatchEntry(spawn.Precedence, items, spawn.UseFishCaughtSeededRandom ? chance : null);
        }


        /*********
        ** Private methods
        *********/
        /// <summary>Get the chance that a fish passes its requirements in <c>Data/Fish</c>.</summary>
        /// <param name="requirements">The fish requirements.</param>
        /// <param name="setup">The fishing setup.</param>
        /// <param name="moment">The date, time, and weather.</param>
        /// <param name="isTarget">Whether the bait targets this fish.</param>
        private double GetRequirementsChance(FishRequirements requirements, FishingSetup setup, FishingMoment moment, bool isTarget)
        {
            if (setup.FishingLevel < requirements.MinFishingLevel)
                return 0;
            if (!setup.HasMagicBait && (!requirements.Times.Any(p => p.Contains(moment.Time)) || !(moment.IsRaining ? requirements.InRain : requirements.InSun)))
                return 0;

            double chance = requirements.GetChance(setup, this.Spawn.CuriosityLureBuff, isTarget);
            if (this.Spawn.ApplyDailyLuck)
                chance += Game1.player.DailyLuck;
            return Math.Clamp(this.ApplyModifiers((float)chance, this.Spawn.ChanceModifiers, this.Spawn.ChanceModifierMode), 0, 1);
        }

        /// <summary>Replace the tokens for the bobber's position in an item query.</summary>
        /// <param name="query">The item ID or query.</param>
        private static string FormatQuery(string query)
        {
            return query
                .Replace("BOBBER_X", "0")
                .Replace("BOBBER_Y", "0")
                .Replace("WATER_DEPTH", FishingSetup.MaxDepth.ToString());
        }

        /// <summary>Apply modifiers from the data to a chance.</summary>
        /// <param name="chance">The chance to change.</param>
        /// <param name="modifiers">The modifiers to apply, if any.</param>
        /// <param name="mode">How to combine the modifiers.</param>
        private float ApplyModifiers(float chance, IList<QuantityModifier>? modifiers, QuantityModifier.QuantityModifierMode mode)
        {
            return modifiers?.Count > 0
                ? Utility.ApplyQuantityModifiers(chance, modifiers, mode, this.Location, Game1.player)
                : chance;
        }
    }
}
