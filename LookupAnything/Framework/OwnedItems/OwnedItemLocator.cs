using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Pathoschild.Stardew.Common;
using Pathoschild.Stardew.Common.Utilities;
using Pathoschild.Stardew.LookupAnything.Framework.ItemScanning;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Locations;
using StardewValley.Objects;
using StardewValley.TokenizableStrings;
using SObject = StardewValley.Object;

namespace Pathoschild.Stardew.LookupAnything.Framework.OwnedItems;

/// <summary>Finds out where scanned items are in the world.</summary>
/// <remarks>This caches info about the world, so it should only be used for one lookup.</remarks>
internal class OwnedItemLocator
{
    /*********
    ** Fields
    *********/
    /// <summary>The group key for items in an unknown location.</summary>
    private static readonly object UnknownLocationKey = new();

    /// <summary>The group key for items shared between Junimo Chests.</summary>
    private static readonly object JunimoChestsKey = new();

    /// <summary>The qualified IDs for items which use the preserved item ID field for something other than a flavor.</summary>
    private static readonly HashSet<string> ItemsWithoutFlavor =
    [
        "(O)463", // drum block (pitch)
        "(O)464", // flute block (pitch)
        "(BC)126" // alien rarecrow (worn hat)
    ];

    /// <summary>Provides utility methods for interacting with the game code.</summary>
    private readonly GameHelper GameHelper;

    /// <summary>The scan result for each owned item.</summary>
    private readonly Dictionary<Item, FoundItem> FoundItems = new(new ObjectReferenceComparer<Item>());

    /// <summary>The headings for locations which are inside a building.</summary>
    private readonly Dictionary<GameLocation, LocationHeading> InteriorHeadings;

    /// <summary>The buildings which can be used as landmarks in each location.</summary>
    private readonly Dictionary<GameLocation, (Building Building, Landmark Landmark)[]> LandmarksByLocation = new(new ObjectReferenceComparer<GameLocation>());


