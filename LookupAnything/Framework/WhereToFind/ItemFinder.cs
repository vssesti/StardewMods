using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>Finds the ways to get an item.</summary>
internal class ItemFinder
{
    /*********
    ** Fields
    *********/
    /// <summary>Reads sources, and skips the ones which can't be read.</summary>
    private readonly SourceReader Reader;

    /// <summary>The kinds of source to list.</summary>
    private readonly IItemSource[] Sources;


    /*********
    ** Public methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="monitor">Encapsulates logging to the console.</param>
    public ItemFinder(IMonitor monitor)
        : this(new SourceReader(monitor), ItemFinder.GetSources) { }

    /// <summary>Construct an instance.</summary>
    /// <param name="reader">Reads sources, and skips the ones which can't be read.</param>
    /// <param name="getSources">Get the kinds of source to list.</param>
    public ItemFinder(SourceReader reader, Func<SourceReader, IItemSource[]> getSources)
    {
        this.Reader = reader;
        this.Sources = getSources(reader);
    }

    /// <summary>Get the ways for the current player to get an item.</summary>
    /// <param name="item">The item to find.</param>
    /// <param name="showUncaughtFish">Whether to show where to catch a fish which the player hasn't caught yet.</param>
    public FindLine[] Find(Item item, bool showUncaughtFish)
    {
        // The game uses its shared random numbers when it creates items or checks conditions, so give it other ones.
        Random random = Game1.random;
        Game1.random = new Random(0);
        try
        {
            PlayerValues player = PlayerValues.FromPlayer(Game1.player);
            return this.Sources
                .SelectMany(source => this.Reader.Read(source.GetType().Name, () => source.GetLines(item, showUncaughtFish, player)))
                .ToArray();
        }
        finally
        {
            Game1.random = random;
        }
    }

    /// <summary>Run every kind of source once. The first run is slow, since .NET needs to compile the code.</summary>
    public void Prepare()
    {
        foreach (string itemId in new[] { "(O)386", "(O)156", "(O)890", "(O)139", "(O)168" }) // iridium ore, Ghostfish, Qi Beans, Salmon, and Trash, which use every source and condition type
            FindRow.Create(this.Find(ItemRegistry.Create(itemId), showUncaughtFish: true));
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the kinds of source to list.</summary>
    /// <param name="reader">Reads sources, and skips the ones which can't be read.</param>
    private static IItemSource[] GetSources(SourceReader reader)
    {
        return [
            new GeodeSource(reader),
            new MonsterSource(reader),
            new DiggingSource(),
            new MineFishingSource(reader),
            new FishingSource(reader)
        ];
    }
}
