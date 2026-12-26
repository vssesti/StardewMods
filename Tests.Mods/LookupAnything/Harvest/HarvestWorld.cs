using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Pathoschild.Stardew.LookupAnything;
using Pathoschild.Stardew.LookupAnything.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.Fields;
using Pathoschild.Stardew.LookupAnything.Framework.Lookups;
using Pathoschild.Stardew.LookupAnything.Framework.Lookups.Items;
using Pathoschild.Stardew.LookupAnything.Framework.Models;
using Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;
using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData.Crops;
using StardewValley.Locations;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.Harvest;

/// <summary>Plants crops with the game's own code, and gets what the lookup window shows for them.</summary>
internal static class HarvestWorld
{
    /*********
    ** Fields
    *********/
    /// <summary>The unqualified item ID of the seed for the made-up crop.</summary>
    public const string TestSeed = "Example.Mod_Seeds";

    /// <summary>The tile on which to plant crops.</summary>
    private static readonly Vector2 Tile = new(5, 5);

    /// <summary>The mod's own provider for item and crop lookups.</summary>
    private static ItemLookupProvider Provider = null!; // set in Reset


    /*********
    ** Accessors
    *********/
    /// <summary>The player's farm.</summary>
    public static Farm Farm { get; private set; } = null!; // set in Reset


    /*********
    ** Public methods
    *********/
    /// <summary>Start again with a new player on an empty farm, on the first day of the game.</summary>
    public static void Reset()
    {
        GameSetup.Reset();
        Game1.cropData.Remove(HarvestWorld.TestSeed);
        HarvestWorld.Farm = new Farm { IsOutdoors = true };
        GameSetup.Set(typeof(GameLocation), HarvestWorld.Farm, "name", new Netcode.NetString("Farm"));
        Game1.locations.Add(HarvestWorld.Farm);
        Game1.locations.Add(new CommunityCenter("CommunityCenter")); // needed for the bundles which need an item
        HarvestWorld.SetDate(Season.Spring, 1);
        HarvestWorld.SetLocation(HarvestWorld.Farm);
        HarvestWorld.Provider = HarvestWorld.CreateProvider();
    }

    /// <summary>Set today's date.</summary>
    /// <param name="season">The season.</param>
    /// <param name="day">The day of month.</param>
    /// <param name="year">The year.</param>
    public static void SetDate(Season season, int day, int year = 1)
    {
        Game1.season = season;
        Game1.dayOfMonth = day;
        Game1.year = year;
    }

    /// <summary>Set the player's location.</summary>
    /// <param name="location">The location.</param>
    public static void SetLocation(GameLocation location)
    {
        Game1.currentLocation = Game1.player.currentLocation = location;
    }

    /// <summary>Create an empty location.</summary>
    /// <param name="isOutdoors">Whether it's outdoors.</param>
    /// <param name="contextId">The ID of its region, which can have its own season.</param>
    /// <param name="isGreenhouse">Whether crops ignore the season there.</param>
    public static GameLocation CreateLocation(bool isOutdoors, string contextId = "Default", bool isGreenhouse = false)
    {
        return new GameLocation { IsOutdoors = isOutdoors, locationContextId = contextId, IsGreenhouse = isGreenhouse };
    }

    /// <summary>Add the made-up crop.</summary>
    /// <param name="growthDays">The number of days until the first harvest.</param>
    /// <param name="regrowDays">The number of days between harvests, or -1 if it's harvested once.</param>
    /// <param name="harvestItemId">The unqualified ID of the item it produces.</param>
    /// <param name="seasons">The seasons in which it grows.</param>
    public static void AddTestCrop(int growthDays, int regrowDays, string harvestItemId, params Season[] seasons)
    {
        Game1.cropData[HarvestWorld.TestSeed] = new CropData { DaysInPhase = [growthDays], RegrowDays = regrowDays, Seasons = [.. seasons], HarvestItemId = harvestItemId };
    }