    /*********
    ** Public methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="gameHelper">Provides utility methods for interacting with the game code.</param>
    /// <param name="ownedItems">All items owned by the player, including any containers.</param>
    public OwnedItemLocator(GameHelper gameHelper, IEnumerable<FoundItem> ownedItems)
    {
        this.GameHelper = gameHelper;

        foreach (FoundItem found in ownedItems)
            this.FoundItems[found.Item] = found;

        this.InteriorHeadings = LocationHeading.ForInteriors(
            from location in CommonHelper.GetLocations()
            let building = location.ParentBuilding
            where building != null
            select (location, this.GetLocationName(location), this.GetInteriorPosition(building))
        );
    }

    /// <summary>Get the unique ID for an item's flavor, or <c>null</c> if it has none.</summary>
    /// <param name="item">The item to check.</param>
    public static string? GetFlavorId(Item item)
    {
        return item is SObject obj
            ? OwnedItemLocator.GetFlavorId(obj.QualifiedItemId, obj.GetPreservedItemId())
            : null;
    }

    /// <summary>Get the unique ID for an item's flavor, or <c>null</c> if it has none.</summary>
    /// <param name="qualifiedItemId">The qualified item ID.</param>
    /// <param name="preservedItemId">The preserved item ID set on the item, if any.</param>
    public static string? GetFlavorId(string qualifiedItemId, string? preservedItemId)
    {
        if (OwnedItemLocator.ItemsWithoutFlavor.Contains(qualifiedItemId))
            return null;

        return preservedItemId ?? (qualifiedItemId == "(O)340" ? SObject.WildHoneyPreservedId : null);
    }

    /// <summary>Get where an item is in the world.</summary>
    /// <param name="found">The item to locate.</param>
    public OwnedCopy Locate(FoundItem found)
    {
        OwnedCopy copy = this.LocateWithoutFlavor(found);

        return copy with
        {
            FlavorId = OwnedItemLocator.GetFlavorId(found.Item),
            FlavoredName = found.Item.DisplayName
        };
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get where an item is in the world, without its flavor info.</summary>
    /// <param name="found">The item to locate.</param>
    private OwnedCopy LocateWithoutFlavor(FoundItem found)
    {
        int count = found.Item.canStackWith(found.Item)
            ? found.GetCount()
            : 1;

        // find outermost item
        FoundItem root = found;
        while (root.Parent is Item parent && this.FoundItems.TryGetValue(parent, out FoundItem? foundParent))
        {
            if (parent is Chest { SpecialChestType: Chest.SpecialChestTypes.JunimoChest })
                return new OwnedCopy(count, OwnedGroupKind.SharedInventory, OwnedItemLocator.JunimoChestsKey, new LocationHeading(I18n.Item_OwnedPlaces_JunimoChests()));

            root = foundParent;
        }

        // carried
        if (found.IsInInventory)
            return new OwnedCopy(count, OwnedGroupKind.Carried, Game1.player, new LocationHeading(I18n.Item_OwnedPlaces_Carried()));

        // in world
        bool isRoot = object.ReferenceEquals(root, found);
        switch (root.Parent)
        {
            case Building building:
                return this.GetCopy(count, building.GetParentLocation(), building, this.GetBuildingName(building), this.GetTileArea(building));

            case NPC npc:
                return this.GetCopy(count, npc.currentLocation, npc, npc.displayName, this.GetTileArea(npc.Tile));

            case GameLocation location when this.GetFridgePosition(location, root.Item) is { } fridgePosition:
                return this.GetCopy(count, location, root.Item, I18n.Item_OwnedPlaces_Fridge(), fridgePosition != Point.Zero ? this.GetTileArea(fridgePosition.ToVector2()) : null);

            case GameLocation location when isRoot && this.IsSiloHay(location, found.Item):
                return this.GetCopy(count, location, null, I18n.Item_OwnedPlaces_Silos(), null);

            default:
                return this.GetCopy(
                    count: count,
                    location: root.Parent as GameLocation,
                    container: isRoot ? null : root.Item,
                    name: isRoot ? I18n.Item_OwnedPlaces_Placed() : root.Item.DisplayName,
                    tileArea: root.Item is SObject obj ? this.GetTileArea(obj.TileLocation) : null
                ) with
                {
                    Color = !isRoot && root.Item is Chest chest && chest.playerChoiceColor.Value != Color.Black
                        ? chest.playerChoiceColor.Value
                        : null
                };
        }
    }

    /// <summary>Get the info for an item in a location.</summary>
    /// <param name="count">The number of items.</param>
    /// <param name="location">The location containing the item, if known.</param>
    /// <param name="container">The outermost entity which contains the item, if any.</param>
    /// <param name="name">The display name for the container or how the item is stored.</param>
    /// <param name="tileArea">The tiles covered by the container or item, if known.</param>
    private OwnedCopy GetCopy(int count, GameLocation? location, object? container, string? name, Rectangle? tileArea)
    {
        return new OwnedCopy(count, OwnedGroupKind.Location, location ?? OwnedItemLocator.UnknownLocationKey, this.GetHeading(location))
        {
            Container = container,
            Name = !string.IsNullOrWhiteSpace(name) ? name : I18n.Generic_Unknown(),
            Position = location != null && tileArea.HasValue
                ? this.GetPosition(location, tileArea.Value, container as Building)
                : null,
            IsIndoors = location?.IsOutdoors is false
        };
    }

    /// <summary>Get whether an item represents the hay stored in the farm's silos.</summary>
    /// <param name="location">The location containing the item.</param>
    /// <param name="item">The item to check.</param>
    private bool IsSiloHay(GameLocation location, Item item)
    {
        return
            location is Farm
            && item is SObject { QualifiedItemId: "(O)178" } hay
            && !(location.objects.TryGetValue(hay.TileLocation, out SObject? placed) && object.ReferenceEquals(placed, hay));
    }

    /// <summary>Get the tile position of a house's built-in fridge, if that's what the item is.</summary>
    /// <param name="location">The location containing the item.</param>
    /// <param name="item">The item to check.</param>
    /// <returns>Returns the tile position (which is zero if the house has no kitchen), or <c>null</c> if the item isn't the fridge.</returns>
    private Point? GetFridgePosition(GameLocation location, Item item)
    {
        (Point position, Func<Point?>? getFromMap) = location switch
        {
            FarmHouse house when object.ReferenceEquals(house.fridge.Value, item) => (house.fridgePosition, house.GetFridgePositionFromMap),
            IslandFarmHouse house when object.ReferenceEquals(house.fridge.Value, item) => (house.fridgePosition, house.GetFridgePositionFromMap),
            _ => (Point.Zero, (Func<Point?>?)null)
        };
        if (getFromMap is null)
            return null;

        // the game may not cache the position until the player enters the house
        if (position == Point.Zero && location.map != null)
            position = getFromMap() ?? Point.Zero;
        return position;
    }

    /****
    ** Names
    ****/
    /// <summary>Get the heading for a location.</summary>
    /// <param name="location">The location, if known.</param>
    private LocationHeading GetHeading(GameLocation? location)
    {
        if (location is null)
            return new LocationHeading(I18n.Item_OwnedPlaces_UnknownLocation());

        return this.InteriorHeadings.TryGetValue(location, out LocationHeading? heading)
            ? heading
            : new LocationHeading(this.GetLocationName(location));
    }

