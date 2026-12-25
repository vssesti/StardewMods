using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>Reads sources from the game data, and skips the ones which can't be read.</summary>
internal class SourceReader
{
    /*********
    ** Fields
    *********/
    /// <summary>Encapsulates logging to the console.</summary>
    private readonly IMonitor Monitor;

    /// <summary>The sources for which an error was already logged.</summary>
    private readonly HashSet<string> LoggedErrors = [];


    /*********
    ** Public methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="monitor">Encapsulates logging to the console.</param>
    public SourceReader(IMonitor monitor)
    {
        this.Monitor = monitor;
    }

    /// <summary>Get the lines for a source, or nothing if it can't be read.</summary>
    /// <param name="source">A name which identifies the source in the log.</param>
    /// <param name="read">Read the source.</param>
    public FindLine[] Read(string source, Func<IEnumerable<FindLine>> read)
    {
        try
        {
            return read().ToArray();
        }
        catch (Exception ex)
        {
            if (this.LoggedErrors.Add(source))
                this.Monitor.Log($"Can't show where to find items from {source}, because its data couldn't be read. Technical details:\n{ex}", LogLevel.Warn);
            return [];
        }
    }
}
