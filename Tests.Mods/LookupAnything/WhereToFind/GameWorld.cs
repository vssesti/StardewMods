using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.GameData;
using StardewValley.GameData.Locations;
using StardewValley.Locations;
using StardewValley.Network;
using StardewValley.Objects;
using StardewValley.Tools;
using SObject = StardewValley.Object;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Loads the game's locations with their real maps, and prepares the player and date for fishing.</summary>
internal static class GameWorld
{
    /*********
    ** Fields
    *********/
    /// <summary>The farm types.</summary>
    public static readonly string[] FarmTypes = ["Standard", "Riverland", "Forest", "Hilltop", "Wilderness", "FourCorners", "Beach", "MeadowlandsFarm"];

    /// <summary>The loaded locations, except the farm. They're only loaded once, since that's slow.</summary>
    private static GameLocation[]? Locations;

    /// <summary>The loaded farms by type.</summary>
    private static readonly Dictionary<string, Farm> Farms = [];


    /*********
    ** Public methods
    *********/
    /// <summary>Load every location which exists in a new save.</summary>
    /// <param name="farmType">The player's farm type.</param>
    public static void Load(string farmType = "Riverland")
    {
        Game1.player.farmName.Value = "Sunny";

        // set farm type
        Game1.whichFarm = Array.IndexOf(GameWorld.FarmTypes, farmType);
        Game1.whichModFarm = null;
        string map;
        if (Game1.whichFarm == Farm.mod_layout)
        {
            Game1.whichModFarm = DataLoader.AdditionalFarms(Game1.content).Single(p => p.Id == farmType);
            map = Game1.whichModFarm.MapName;
        }
        else
            map = Farm.getMapNameFromTypeInt(Game1.whichFarm);

        // load locations
        GameWorld.Unload();
        if (!GameWorld.Farms.TryGetValue(farmType, out Farm? farm))
            GameWorld.Farms[farmType] = farm = new Farm($"Maps\\{map}", "Farm");
        Game1.locations.Add(farm);
        GameWorld.Locations ??= Game1.locationData
            .Where(p => p.Value.CreateOnLoad != null && p.Key != "Farm")
            .Select(p => Game1.CreateGameLocation(p.Key))
            .ToArray();
        foreach (GameLocation location in GameWorld.Locations)
            Game1.locations.Add(location);

        // reset the parts which tests can change
        ((IslandSouthEast)Game1.getLocationFromName("IslandSouthEast")).fishedWalnut.Value = false;
        ((IslandNorth)Game1.getLocationFromName("IslandNorth")).bridgeFixed.Value = false;
        GameWorld.SetWeather("Default", false);
        GameWorld.SetWeather("Island", false);
        GameWorld.SetWeather("Desert", false);
        GameWorld.SetLocation("FarmHouse");
        GameWorld.FindIslandWalnuts(5);
    }

    /// <summary>Add an entry which the game tries before any other catch.</summary>
    /// <param name="locationId">The location ID in the data.</param>
    /// <param name="itemId">The item ID or query.</param>
    /// <param name="chance">The chance to catch it.</param>
    /// <param name="edit">Change the entry, if needed.</param>
    public static void AddFish(string locationId, string? itemId, float chance, Action<SpawnFishData>? edit = null)
    {
        SpawnFishData spawn = new() { Id = $"Example.Mod_{itemId}", ItemId = itemId, Chance = chance, Precedence = -5000, IgnoreFishDataRequirements = true };
        edit?.Invoke(spawn);
        (Game1.locationData[locationId].Fish ??= []).Add(spawn);
    }

    /// <summary>Remove every location.</summary>
    public static void Unload()
    {
        Game1.locations.Clear();
        Game1._locationLookup.Clear();
        Game1.currentLocation = null;
    }

    /// <summary>Set the player's location.</summary>
    /// <param name="name">The location name.</param>
    public static GameLocation SetLocation(string name)
    {
        return Game1.currentLocation = Game1.player.currentLocation = Game1.getLocationFromName(name) ?? throw new InvalidOperationException($"There's no location named '{name}'.");
    }

    /// <summary>Set whether it's raining in a region.</summary>
    /// <param name="contextId">The region ID.</param>
    /// <param name="isRaining">Whether it's raining.</param>
    public static void SetWeather(string contextId, bool isRaining)
    {
        LocationWeather weather = Game1.netWorldState.Value.GetWeatherForLocation(contextId);
        weather.IsRaining = isRaining;
        weather.Weather = isRaining ? Game1.weather_rain : Game1.weather_sunny;
        if (contextId == "Default")
            Game1.isRaining = isRaining;
    }

    /// <summary>Set the date, time, and passive festivals.</summary>
    /// <param name="season">The season.</param>
    /// <param name="day">The day of month.</param>
    /// <param name="time">The time of day.</param>
    public static void SetDate(Season season, int day, int time)
    {
        Game1.season = season;
        Game1.dayOfMonth = day;
        Game1.timeOfDay = time;

        ISet<string> active = Game1.netWorldState.Value.ActivePassiveFestivals;
        active.Clear();
        foreach ((string id, PassiveFestivalData festival) in DataLoader.PassiveFestivals(Game1.content))
        {
            if (festival.Season == season && day >= festival.StartDay && day <= festival.EndDay)
                active.Add(id);
        }
    }

    /// <summary>Set how many Golden Walnuts were found by fishing anywhere on Ginger Island.</summary>
    /// <param name="count">The number of walnuts.</param>
    public static void FindIslandWalnuts(int count)
    {
        Game1.player.team.limitedNutDrops["IslandFishing"] = count;
    }

    /// <summary>Let the player hold a fishing rod.</summary>
    /// <param name="options">The bait and tackle to add, like "magic bait", "bait 774", "target 143", "curiosity lure", or "training rod".</param>
    public static FishingRod HoldRod(params string[] options)
    {
        FishingRod rod = options.Contains("training rod")
            ? ItemRegistry.Create<FishingRod>("(T)TrainingRod")
            : new FishingRod(3);
        rod.isFishing = true;
        Game1.player.Items.Clear();
        Game1.player.Items.Add(rod);
        Game1.player.CurrentToolIndex = 0;
        Game1.player.buffs.Dirty = true; // the game does this when the player holds another tool

        foreach (string option in options)
        {
            string id = option.Split(' ')[^1];
            switch (option)
            {
                case "magic bait":
                    rod.attachments[0] = ItemRegistry.Create<SObject>("(O)908");
                    break;

                case "curiosity lure":
                    rod.attachments[1] = ItemRegistry.Create<SObject>("(O)856");
                    break;

                case var _ when option.StartsWith("bait "):
                    rod.attachments[0] = ItemRegistry.Create<SObject>("(O)" + id);
                    break;

                case var _ when option.StartsWith("target "):
                    rod.attachments[0] = ItemRegistry.GetObjectTypeDefinition().CreateFlavoredBait(ItemRegistry.Create<SObject>("(O)" + id));
                    break;

                case "training rod":
                    break;

                default:
                    throw new NotSupportedException($"Unknown option '{option}'.");
            }
        }
        return rod;
    }
}
