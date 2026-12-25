using System;
using System.Collections.Generic;
using System.Linq;
using Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;
using StardewModdingAPI;
using StardewValley;
using StardewValley.SpecialOrders;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Gets what the row shows, and prepares the game state for it.</summary>
internal static class RowData
{
    /*********
    ** Public methods
    *********/
    /// <summary>Get the qualified ID of every item in the game, except wallpaper and flooring.</summary>
    public static string[] GetAllItemIds()
    {
        return ItemRegistry.ItemTypes
            .Where(type => type.Identifier is not ("(WP)" or "(FL)"))
            .SelectMany(type => type.GetAllIds().Select(id => type.Identifier + id))
            .ToArray();
    }

    /// <summary>Get the lines for an item.</summary>
    /// <param name="itemId">The item ID.</param>
    /// <param name="showUncaughtFish">Whether to show where to catch uncaught fish.</param>
    /// <param name="log">The log messages to add to, if any.</param>
    public static FindLine[] Find(string itemId, bool showUncaughtFish = true, List<string>? log = null)
    {
        return new ItemFinder(new TestMonitor(log)).Find(ItemRegistry.Create(itemId), showUncaughtFish);
    }

    /// <summary>Get the text shown for an item.</summary>
    /// <param name="itemId">The item ID.</param>
    /// <param name="showUncaughtFish">Whether to show where to catch uncaught fish.</param>
    public static string[] Show(string itemId, bool showUncaughtFish = true)
    {
        return FindRow.Create(RowData.Find(itemId, showUncaughtFish)).Lines;
    }

    /// <summary>Get the lines for every item.</summary>
    /// <param name="getSource">Get the only kind of source to use, or <c>null</c> to use all of them.</param>
    public static Dictionary<string, FindLine[]> FindAll(Func<SourceReader, IItemSource>? getSource = null)
    {
        SourceReader reader = new(new TestMonitor(null));
        ItemFinder finder = getSource != null
            ? new ItemFinder(reader, _ => [getSource(reader)])
            : new ItemFinder(new TestMonitor(null));

        return RowData.GetAllItemIds()
            .Select(id => (Id: id, Lines: finder.Find(ItemRegistry.Create(id), showUncaughtFish: true)))
            .Where(p => p.Lines.Length > 0)
            .ToDictionary(p => p.Id, p => p.Lines);
    }

    /// <summary>Start a special order.</summary>
    /// <param name="id">The special order ID.</param>
    public static void StartSpecialOrder(string id)
    {
        SpecialOrder order = new();
        order.questKey.Value = id;
        order.questState.Value = SpecialOrderStatus.InProgress;
        order.specialRule.Value = DataLoader.SpecialOrders(Game1.content)[id].SpecialRule ?? "";
        Game1.player.team.specialOrders.Add(order);
    }


    /*********
    ** Private types
    *********/
    /// <summary>A monitor which collects messages, or throws an error if they aren't expected.</summary>
    private class TestMonitor : IMonitor
    {
        /// <summary>The logged messages.</summary>
        private readonly List<string>? Messages;

        public TestMonitor(List<string>? messages)
        {
            this.Messages = messages;
        }

        public bool IsVerbose => false;

        public void Log(string message, LogLevel level = LogLevel.Trace)
        {
            if (this.Messages is null)
                throw new InvalidOperationException($"Unexpected log message: {message}");
            this.Messages.Add(message);
        }

        public void LogOnce(string message, LogLevel level = LogLevel.Trace) => this.Log(message, level);
        public void VerboseLog(string message) { }
        public void VerboseLog(ref StardewModdingAPI.Framework.Logging.VerboseLogStringHandler message) { }
    }
}
