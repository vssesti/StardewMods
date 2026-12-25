using System;
using System.Collections.Generic;
using System.Linq;
using Pathoschild.Stardew.LookupAnything.Framework.OwnedItems;
using StardewValley;
using StardewValley.Extensions;
using StardewValley.GameData;
using StardewValley.Internal;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>An item which a spawn entry in the game data can produce.</summary>
/// <param name="ItemId">The qualified item ID.</param>
/// <param name="FlavorId">The item's flavor, if any.</param>
/// <param name="Share">The chance that the entry produces this item, or <c>null</c> if it can't be calculated.</param>
/// <param name="Condition">A condition for this item in particular, if any.</param>
internal record SpawnItem(string ItemId, string? FlavorId, double? Share, SourceCondition? Condition = null);

/// <summary>Reads the items which a spawn entry in the game data can produce.</summary>
internal static class SpawnItems
{
    /*********
    ** Fields
    *********/
    /// <summary>The item queries which return every matching item, so each one is equally likely.</summary>
    private static readonly HashSet<string> CompleteQueries = new(StringComparer.OrdinalIgnoreCase) { "ALL_ITEMS", "RANDOM_ITEMS", "FLAVORED_ITEM" };

    /// <summary>The number of times to run a random item query to find the items it can return.</summary>
    private const int QuerySamples = 200;


    /*********
    ** Public methods
    *********/
    /// <summary>Get the items which an entry can produce.</summary>
    /// <param name="data">The spawn entry.</param>
    /// <exception cref="FormatException">The entry has an invalid item query.</exception>
    public static SpawnItem[] GetItems(ISpawnItemData data)
    {
        string?[] ids = SpawnItems.GetIds(data);
        return ids
            .SelectMany(id => SpawnItems
                .GetItems(id, data.PerItemCondition)
                .Select(item => item with { Share = item.Share / ids.Length })
            )
            .ToArray();
    }

    /// <summary>Get the item IDs or queries in an entry, which are equally likely.</summary>
    /// <param name="data">The spawn entry.</param>
    public static string?[] GetIds(ISpawnItemData data)
    {
        return data.RandomItemId?.Count > 0
            ? data.RandomItemId.ToArray()
            : [data.ItemId];
    }

    /// <summary>Get the items which match an item ID or query.</summary>
    /// <param name="query">The item ID or query.</param>
    /// <param name="perItemCondition">The game state query which each produced item must match, if any.</param>
    /// <param name="location">The location where the item is found, or <c>null</c> for one which isn't on Ginger Island.</param>
    /// <exception cref="FormatException">The query is invalid.</exception>
    public static SpawnItem[] GetItems(string? query, string? perItemCondition, GameLocation? location = null)
    {
        if (string.IsNullOrWhiteSpace(query))
            throw new FormatException("The entry has no item ID.");

        // item ID
        string key = ArgUtility.SplitBySpaceAndGet(query, 0);
        if (!ItemQueryResolver.ItemResolvers.ContainsKey(key))
        {
            return ItemRegistry.GetData(query) is { } data
                ? [new SpawnItem(data.QualifiedItemId, null, 1)]
                : [];
        }

        // secret note
        if (key.EqualsIgnoreCase("SECRET_NOTE_OR_ITEM"))
            return SpawnItems.GetSecretNoteOrItem(query[key.Length..].Trim(), perItemCondition, location);

        // other query
        bool isComplete = SpawnItems.CompleteQueries.Contains(key);
        SpawnItem[] items = SpawnItems.RunQuery(query, perItemCondition, location);
        if (isComplete)
        {
            return items
                .GroupBy(item => (item.ItemId, item.FlavorId))
                .Select(group => group.First() with { Share = group.Count() / (double)items.Length })
                .ToArray();
        }

        // If a query returns one item, it may be a random one.
        List<SpawnItem> found = new(items);
        if (items.Length <= 1)
        {
            for (int i = 1; i < SpawnItems.QuerySamples; i++)
                found.AddRange(SpawnItems.RunQuery(query, perItemCondition, location));
        }
        return found.Distinct().ToArray();
    }

