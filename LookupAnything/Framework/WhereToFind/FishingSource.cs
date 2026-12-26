using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.Locations;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>Finds the places outside the mines where an item can be caught.</summary>
internal class FishingSource : IItemSource
{
    /*********
    ** Fields
    *********/
    /// <summary>The item which the game gives if it doesn't find any match in the location data.</summary>
    private const string DefaultCatchId = "(O)168";

    /// <summary>The qualified item ID for a Golden Walnut.</summary>
    private const string GoldenWalnutId = "(O)73";

    /// <summary>The chance that a cast on Ginger Island gives a Golden Walnut, while there are any left.</summary>
    /// <remarks>Derived from <see cref="IslandLocation.getFish"/>.</remarks>
    private const double GoldenWalnutChance = 0.15;

    /// <summary>The number of Golden Walnuts which casts on Ginger Island can give.</summary>
    /// <remarks>Derived from <see cref="IslandLocation.getFish"/>.</remarks>
    private const int MaxGoldenWalnuts = 5;

    /// <summary>The chance to get a Golden Tag for each Rainbow Trout.</summary>
    /// <remarks>Derived from <see cref="StardewValley.Tools.FishingRod.doneHoldingFish"/>.</remarks>
    private const double GoldenTagChance = 0.33;

    /// <summary>Reads sources, and skips the ones which can't be read.</summary>
    private readonly SourceReader Reader;

    /// <summary>Finds the places where the player can fish.</summary>
    private readonly FishingPlaces Places;


