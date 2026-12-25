using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.GameData.Locations;
using StardewValley.Locations;
using StardewValley.Tools;
using xTile.Layers;
using xTile.ObjectModel;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>Finds the places outside the mines where the player can fish, and the deepest water in each one.</summary>
internal class FishingPlaces
{
    /*********
    ** Fields
    *********/
    /// <summary>The shortest and longest distance in tiles between the player and the bobber, for a player with fishing level 4.</summary>
    /// <remarks>Derived from <see cref="FishingRod"/>.<c>getAddedDistance</c> and <see cref="FishingRod.tickUpdate"/>.</remarks>
    private static readonly (int Min, int Max) CastDistance = (2, 6);

    /// <summary>The pool on Ginger Island which gives nothing except a Golden Walnut.</summary>
    /// <remarks>Derived from <see cref="IslandSouthEast.getFish"/>.</remarks>
    private static readonly Rectangle StarShapedPool = new(18, 20, 3, 3);

    /// <summary>Reads sources, and skips the ones which can't be read.</summary>
    private readonly SourceReader Reader;

    /// <summary>The places which were already found.</summary>
    private FishingPlace[] Cache = [];

    /// <summary>The game state for which the places were found.</summary>
    private object? CacheKey;

    /// <summary>The farm for which the places were found.</summary>
    private GameLocation? CacheFarm;


