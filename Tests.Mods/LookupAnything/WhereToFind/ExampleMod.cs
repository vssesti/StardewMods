using System.Collections.Generic;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.GameData;
using StardewValley.GameData.Locations;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Adds made-up locations, a farm type, and a passive festival with fish, like another mod would.</summary>
internal static class ExampleMod
{
    /*********
    ** Public methods
    *********/
    /// <summary>Add the content to the loaded world.</summary>
    public static void Add()
    {
        // locations, which reuse the map of the mountains
        Game1.locationData["Example.Mod_Lake"] = new LocationData
        {
            DisplayName = "Example Lake",
            FishAreas = new()
            {
                ["North"] = new FishAreaData { DisplayName = "cold water", Position = new Rectangle(0, 0, 135, 15) },
                ["Rest"] = new FishAreaData()
            },
            Fish =
            [
                ExampleMod.Fish("(O)128", -100, 0.5f, p => p.FishAreaId = "North"),
                ExampleMod.Fish("(O)129", -90, 0.25f, p => p.Season = Season.Winter),
                ExampleMod.Fish("(O)130", -80, 0.5f, p => { p.FishAreaId = "Rest"; p.MinFishingLevel = 8; }),
                ExampleMod.Fish("(O)131", -70, 0.4f, p => p.BobberPosition = new Rectangle(44, 30, 10, 11)),
                ExampleMod.Fish("(O)132", -60, 0.2f, p => p.Condition = "WEATHER Here Rain Storm GreenRain"),
                ExampleMod.Fish("(O)136", -50, 0.5f, p => p.Condition = "IS_PASSIVE_FESTIVAL_OPEN Example.Mod_Festival"),
                ExampleMod.Fish("(O)137", -40, 0.1f, p => p.Condition = "PLAYER_HAS_MAIL Current Example.Mod_Mail"),
                ExampleMod.Fish("LOCATION_FISH Example.Mod_Island BOBBER_X BOBBER_Y WATER_DEPTH", -30, 0.5f),
                ExampleMod.Fish("(O)151", -25, 0.2f, p => p.ChanceModifiers = [new() { Id = "rain", Condition = "WEATHER Here Rain Storm GreenRain", Modification = QuantityModifier.ModificationType.Multiply, Amount = 2 }]),
                ExampleMod.Fish("LOCATION_FISH Example.Mod_Missing BOBBER_X BOBBER_Y WATER_DEPTH", -20, 0.1f)
            ]
        };
        Game1.locationData["Example.Mod_Island"] = new LocationData
        {
            DisplayName = "Example Island",
            Fish =
            [
                ExampleMod.Fish("(O)144", -100, 0.5f, p => p.Condition = "LOCATION_SEASON Here winter"),
                ExampleMod.Fish("(O)145", -90, 0.4f, p => p.Season = Season.Summer),
                ExampleMod.Fish("(O)146", -80, 0.5f, p => p.CanBeInherited = false)
            ]
        };
        Game1.locationData["Example.Mod_NotLoaded"] = new LocationData { DisplayName = "Example Ruins", Fish = [ExampleMod.Fish("(O)147", 0, 1)] };
        Game1.locationData["Example.Mod_FestivalMountain"] = new LocationData
        {
            Fish =
            [
                ExampleMod.Fish("(O)148", -100, 0.25f),
                ExampleMod.Fish("(O)147", -90, 0.5f, p => p.Condition = "WEATHER Here Rain Storm GreenRain")
            ]
        };
        foreach (string name in new[] { "Example.Mod_Lake", "Example.Mod_Island", "Example.Mod_FestivalMountain" })
            Game1.locations.Add(new GameLocation("Maps\\Mountain", name));
        GameLocation island = Game1.getLocationFromName("Example.Mod_Island");
        GameSetup.Set(typeof(GameLocation), island, "locationContextId", "Island"); // the game reads this from the map
        GameSetup.Set(typeof(GameLocation), island, "seasonOverride", new System.Lazy<Season?>(Season.Summer)); // and then caches the region's season

        // shared entry which only applies in some locations
        Game1.locationData["Default"].Fish.Add(ExampleMod.Fish("(O)330", -200, 0.1f, p => p.Condition = "LOCATION_NAME Here Town Mountain"));

        // passive festival
        DataLoader.PassiveFestivals(Game1.content)["Example.Mod_Festival"] = new PassiveFestivalData
        {
            DisplayName = "Example Festival",
            Season = Season.Summer,
            StartDay = 15,
            EndDay = 16,
            StartTime = 900,
            MapReplacements = new Dictionary<string, string> { ["Mountain"] = "Example.Mod_FestivalMountain" }
        };
    }

    /// <summary>Let the made-up island borrow fish from the beach, which has the valley's weather.</summary>
    public static void BorrowFromOtherRegion()
    {
        Game1.locationData["Example.Mod_Island"].Fish.Add(ExampleMod.Fish("LOCATION_FISH Beach BOBBER_X BOBBER_Y WATER_DEPTH", -70, 0.5f, p => p.IgnoreFishDataRequirements = false));
    }

    /// <summary>Use a made-up farm type which borrows fish, and sometimes uses another location's fish instead.</summary>
    public static void AddFarm()
    {
        Game1.whichFarm = Farm.mod_layout;
        Game1.whichModFarm = new ModFarmType { Id = "Example.Mod_Farm", MapName = "Farm_Fishing" };
        Game1.locationData["Farm_Example.Mod_Farm"] = new LocationData
        {
            DisplayName = "Example Farm",
            Fish =
            [
                ExampleMod.Fish("(O)149", -100, 0.5f, p => p.PlayerPosition = new Rectangle(0, 0, 40, 65)),
                ExampleMod.Fish("LOCATION_FISH Example.Mod_Island BOBBER_X BOBBER_Y WATER_DEPTH", -90, 0.5f)
            ]
        };

        Farm farm = new("Maps\\Farm_Fishing", "Farm");
        farm.map.Properties["FarmFishLocationOverride"] = "Sewer 0.4";
        Game1.locations.Remove(Game1.getLocationFromName("Farm"));
        Game1.locations.Insert(0, farm);
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get an entry for a fish which ignores its usual requirements.</summary>
    private static SpawnFishData Fish(string itemId, int precedence, float chance, System.Action<SpawnFishData>? edit = null)
    {
        SpawnFishData spawn = new() { Id = itemId, ItemId = itemId, Precedence = precedence, Chance = chance, IgnoreFishDataRequirements = true };
        edit?.Invoke(spawn);
        return spawn;
    }
}