    /// <summary>Get the display name for a location.</summary>
    /// <param name="location">The location.</param>
    private string GetLocationName(GameLocation location)
    {
        switch (location)
        {
            case Cabin cabin:
                return !string.IsNullOrWhiteSpace(cabin.owner?.Name)
                    ? I18n.Item_OwnedPlaces_CabinOwned(owner: cabin.owner.Name)
                    : I18n.Item_OwnedPlaces_Cabin();

            case Cellar:
                return this.GetCellarName(location);

            case IslandFarmHouse:
                return I18n.Item_OwnedPlaces_IslandFarmhouse();
        }

        if (location.Name == "SkullCave")
            return I18n.Item_OwnedPlaces_SkullCavernEntrance();

        string? name = location.GetDisplayName();
        if (string.IsNullOrWhiteSpace(name) && location.ParentBuilding != null)
            name = this.GetBuildingName(location.ParentBuilding);
        return !string.IsNullOrWhiteSpace(name)
            ? name
            : this.GameHelper.GetLocationDisplayName(location, null);
    }

    /// <summary>Get the display name for a cellar.</summary>
    /// <param name="location">The cellar location.</param>
    private string GetCellarName(GameLocation location)
    {
        // The first cellar is named 'Cellar', and any others are 'Cellar2' onwards.
        string suffix = location.Name.StartsWith("Cellar") ? location.Name["Cellar".Length..] : "";
        if (!int.TryParse(suffix, out int number))
            number = 1;

        var assignments = Game1.player.team.cellarAssignments;
        if (!assignments.TryGetValue(number, out long ownerId) || Game1.GetPlayer(ownerId) is not { } owner)
            return I18n.Item_OwnedPlaces_CellarUnused(number: number);

        return assignments.Count() > 1
            ? I18n.Item_OwnedPlaces_CellarOwned(owner: owner.Name)
            : I18n.Item_OwnedPlaces_Cellar();
    }

    /// <summary>Get the display name for a building.</summary>
    /// <param name="building">The building.</param>
    private string GetBuildingName(Building building)
    {
        string? name = TokenParser.ParseText(building.GetData()?.Name);
        return !string.IsNullOrWhiteSpace(name)
            ? name
            : building.buildingType.Value;
    }

    /****
    ** Positions
    ****/
    /// <summary>Get the position label for the building which contains an interior location.</summary>
    /// <param name="building">The building containing the location.</param>
    private PositionLabel? GetInteriorPosition(Building building)
    {
        GameLocation? location = building.GetParentLocation();

        return location != null
            ? this.GetPosition(location, this.GetTileArea(building), building, ignoreSameName: true)
            : null;
    }

    /// <summary>Get the position label for an entity.</summary>
    /// <param name="location">The location containing the entity.</param>
    /// <param name="tileArea">The tiles covered by the entity.</param>
    /// <param name="self">The building being labeled, if applicable.</param>
    /// <param name="ignoreSameName">Whether to ignore landmarks with the same name as the <paramref name="self"/> building.</param>
    private PositionLabel? GetPosition(GameLocation location, Rectangle tileArea, Building? self, bool ignoreSameName = false)
    {
        // use the field, since the property may reload the map
        if (location.map?.Layers.FirstOrDefault() is not { } layer)
            return null;

        Point mapSize = new(layer.LayerWidth, layer.LayerHeight);
        if (!location.IsOutdoors)
            return new PositionLabel.InArea(PositionLabeler.GetArea(tileArea, mapSize));

        string? ignoreName = ignoreSameName && self != null ? this.GetBuildingName(self) : null;
        return PositionLabeler.GetLabel(
            tileArea,
            this.GetLandmarks(location)
                .Where(p => !object.ReferenceEquals(p.Building, self) && p.Landmark.Name != ignoreName)
                .Select(p => p.Landmark),
            mapSize
        );
    }

    /// <summary>Get the buildings which can be used as landmarks in a location.</summary>
    /// <param name="location">The location to check.</param>
    private (Building Building, Landmark Landmark)[] GetLandmarks(GameLocation location)
    {
        if (!this.LandmarksByLocation.TryGetValue(location, out var landmarks))
        {
            this.LandmarksByLocation[location] = landmarks = location.buildings
                .Where(building => building is not PetBowl)
                .Select(building => (building, new Landmark(this.GetBuildingName(building), this.GetTileArea(building))))
                .ToArray();
        }

        return landmarks;
    }

    /// <summary>Get the tiles covered by a building.</summary>
    /// <param name="building">The building.</param>
    private Rectangle GetTileArea(Building building)
    {
        return new Rectangle(building.tileX.Value, building.tileY.Value, building.tilesWide.Value, building.tilesHigh.Value);
    }

    /// <summary>Get the area covered by a single tile.</summary>
    /// <param name="tile">The tile position.</param>
    private Rectangle GetTileArea(Vector2 tile)
    {
        return new Rectangle((int)tile.X, (int)tile.Y, 1, 1);
    }
}