    /*********
    ** Public methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="reader">Reads sources, and skips the ones which can't be read.</param>
    public FishingPlaces(SourceReader reader)
    {
        this.Reader = reader;
    }

    /// <summary>Get every place in the loaded locations.</summary>
    /// <remarks>Reading the maps is slow, so this only happens once per day unless the locations or their data change.</remarks>
    public FishingPlace[] GetAll()
    {
        GameLocation? farm = Game1.getLocationFromName("Farm");
        object key = (Game1.game1, Game1.uniqueIDForThisGame, Game1.Date.TotalDays, LocalizedContentManager.CurrentLanguageCode, Game1.locations.Count, Game1.locationData);
        if (!key.Equals(this.CacheKey) || !object.ReferenceEquals(farm, this.CacheFarm)) // the game considers locations equal if they have the same name, even if the save was reloaded
        {
            this.Cache = this.Find().ToArray();
            this.CacheFarm = farm;
            this.CacheKey = key;
        }

        return this.Cache;
    }

    /// <summary>Get the location whose fish are caught in another location with some chance, if any.</summary>
    /// <param name="location">The location where the player is fishing.</param>
    /// <remarks>Derived from <see cref="Farm.getFish"/>.</remarks>
    public static (string LocationId, float Chance)? GetFishOverride(GameLocation location)
    {
        if (location is not Farm)
            return null;

        string[] fields = location.GetMapPropertySplitBySpaces("FarmFishLocationOverride");
        return ArgUtility.TryGet(fields, 0, out string locationId, out _) && ArgUtility.TryGetFloat(fields, 1, out float chance, out _) && chance > 0 && Game1.getLocationFromName(locationId) is { } other && other != location
            ? (locationId, Math.Min(chance, 1))
            : null;
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Find every place in the loaded locations.</summary>
    private IEnumerable<FishingPlace> Find()
    {
        PassiveFestival[] festivals = PassiveFestival.GetAll().ToArray();
        List<GameLocation> locations = [];
        Utility.ForEachLocation(location =>
        {
            locations.Add(location);
            return true;
        });
        Dictionary<string, (PassiveFestival Festival, int OpenTime)> onlyInFestival = FishingPlaces.GetFestivalLocations(festivals, locations);

        foreach (GameLocation location in locations)
        {
            string id = location.Name;
            (PassiveFestival? festival, int openTime) = onlyInFestival.GetValueOrDefault(id, (null!, TimeRange.DayStart));
            GameLocation named = location;
            foreach (PassiveFestival other in festivals)
            {
                foreach ((string replacedId, string newId) in other.GetReplacedLocations())
                {
                    if (newId == id)
                    {
                        festival = other;
                        named = Game1.getLocationFromName(replacedId) ?? location;
                    }
                }
            }
            PassiveFestival[] replacedBy = festivals.Where(p => p.GetReplacedLocations().Any(replaced => replaced.Key == id && replaced.Value != id)).ToArray();

            FishingPlace[]? places = this.Reader.TryRead($"fishing in location '{location.NameOrUniqueName}'", () => FishingPlaces.FindIn(location, named)
                .Select(place => place with { Festival = festival, ReplacedBy = replacedBy, OpenTime = openTime })
                .ToArray()
            );
            foreach (FishingPlace place in places ?? [])
                yield return place;
        }
    }

    /// <summary>Get the locations which can only be entered from a location that exists during a passive festival, like the submarine in the Night Market.</summary>
    /// <param name="festivals">The passive festivals.</param>
    /// <param name="locations">Every location.</param>
    /// <returns>Returns the festival for each location's name, and the time when the player can enter it.</returns>
    private static Dictionary<string, (PassiveFestival Festival, int OpenTime)> GetFestivalLocations(PassiveFestival[] festivals, IReadOnlyCollection<GameLocation> locations)
    {
        // get doors in festival locations
        Dictionary<string, (PassiveFestival, int)> found = [];
        HashSet<string> festivalIds = [];
        foreach (PassiveFestival festival in festivals)
        {
            foreach ((string replacedId, string newId) in festival.GetReplacedLocations())
            {
                if (newId == replacedId || Game1.getLocationFromName(newId) is not { map: not null } location)
                    continue;

                festivalIds.Add(newId);
                foreach ((string locationId, int openTime) in FishingPlaces.GetDoors(location))
                    found.TryAdd(locationId, (festival, openTime));
            }
        }
        if (found.Count == 0)
            return found;

        // ignore locations which can be entered from anywhere else
        foreach (GameLocation location in locations)
        {
            if (location.map is null || festivalIds.Contains(location.Name) || found.ContainsKey(location.Name))
                continue;

            foreach ((string locationId, _) in FishingPlaces.GetDoors(location))
                found.Remove(locationId);
            foreach (Warp warp in location.warps)
                found.Remove(warp.TargetName);
        }
        return found;
    }

    /// <summary>Get the doors in a location which lead to another one.</summary>
    /// <param name="location">The location which has the doors.</param>
    private static IEnumerable<(string LocationId, int OpenTime)> GetDoors(GameLocation location)
    {
        if (location.map.GetLayer("Buildings") is not { } layer)
            yield break;

        for (int x = 0; x < layer.LayerWidth; x++)
        {
            for (int y = 0; y < layer.LayerHeight; y++)
            {
                if (layer.Tiles[x, y] is not { } tile || !(tile.Properties.TryGetValue("Action", out PropertyValue? property) || tile.TileIndexProperties.TryGetValue("Action", out property)))
                    continue;

                string[] action = ArgUtility.SplitBySpace(property?.ToString());
                switch (ArgUtility.Get(action, 0))
                {
                    case "LockedDoorWarp" when ArgUtility.TryGetInt(action, 4, out int openTime, out _):
                        yield return (action[3], openTime);
                        break;

                    case "Warp" when action.Length > 3:
                        yield return (action[3], TimeRange.DayStart);
                        break;
                }
            }
        }
    }

    /// <summary>Find the places in a location.</summary>
    /// <param name="location">The location to check.</param>
    /// <param name="named">The location after which to name the places.</param>
    private static IEnumerable<FishingPlace> FindIn(GameLocation location, GameLocation named)
    {
        if (location.map?.Layers.FirstOrDefault() is not { } layer)
            yield break;

        // get the limits in the data
        List<Func<Vector2, object?>> splitters = [tile => named.TryGetFishAreaForTile(tile, out string? areaId, out _) ? areaId : null];
        List<Rectangle> bobberSpots = [];
        List<(SpawnFishData Entry, SpawnFishData Limits, GameLocation? Location)> spotEntries = [];
        bool usesAreas = false;
        string[] sources = FishingPlaces.GetFishOverride(location) is { } fishOverride
            ? [location.Name, fishOverride.LocationId]
            : [location.Name];
        foreach (string id in sources)
            AddLimits(id, id == location.Name ? location : Game1.getLocationFromName(id), null, tile => tile, isSameTile: true, []);

        // group water by the entries which apply there
        Water?[,] water = new Water?[layer.LayerWidth, layer.LayerHeight];
        Dictionary<string, Water> groups = [];
        for (int y = 0; y < layer.LayerHeight; y++)
        {
            for (int x = 0; x < layer.LayerWidth; x++)
            {
                if (!FishingPlaces.IsFishable(location, x, y))
                    continue;

                Vector2 tile = new(x, y);
                object?[] parts = splitters.Select(get => get(tile)).ToArray();
                string key = string.Join('\n', parts);
                if (!groups.TryGetValue(key, out Water? group))
                    groups[key] = group = new Water(AreaId: parts[0] as string, Spots: bobberSpots.Count(p => p.Contains(x, y)));
                group.Add(tile, () => FishingRod.distanceToLand(x, y, location));
                water[x, y] = group;
            }
        }
        if (groups.Count == 0)
            yield break;

        // get the parts of the water where the same entries apply, except special spots
        LocationClimate climate = LocationClimate.Get(location);
        int minSpots = groups.Values.Min(p => p.Spots); // usually zero, unless the spots cover all water
        Water[][] areas = groups.Values
            .Where(p => p.Spots == minSpots)
            .GroupBy(group => string.Join('\n', sources.Select(id => GetSignature(id, id == location.Name ? location : Game1.getLocationFromName(id), group.Tile, []))))
            .Select(group => group.OrderByDescending(p => p.Count).ToArray())
            .ToArray();
        PlaceNames names = new(named, usesAreas || named != location, layer.LayerWidth, layer.LayerHeight);
        string[][] partNames = names.GetForParts(areas);
        for (int i = 0; i < areas.Length; i++)
        {
            Water deepest = areas[i].MaxBy(p => p.Depth)!;
            yield return new FishingPlace(new FishingTile(location, deepest.Tile, null), deepest.Depth, climate, new FishingArea(names.Location, partNames[i], i, areas.Length), Size: areas[i].Sum(p => p.Count));
        }

        // get special spots
        foreach (var spot in spotEntries.GroupBy(p => (p.Limits.PlayerPosition, p.Limits.BobberPosition, p.Limits.FishAreaId, p.Location)))
        {
            (Rectangle? playerArea, Rectangle? bobberArea, string? areaId, GameLocation? areaLocation) = spot.Key;
            Water? best = null;
            Point? bestPlayer = null;
            Water all = new(null, 0);
            foreach ((Vector2 tile, Point? player) in GetSpotTiles(playerArea))
            {
                Water group = water[(int)tile.X, (int)tile.Y]!;
                if (bobberArea?.Contains((int)tile.X, (int)tile.Y) == false)
                    continue;
                if (areaId != null && !(areaLocation?.TryGetFishAreaForTile(tile, out string? tileAreaId, out _) == true && tileAreaId == areaId))
                    continue;

                int depth = FishingRod.distanceToLand((int)tile.X, (int)tile.Y, location);
                all.Add(tile, () => depth);
                if (best is null || group.Spots < best.Spots || (group.Spots == best.Spots && depth > best.Depth)) // prefer water where no other spot gets in the way
                {
                    best = new Water(group.AreaId, group.Spots);
                    best.Add(tile, () => depth);
                    bestPlayer = player;
                }
            }
            if (best != null)
                yield return new FishingPlace(new FishingTile(location, best.Tile, bestPlayer), best.Depth, climate, new FishingArea(names.Location, [names.GetForSpot(playerArea ?? bobberArea!.Value, isPlayerArea: playerArea.HasValue, all)]), all.Count, SpotEntries: spot.Select(p => p.Entry).ToHashSet());
        }

        // Add the limits in a location's entries, including the ones it borrows.
        void AddLimits(string id, GameLocation? from, SpawnFishData? outerEntry, Func<Vector2, Vector2> getTile, bool isSameTile, string[] inheritedIds)
        {
            bool entriesUseAreas = false;
            foreach ((SpawnFishData spawn, bool isShared) in LocationCatches.GetSpawns(id, from, isBorrowed: outerEntry != null))
            {
                entriesUseAreas = entriesUseAreas || spawn.FishAreaId != null;

                bool isPlayerSpot = LocationCatches.IsSpot(spawn.PlayerPosition, location);
                bool isBobberSpot = isSameTile && LocationCatches.IsSpot(spawn.BobberPosition, location);
                if (isBobberSpot && !bobberSpots.Contains(spawn.BobberPosition!.Value))
                {
                    Rectangle spot = spawn.BobberPosition.Value;
                    bobberSpots.Add(spot);
                    splitters.Add(tile => spot.Contains((int)tile.X, (int)tile.Y));
                }
                if (isPlayerSpot || isBobberSpot)
                    spotEntries.Add((outerEntry ?? spawn, spawn, from));

                foreach ((string borrowedId, int? x, int? y) in GetBorrowed(spawn))
                {
                    if (!inheritedIds.Contains(borrowedId))
                        AddLimits(borrowedId, Game1.getLocationFromName(borrowedId), outerEntry ?? spawn, tile => ReplaceTile(getTile(tile), x, y), isSameTile && x is null && y is null, [.. inheritedIds, borrowedId]);
                }
            }

            if (from != null && entriesUseAreas)
            {
                usesAreas = usesAreas || from == location;
                splitters.Add(tile => from.TryGetFishAreaForTile(getTile(tile), out string? areaId, out _) ? areaId : null);
            }
        }

        // Replace a tile position with the fixed one in an item query, if any.
        static Vector2 ReplaceTile(Vector2 tile, int? x, int? y) => new(x ?? tile.X, y ?? tile.Y);

        // Get the locations from which an entry borrows fish, and the fixed tile position to use there if any.
        static IEnumerable<(string Id, int? X, int? Y)> GetBorrowed(SpawnFishData spawn)
        {
            foreach (string? query in SpawnItems.GetIds(spawn))
            {
                string[] arguments;
                try
                {
                    if (!LocationCatches.TryGetBorrowed(query, out arguments))
                        continue;
                }
                catch (FormatException)
                {
                    continue; // this is reported when reading the entry
                }
                yield return (arguments[0], int.TryParse(arguments[1], out int x) ? x : null, int.TryParse(arguments[2], out int y) ? y : null);
            }
        }

        // Get a value which identifies the entries that apply on a tile.
        string GetSignature(string id, GameLocation? from, Vector2 tile, string[] inheritedIds)
        {
            string? areaId = null;
            from?.TryGetFishAreaForTile(tile, out areaId, out _);

            List<string> signature = [];
            int index = 0;
            foreach ((SpawnFishData spawn, bool isShared) in LocationCatches.GetSpawns(id, from, isBorrowed: inheritedIds.Length > 0))
            {
                index++;
                if (
                    (spawn.FishAreaId != null && spawn.FishAreaId != areaId)
                    || LocationCatches.IsSpot(spawn.PlayerPosition, location)
                    || spawn.BobberPosition?.Contains((int)tile.X, (int)tile.Y) == false
                )
                    continue;

                signature.Add(index.ToString());
                foreach ((string borrowedId, int? x, int? y) in GetBorrowed(spawn))
                {
                    if (!inheritedIds.Contains(borrowedId))
                        signature.Add($"({GetSignature(borrowedId, Game1.getLocationFromName(borrowedId), ReplaceTile(tile, x, y), [.. inheritedIds, borrowedId])})");
                }
            }
            return string.Join(' ', signature);
        }

        // Get the water tiles for a spot, with a tile where the player can stand to reach it if that matters.
        IEnumerable<(Vector2 Tile, Point? Player)> GetSpotTiles(Rectangle? playerArea)
        {
            if (playerArea is null)
            {
                for (int y = 0; y < layer.LayerHeight; y++)
                {
                    for (int x = 0; x < layer.LayerWidth; x++)
                    {
                        if (water[x, y] != null)
                            yield return (new Vector2(x, y), null);
                    }
                }
                yield break;
            }

            HashSet<Vector2> foundTiles = [];
            Rectangle area = Rectangle.Intersect(playerArea.Value, new Rectangle(0, 0, layer.LayerWidth, layer.LayerHeight));
            for (int y = area.Top; y < area.Bottom; y++)
            {
                for (int x = area.Left; x < area.Right; x++)
                {
                    bool? canStand = null;
                    foreach ((int directionX, int directionY) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        for (int distance = FishingPlaces.CastDistance.Min; distance <= FishingPlaces.CastDistance.Max; distance++)
                        {
                            (int bobberX, int bobberY) = (x + directionX * distance, y + directionY * distance);
                            if (bobberX < 0 || bobberY < 0 || bobberX >= layer.LayerWidth || bobberY >= layer.LayerHeight || water[bobberX, bobberY] is null)
                                continue;

                            canStand ??= !location.isWaterTile(x, y) && location.isTilePassable(new Vector2(x, y));
                            if (canStand.Value && foundTiles.Add(new Vector2(bobberX, bobberY)))
                                yield return (new Vector2(bobberX, bobberY), new Point(x, y));
                        }
                    }
                }
            }
        }
    }

    /// <summary>Get whether the player can fish on a tile, ignoring fish ponds.</summary>
    /// <param name="location">The location to check.</param>
    /// <param name="x">The tile's X position.</param>
    /// <param name="y">The tile's Y position.</param>
    private static bool IsFishable(GameLocation location, int x, int y)
    {
        switch (location)
        {
            case IslandSouthEast when FishingPlaces.StarShapedPool.Contains(x, y):
                return false;

            case Railroad:
                // It can't be fished in winter, but should still be listed then. This is the usual logic from GameLocation.isTileFishable.
                return location.isWaterTile(x, y) && location.doesTileHaveProperty(x, y, "NoFishing", "Back") is null && !location.hasTileAt(x, y, "Buildings")
                    || location.doesTileHaveProperty(x, y, "Water", "Buildings") != null;

            default:
                return location.isTileFishable(x, y) && !location.isTileBuildingFishable(x, y);
        }
    }


    /*********
    ** Private types
    *********/
    /// <summary>Some of the water tiles in a location.</summary>
    /// <param name="AreaId">The fishing area after which the water can be named, if any.</param>
    /// <param name="Spots">The number of special spots which contain the water.</param>
    internal record Water(string? AreaId, int Spots)
    {
        /// <summary>The number of tiles.</summary>
        public int Count { get; private set; }

        /// <summary>The deepest tile.</summary>
        public Vector2 Tile { get; private set; }

        /// <summary>The distance from the deepest tile to the nearest land.</summary>
        public int Depth { get; private set; } = -1;

        /// <summary>The sum of the tile positions.</summary>
        private Vector2 Total;

        /// <summary>The middle of the water.</summary>
        public Vector2 Middle => this.Total / this.Count;

        /// <summary>Add a tile.</summary>
        /// <param name="tile">The tile position.</param>
        /// <param name="getDepth">Get the distance to the nearest land.</param>
        public void Add(Vector2 tile, Func<int> getDepth)
        {
            this.Count++;
            this.Total += tile;
            if (this.Depth < FishingSetup.MaxDepth && getDepth() is var depth && depth > this.Depth)
            {
                this.Depth = depth;
                this.Tile = tile;
            }
        }
    }
}
