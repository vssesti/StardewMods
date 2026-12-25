using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.TokenizableStrings;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>Names the parts of a location's water.</summary>
internal class PlaceNames
{
    /*********
    ** Fields
    *********/
    /// <summary>The location's ID in the data.</summary>
    private readonly string LocationId;

    /// <summary>Whether its fishing areas should be used as names.</summary>
    private readonly bool UseAreas;

    /// <summary>The map size.</summary>
    private readonly Vector2 MapSize;


    /*********
    ** Accessors
    *********/
    /// <summary>The location's display name.</summary>
    public string Location { get; }


    /*********
    ** Public methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="location">The location.</param>
    /// <param name="useAreas">Whether its fishing areas should be used as names.</param>
    /// <param name="mapWidth">The width of the map in tiles.</param>
    /// <param name="mapHeight">The height of the map in tiles.</param>
    public PlaceNames(GameLocation location, bool useAreas, int mapWidth, int mapHeight)
    {
        this.LocationId = PlaceNames.GetLocationId(location);
        this.UseAreas = useAreas;
        this.MapSize = new Vector2(mapWidth, mapHeight);
        this.Location = PlaceNames.GetLocationName(location);
    }

    /// <summary>Get the display name for a location.</summary>
    /// <param name="location">The location.</param>
    public static string GetLocationName(GameLocation location)
    {
        string id = PlaceNames.GetLocationId(location);
        string name = new DataParser().GetLocationDisplayName(id, location.GetData());
        if (name != id)
            return name;

        // locations without a name in the data
        name = id switch
        {
            "BoatTunnel" => I18n.Item_WhereToFind_Place_BoatTunnel(),
            "IslandFarmCave" => I18n.Item_WhereToFind_Place_IslandFarmCave(),
            _ => location.ParentBuilding is Building building ? TokenParser.ParseText(building.GetData()?.Name) : ""
        };
        return !string.IsNullOrWhiteSpace(name)
            ? name
            : id;
    }

    /// <summary>Get the names for each part of a location's water.</summary>
    /// <param name="parts">The parts to name, each split into the areas which give the same catches.</param>
    /// <returns>Returns one or more names for each part.</returns>
    public string[][] GetForParts(FishingPlaces.Water[][] parts)
    {
        if (parts.Length == 1 && !this.LocationId.StartsWith("Farm_"))
            return [[this.Location]];

        // get area names, unless different parts have the same one
        string?[][] names = parts.Select(part => part.Select(area => this.UseAreas ? this.GetAreaName(area.AreaId) : null).ToArray()).ToArray();
        HashSet<string?> duplicates = names.SelectMany(p => p.Distinct()).GroupBy(p => p).Where(p => p.Count() > 1).Select(p => p.Key).ToHashSet();

        // use the direction of the largest area without a name
        return parts
            .Select((part, i) =>
            {
                List<string> result = names[i].Where(name => name != null && !duplicates.Contains(name)).Distinct().ToList()!;
                int unnamed = Array.FindIndex(names[i], name => name is null || duplicates.Contains(name));
                if (unnamed != -1)
                    result.Add(this.GetDirectionName(part[unnamed]));
                return result.ToArray();
            })
            .ToArray();
    }

    /// <summary>Get the name for a special spot.</summary>
    /// <param name="area">The tile area in the data.</param>
    /// <param name="isPlayerArea">Whether this is where the player must stand, instead of where the bobber must be.</param>
    /// <param name="water">The water in this spot.</param>
    public string GetForSpot(Rectangle area, bool isPlayerArea, FishingPlaces.Water water)
    {
        return (this.LocationId, isPlayerArea, area.X, area.Y) switch
        {
            ("Beach", true, 82, 0) => I18n.Location_Beach_EastPier(locationName: this.Location),
            ("Forest", true, 58, 87) => I18n.Location_Forest_IslandTip(locationName: this.Location),
            ("Forest", false, 51, 100) => this.GetPartName(I18n.Item_WhereToFind_Part_Waterfall()),
            ("Town", true, 0, 0) => I18n.Location_Town_NorthmostBridge(locationName: this.Location),
            _ => this.GetDirectionName(water)
        };
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get a location's ID in the data.</summary>
    /// <param name="location">The location.</param>
    private static string GetLocationId(GameLocation location)
    {
        return location is Farm
            ? $"Farm_{Game1.GetFarmTypeKey()}"
            : location.Name;
    }

    /// <summary>Get the display name for a fishing area, if it has one.</summary>
    /// <param name="areaId">The area's ID in the data.</param>
    private string? GetAreaName(string? areaId)
    {
        if (areaId is null)
            return null;

        // from this mod
        string? part = (this.LocationId, areaId) switch
        {
            ("Desert", "BottomPond") => I18n.Item_WhereToFind_Part_SouthPond(),
            ("Farm_Beach", "Ocean") => I18n.Item_WhereToFind_Part_Ocean(),
            ("Town", "Fountain") => I18n.Item_WhereToFind_Part_Fountain(),
            ("Town", "River") => I18n.Item_WhereToFind_Part_River(),
            _ => null
        };
        if (part != null)
            return this.GetPartName(part);

        // from the texts for other rows
        string name = I18n.GetByKey($"location.{this.LocationId}.{areaId}", new { locationName = this.Location }).UsePlaceholder(false);
        if (!string.IsNullOrWhiteSpace(name))
            return name;

        // from the data
        name = TokenParser.ParseText(GameLocation.GetData(this.LocationId)?.FishAreas?.GetValueOrDefault(areaId)?.DisplayName);
        return !string.IsNullOrWhiteSpace(name)
            ? this.GetPartName(name)
            : null;
    }

    /// <summary>Get a name based on the direction of some water on the map.</summary>
    /// <param name="water">The water to name.</param>
    private string GetDirectionName(FishingPlaces.Water water)
    {
        int column = Math.Clamp((int)(water.Middle.X / this.MapSize.X * 3), 0, 2);
        int row = Math.Clamp((int)(water.Middle.Y / this.MapSize.Y * 3), 0, 2);

        return this.GetPartName((column, row) switch
        {
            (0, 0) => I18n.Item_WhereToFind_Part_Northwest(),
            (1, 0) => I18n.Item_WhereToFind_Part_North(),
            (2, 0) => I18n.Item_WhereToFind_Part_Northeast(),
            (0, 1) => I18n.Item_WhereToFind_Part_West(),
            (1, 1) => I18n.Item_WhereToFind_Part_Center(),
            (2, 1) => I18n.Item_WhereToFind_Part_East(),
            (0, 2) => I18n.Item_WhereToFind_Part_Southwest(),
            (1, 2) => I18n.Item_WhereToFind_Part_South(),
            _ => I18n.Item_WhereToFind_Part_Southeast()
        });
    }

    /// <summary>Get the display name for a part of the location.</summary>
    /// <param name="part">The part's display name.</param>
    private string GetPartName(string part)
    {
        return I18n.Location_FishArea(locationName: this.Location, areaName: part);
    }
}