    /// <summary>Plant a seed in the ground.</summary>
    /// <param name="seedId">The unqualified item ID of the seed.</param>
    /// <param name="location">The location, or <c>null</c> for the farm.</param>
    /// <param name="fertilizer">The unqualified item ID of the fertilizer, if any.</param>
    /// <param name="nearWater">Whether the soil counts as near water.</param>
    public static HoeDirt Plant(string seedId, GameLocation? location = null, string? fertilizer = null, bool nearWater = false)
    {
        location ??= HarvestWorld.Farm;
        HoeDirt soil = new(HoeDirt.watered, location) { Tile = HarvestWorld.Tile };
        location.terrainFeatures.Remove(HarvestWorld.Tile);
        location.terrainFeatures.Add(HarvestWorld.Tile, soil);
        HarvestWorld.PlantIn(soil, seedId, location, fertilizer, nearWater);
        return soil;
    }

    /// <summary>Plant a seed in a garden pot.</summary>
    /// <param name="seedId">The unqualified item ID of the seed.</param>
    /// <param name="location">The location.</param>
    public static IndoorPot PlantInPot(string seedId, GameLocation location)
    {
        IndoorPot pot = new(HarvestWorld.Tile) { Location = location };
        location.objects.Remove(HarvestWorld.Tile);
        location.objects.Add(HarvestWorld.Tile, pot);
        HarvestWorld.PlantIn(pot.hoeDirt.Value, seedId, location, null, false);
        return pot;
    }

    /// <summary>Get the rows which the lookup window shows for an item, like a seed in the inventory.</summary>
    /// <param name="itemId">The qualified item ID.</param>
    public static Dictionary<string, string> LookUpItem(string itemId)
    {
        return HarvestWorld.GetRows(HarvestWorld.Provider.GetSubjectFor(ItemRegistry.Create(itemId), null)!);
    }

    /// <summary>Get the rows which the lookup window shows for whatever is planted in the ground.</summary>
    /// <param name="location">The location, or <c>null</c> for the farm.</param>
    public static Dictionary<string, string> LookUpCrop(GameLocation? location = null)
    {
        ITarget target = HarvestWorld.Provider.GetTargets(location ?? HarvestWorld.Farm, HarvestWorld.Tile).Single();
        return HarvestWorld.GetRows(target.GetSubject()!);
    }

    /// <summary>Get the rows which the lookup window shows for the crop in a garden pot, after clicking its link.</summary>
    /// <param name="location">The location.</param>
    public static Dictionary<string, string> LookUpPotCrop(GameLocation location)
    {
        ITarget target = HarvestWorld.Provider.GetTargets(location, HarvestWorld.Tile).Single();
        LinkField link = target.GetSubject()!.GetData().OfType<LinkField>().First(p => p.Label == I18n.Item_Contents());
        link.TryGetLinkAt(0, 0, out ISubject? subject);
        return HarvestWorld.GetRows(subject!);
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Plant a seed in existing soil.</summary>
    private static void PlantIn(HoeDirt soil, string seedId, GameLocation location, string? fertilizer, bool nearWater)
    {
        soil.fertilizer.Value = fertilizer;
        soil.crop = new Crop(seedId, (int)HarvestWorld.Tile.X, (int)HarvestWorld.Tile.Y, location);
        soil.nearWaterForPaddy.Value = nearWater ? 1 : 0;
        soil.applySpeedIncreases(Game1.player);
    }

    /// <summary>Create the mod's own provider for item and crop lookups.</summary>
    private static ItemLookupProvider CreateProvider()
    {
        Metadata metadata = JsonConvert.DeserializeObject<Metadata>(File.ReadAllText(GameSetup.GetModFile("assets/data.json")), new StringEnumConverter())!;
        GameHelper gameHelper = new(metadata, new TestMonitor([]), ItemSubjectTests.Stub.Create<IModRegistry>(), ItemSubjectTests.Stub.Create<IReflectionHelper>());
        GameSetup.Set(typeof(GameHelper), gameHelper, "Recipes", new Lazy<RecipeModel[]>([])); // reading the recipes needs the game's menus

        return new ItemLookupProvider(new TestMonitor([]), ItemSubjectTests.Stub.Create<IReflectionHelper>(), gameHelper, () => new ModConfig(), ItemSubjectTests.Stub.Create<ISubjectRegistry>());
    }

    /// <summary>Get the visible text rows by label.</summary>
    /// <param name="subject">The subject to show.</param>
    private static Dictionary<string, string> GetRows(ISubject subject)
    {
        return subject.GetData()
            .Where(field => field.HasValue && field.Value != null)
            .ToDictionary(field => field.Label, field => string.Concat(field.Value!.Select(p => p.Text)));
    }
}
