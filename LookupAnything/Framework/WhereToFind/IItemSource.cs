using System.Collections.Generic;
using StardewValley;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>A kind of source which can give items, like geodes or monsters.</summary>
/// <remarks>To list a new kind of source, implement this interface and add it to <see cref="ItemFinder"/>. Each line is then sorted, formatted, and collapsed like the others.</remarks>
internal interface IItemSource
{
    /*********
    ** Methods
    *********/
    /// <summary>Get the ways to get an item from this kind of source.</summary>
    /// <param name="item">The item to find.</param>
    /// <param name="showUncaughtFish">Whether to show where to catch a fish which the player hasn't caught yet.</param>
    /// <param name="player">The player's values.</param>
    IEnumerable<FindLine> GetLines(Item item, bool showUncaughtFish, PlayerValues player);
}