    /*********
    ** Public methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="reader">Reads sources, and skips the ones which can't be read.</param>
    public FishingSource(SourceReader reader)
    {
        this.Reader = reader;
        this.Places = new FishingPlaces(reader);
    }

    /// <inheritdoc />
    public IEnumerable<FindLine> GetLines(Item item, bool showUncaughtFish, PlayerValues player)
    {
        string itemId = item.QualifiedItemId;
        if (FishingLines.IsHidden(itemId, showUncaughtFish))
            return [];

        // get lines for each place
        FishingPlace[] places = this.Places.GetAll();
        PlaceLine[] lines = places
            .SelectMany(place => this.GetLines(itemId, place, player))
            .ToArray();

        // combine them
        return FishingSource
            .GetSpecialLines(itemId, places)
            .Concat(lines
                .GroupBy(p => p.FishingLine.FestivalId)
                .SelectMany(group => FishingSource.Combine(group.ToArray(), places))
            );
    }

    /// <summary>Get the lines for an item in one place.</summary>
    /// <param name="itemId">The qualified item ID.</param>
    /// <param name="place">The place.</param>
    /// <param name="player">The player's values.</param>
    public IEnumerable<PlaceLine> GetLines(string itemId, FishingPlace place, PlayerValues player)
    {
        if (!place.CanCatch(itemId, () => this.GetPools(place).SelectMany(p => p.Catches.GetItemIds())))
            return [];

        // get ways to catch the item
        (LocationCatches Catches, double Share)[] pools = this.GetPools(place);
        CatchWay[] ways = pools
            .Where(p => p.Share > 0)
            .SelectMany(p => p.Catches.GetWays(itemId, player))
            .Where(p => place.SpotEntries?.Contains(p.Spawn) != false)
            .ToArray();
        if (ways.Length == 0)
            return [];

        // get lines
        FishingSetup current = new(player, place.Depth);
        bool isShared = ways.Any(p => p.IsShared);
        double share = place.Location is IslandLocation && FishingSource.HasGoldenWalnutsLeft() ? 1 - FishingSource.GoldenWalnutChance : 1;
        return FishingLines
            .GetLines(itemId, ways, current, place, pools.Select(p => p.Catches).ToArray(), GetChance)
            .Select(line => new PlaceLine(place, line, isShared));

        double? GetChance(FishingSetup setup, FishingMoment moment, IReadOnlyDictionary<string, bool>? assume)
        {
            double? total = null;
            foreach ((LocationCatches catches, double poolShare) in pools)
            {
                bool isDefault = itemId == FishingSource.DefaultCatchId;
                if (poolShare <= 0 || catches.GetOdds(setup, moment, assume, onlyFor: isDefault ? null : itemId) is not { } odds)
                    continue;

                double chance = odds.GetValueOrDefault(itemId);
                if (isDefault)
                    chance += Math.Max(0, 1 - odds.Values.Sum());
                total = (total ?? 0) + poolShare * share * (chance > 0.0000001 ? chance : 0); // ignore leftovers from rounding
            }
            return total;
        }
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get everything which can be caught in a place based on the location data, and the share of casts which use it.</summary>
    /// <param name="place">The place.</param>
    private (LocationCatches Catches, double Share)[] GetPools(FishingPlace place)
    {
        LocationCatches own = new(place.Location.Name, place.Location, place.Tile, this.Reader);
        if (FishingPlaces.GetFishOverride(place.Location) is not { } fishOverride)
            return [(own, 1)];

        LocationCatches other = new(fishOverride.LocationId, Game1.getLocationFromName(fishOverride.LocationId), place.Tile, this.Reader);
        return [(own, 1 - fishOverride.Chance), (other, fishOverride.Chance)];
    }

    /// <summary>Combine the lines for an item in each place.</summary>
    /// <param name="lines">The lines for the item which need the same festival, if any.</param>
    /// <param name="places">Every place where the player can fish.</param>
    private static IEnumerable<FindLine> Combine(PlaceLine[] lines, FishingPlace[] places)
    {
        // shared by every location
        FishingPlace[] shared = lines.Where(p => p.IsShared && p.Place.SpotEntries is null).Select(p => p.Place).ToArray();
        if (shared.Length > 0)
        {
            FishingPlace[] onIsland = places.Where(p => p.SpotEntries is null && p.Location.InIslandContext()).ToArray();
            FishingPlace[] elsewhere = places.Where(p => p.SpotEntries is null && !p.Location.InIslandContext()).ToArray();
            bool allOnIsland = onIsland.All(shared.Contains);
            bool allElsewhere = elsewhere.All(shared.Contains);

            (string Name, bool OnIsland, bool Elsewhere)? region = null;
            if (allOnIsland && allElsewhere)
                region = (I18n.Item_WhereToFind_Place_AnywhereOutsideMines(), true, true);
            else if (allOnIsland && !elsewhere.Any(shared.Contains))
                region = (I18n.Item_WhereToFind_Place_AnywhereOnIsland(), true, false);
            else if (allElsewhere && !onIsland.Any(shared.Contains))
                region = (I18n.Item_WhereToFind_Place_AnywhereExceptIsland(), false, true);

            if (region is { } found)
            {
                PlaceLine[] inRegion = lines.Where(p => p.Place.Location.InIslandContext() ? found.OnIsland : found.Elsewhere).ToArray();
                if (FishingSource.GetHighest(inRegion, found.Name) is { } line)
                    yield return line;
                lines = lines.Except(inRegion).ToArray();
            }
        }

        // on the farm
        PlaceLine[] onFarm = lines.Where(p => p.Place.IsFarm && p.Line != null).ToArray();
        if (onFarm.Length > 0)
        {
            PlaceLine best = onFarm.OrderByDescending(p => FindRow.GetRank(p.Line!.Odds)).ThenByDescending(p => p.Place.Size).First();
            string details = FindRow.GetDetails(best.Line!);
            bool isSameEverywhere = places
                .Where(p => p.IsFarm && p.SpotEntries is null)
                .All(place => onFarm.Any(p => p.Place == place && FindRow.GetDetails(p.Line!) == details));
            yield return isSameEverywhere
                ? best.Line! with
                {
                    Places = [new NamedPlace(best.Place.Name.Location)],
                    Recounts = onFarm.Where(p => FindRow.GetDetails(p.Line!) == details).SelectMany(p => p.Line!.Recounts).ToArray()
                }
                : best.Line! with { Places = [best.Place.Name] };
        }

        // elsewhere
        foreach (PlaceLine line in lines)
        {
            if (!line.Place.IsFarm && line.Line != null)
                yield return line.Line;
        }
    }

    /// <summary>Combine the lines for an item in a region into one with the highest odds.</summary>
    /// <param name="lines">The lines to combine.</param>
    /// <param name="regionName">The region's display name.</param>
    private static FindLine? GetHighest(PlaceLine[] lines, string regionName)
    {
        FindLine[] found = lines.Select(p => p.Line).Where(p => p != null).ToArray()!;
        if (found.Length == 0)
            return null;

        FindLine best = found.MaxBy(p => FindRow.GetRank(p.Odds))!;
        FindOdds odds = best.Odds;
        if (odds is FindOdds.Chance chance)
            odds = chance with { IsHighest = found.Any(p => p.Odds is not FindOdds.Chance other || other.IsHighest || chance.Value - other.Value > 0.000001) };

        return best with
        {
            Places = [new NamedPlace(regionName)],
            Odds = odds,
            Conditions = found.Where(p => p.Odds.GetType() == odds.GetType()).MinBy(p => p.Conditions.Length)!.Conditions, // ignore conditions which only apply to some places
            Recounts = found.SelectMany(p => p.Recounts).ToArray()
        };
    }

    /// <summary>Get the lines for catches which aren't in the location data.</summary>
    /// <param name="itemId">The qualified item ID.</param>
    /// <param name="places">Every place where the player can fish.</param>
    private static IEnumerable<FindLine> GetSpecialLines(string itemId, FishingPlace[] places)
    {
        string name = I18n.Item_WhereToFind_Fishing();
        string perCast = I18n.Item_WhereToFind_Attempt_Cast();
        string once = I18n.Item_WhereToFind_Condition_Once();

        switch (itemId)
        {
            case FishingSource.GoldenWalnutId:
                // from the star-shaped pool
                if (Game1.getLocationFromName("IslandSouthEast") is IslandSouthEast southEast)
                {
                    bool isCaught = southEast.fishedWalnut.Value || Game1.player.team.collectedNutTracker.Contains("StardropPool"); // the game doesn't send the location to other players until they visit it
                    string locationName = PlaceNames.GetLocationName(southEast);
                    yield return new FindLine(
                        name,
                        [new NamedPlace(I18n.Location_FishArea(locationName: locationName, areaName: I18n.Item_WhereToFind_Part_StarShapedPool()))],
                        isCaught ? new FindOdds.AlreadyCaught() : new FindOdds.Chance(1, perCast),
                        FindAmount.One,
                        once
                    );
                }

                // from any water
                if (FishingSource.HasGoldenWalnutsLeft() && places.Any(p => p.Location is IslandLocation))
                {
                    yield return new FindLine(
                        name,
                        [new NamedPlace(I18n.Item_WhereToFind_Place_AnywhereOnIsland())],
                        new FindOdds.Chance(FishingSource.GoldenWalnutChance, perCast),
                        FindAmount.One,
                        I18n.Item_WhereToFind_Condition_UntilFound(count: FishingSource.MaxGoldenWalnuts)
                    );
                }
                break;

            // Derived from Railroad.getFish
            case var _ when itemId == GameLocation.CAROLINES_NECKLACE_ITEM_QID:
                if (places.FirstOrDefault(p => p.Location is Railroad) is { } railroad)
                {
                    int noteId = GameLocation.NECKLACE_SECRET_NOTE_INDEX;
                    bool hasNecklace = Game1.player.hasOrWillReceiveMail(GameLocation.CAROLINES_NECKLACE_MAIL);
                    List<string> conditions = [];
                    if (!hasNecklace)
                    {
                        conditions.Add(SpawnConditions.GetSeasonText(railroad.Climate.GetFishableSeasons()));
                        if (!Game1.player.secretNotesSeen.Contains(noteId))
                            conditions.Add(I18n.Item_WhereToFind_Condition_SecretNoteRead(number: noteId));
                    }

                    yield return new FindLine(name, [new NamedPlace(railroad.Name.Location)], hasNecklace ? new FindOdds.AlreadyCaught() : new FindOdds.Chance(1, perCast), FindAmount.One, [.. conditions, once]);
                }
                break;

            // Derived from FishingRod.doneHoldingFish
            case "(O)TroutDerbyTag":
                if (PassiveFestival.Get("TroutDerby") is { } derby)
                {
                    string trout = ItemRegistry.GetDataOrErrorItem("(O)138").DisplayName;
                    yield return new FindLine(name, [], new FindOdds.Chance(FishingSource.GoldenTagChance, I18n.Item_WhereToFind_Attempt_Fish(name: trout)), FindAmount.One, derby.GetText());
                }
                break;
        }
    }

    /// <summary>Get whether casts on Ginger Island can still give Golden Walnuts.</summary>
    private static bool HasGoldenWalnutsLeft()
    {
        return !Game1.player.team.limitedNutDrops.TryGetValue("IslandFishing", out int found) || found < FishingSource.MaxGoldenWalnuts;
    }
}

/// <summary>A line for an item in one place.</summary>
/// <param name="Place">The place.</param>
/// <param name="FishingLine">The line, and when it applies.</param>
/// <param name="IsShared">Whether the item is in the data shared by every location.</param>
internal record PlaceLine(FishingPlace Place, FishingLine FishingLine, bool IsShared)
{
    /// <summary>The line to show, or <c>null</c> if the game always catches something else first.</summary>
    public FindLine? Line => this.FishingLine.Line;
}