    /// <summary>Get the number of items which an entry can produce at once.</summary>
    /// <param name="data">The spawn entry.</param>
    /// <param name="itemId">The qualified ID of the produced item.</param>
    public static FindAmount GetAmount(ISpawnItemData data, string itemId)
    {
        if (data.MinStack <= 1 && data.MaxStack <= 1 && data.StackModifiers is not { Count: > 0 })
            return FindAmount.One;

        // let the game calculate the amount with the lowest and highest random values
        var amounts = new List<int>();
        foreach (bool highNumber in new[] { false, true })
        {
            foreach (bool highChance in new[] { false, true })
            {
                ItemQueryContext context = new(null, Game1.player, new EdgeRandom(highNumber, highChance), "where to find");
                amounts.Add(ItemQueryResolver.ApplyItemFields(ItemRegistry.Create(itemId), data, context).Stack);
            }
        }
        return new FindAmount(amounts.Min(), amounts.Max());
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Run an item query once.</summary>
    /// <param name="query">The item query.</param>
    /// <param name="perItemCondition">The game state query which each produced item must match, if any.</param>
    /// <param name="location">The location where the item is found, or <c>null</c> for the current location.</param>
    private static SpawnItem[] RunQuery(string query, string? perItemCondition, GameLocation? location)
    {
        ItemQueryContext context = new(location, Game1.player, Game1.random, "where to find");
        return ItemQueryResolver
            .TryResolve(query, context, ItemQuerySearchMode.AllOfTypeItem, perItemCondition, logError: (_, error) => throw new FormatException($"Invalid item query '{query}': {error}."))
            .Select(result => (Item)result.Item)
            .Select(item => new SpawnItem(item.QualifiedItemId, OwnedItemLocator.GetFlavorId(item), null))
            .ToArray();
    }

    /// <summary>Get the items for a query which returns a secret note, else another item.</summary>
    /// <param name="alternative">The query to use if it doesn't return a note, if any.</param>
    /// <param name="perItemCondition">The game state query which each produced item must match, if any.</param>
    /// <param name="location">The location where the note is found, or <c>null</c> for one which isn't on Ginger Island.</param>
    /// <remarks>Derived from <see cref="GameLocation.tryToCreateUnseenSecretNote"/>.</remarks>
    private static SpawnItem[] GetSecretNoteOrItem(string alternative, string? perItemCondition, GameLocation? location)
    {
        Farmer player = Game1.player;
        var items = new List<SpawnItem>();

        // note
        bool isJournal = location?.InIslandContext() == true;
        string noteId = isJournal ? "(O)842" : "(O)79";
        bool canFindNotes = isJournal || player.hasMagnifyingGlass;
        double noteChance = 0;
        int unseen = Utility.GetUnseenSecretNotes(player, isJournal, out int total).Length - player.Items.CountId(noteId);
        if (unseen > 0)
        {
            double chance = GameLocation.LAST_SECRET_NOTE_CHANCE + (GameLocation.FIRST_SECRET_NOTE_CHANCE - GameLocation.LAST_SECRET_NOTE_CHANCE) * ((unseen - 1) / (double)Math.Max(1, total - 1));
            items.Add(new SpawnItem(noteId, null, chance, isJournal ? null : new SourceCondition(I18n.Item_WhereToFind_Condition_MagnifyingGlass(), IsMet: canFindNotes) { Query = "magnifying glass" }));
            if (canFindNotes)
                noteChance = chance;
        }

        // else item
        if (alternative.Length > 0)
        {
            items.AddRange(SpawnItems
                .GetItems(alternative, perItemCondition)
                .Select(item => item with { Share = item.Share * (1 - noteChance) })
            );
        }

        return items.ToArray();
    }

    /// <summary>A random number generator which always returns the lowest or highest value.</summary>
    private class EdgeRandom : Random
    {
        /// <summary>Whether to return the highest whole numbers.</summary>
        private readonly bool HighNumber;

        /// <summary>Whether to return the highest fractions.</summary>
        private readonly bool HighChance;

        public EdgeRandom(bool highNumber, bool highChance)
        {
            this.HighNumber = highNumber;
            this.HighChance = highChance;
        }

        public override int Next() => this.Next(0, int.MaxValue);
        public override int Next(int maxValue) => this.Next(0, maxValue);
        public override int Next(int minValue, int maxValue) => this.HighNumber ? Math.Max(minValue, maxValue - 1) : minValue;
        public override double NextDouble() => this.HighChance ? 0.999999 : 0;
    }
}
