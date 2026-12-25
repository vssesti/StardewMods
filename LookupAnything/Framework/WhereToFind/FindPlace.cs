using System;
using System.Collections.Generic;
using System.Linq;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>A place where a source can be found.</summary>
internal abstract record FindPlace
{
    /*********
    ** Public methods
    *********/
    /// <summary>Get the display text for a set of places, like "mine floors 71 to 79 or Quarry Mine".</summary>
    /// <param name="places">The places to list.</param>
    public static string Format(IReadOnlyCollection<FindPlace> places)
    {
        MineFloors[] floors = FindPlace.MergeFloors(places.OfType<MineFloors>());

        var names = new List<string>();
        foreach (FindPlace place in places)
        {
            IEnumerable<string> newNames = place switch
            {
                NamedPlace named => [places.OfType<NamedPlace>().Where(p => p.Name == named.Name).OrderBy(p => p.Needs != null).First().GetText()],
                FishingArea area => area.GetNames(places),
                MineFloors mine => floors.Where(p => p.Area == mine.Area).GroupBy(p => p.Version).OrderBy(p => p.Key).Select(group => MineFloors.GetText(group.ToArray())),
                _ => throw new NotSupportedException($"Unknown place type '{place.GetType()}'.")
            };
            names.AddRange(newNames.Where(name => !names.Contains(name)));
        }

        return FindPlace.JoinAlternatives(names);
    }

    /// <summary>Get the display text for a list of alternatives, like "a, b or c".</summary>
    /// <param name="values">The values to list.</param>
    public static string JoinAlternatives(IReadOnlyList<string> values)
    {
        return values.Count < 2
            ? string.Concat(values)
            : I18n.Item_WhereToFind_Or(first: I18n.List(values.Take(values.Count - 1)), last: values[^1]);
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Merge floor ranges which continue each other, or which are the same in the normal and dangerous version.</summary>
    /// <param name="floors">The floor ranges to merge.</param>
    private static MineFloors[] MergeFloors(IEnumerable<MineFloors> floors)
    {
        // merge ranges which continue each other
        var merged = new List<MineFloors>();
        foreach (MineFloors range in floors.Distinct().OrderBy(p => p.Version).ThenBy(p => p.Area).ThenBy(p => p.From))
        {
            if (merged.LastOrDefault() is { } last && last.Continues(range))
                merged[^1] = last with { To = range.To is null || last.To is null ? null : Math.Max(last.To.Value, range.To.Value) };
            else
                merged.Add(range);
        }

        // merge versions
        return merged
            .Select(range => range.Version != MineVersion.Any && merged.Any(p => p.Version != range.Version && p with { Version = range.Version } == range)
                ? range with { Version = MineVersion.Any }
                : range
            )
            .Distinct()
            .Where(range => !merged.Any(p => p.Version != range.Version && p.Covers(range)))
            .ToArray();
    }
}

/// <summary>A place identified by name.</summary>
/// <param name="Name">The display name.</param>
/// <param name="Needs">The display text for what the player still needs before the source appears here, if anything.</param>
internal record NamedPlace(string Name, string? Needs = null) : FindPlace
{
    /// <summary>Get the display text for this place.</summary>
    public string GetText()
    {
        return this.Needs != null
            ? I18n.Item_WhereToFind_PlaceNeeds(place: this.Name, needs: this.Needs)
            : this.Name;
    }
}

/// <summary>A part of a location's water.</summary>
/// <param name="Location">The display name of the location.</param>
/// <param name="Names">The display names of the location with each area in this part.</param>
/// <param name="Index">The index of this part among those which make up all of the location's water, or <c>null</c> if it's a special spot.</param>
/// <param name="Count">The number of parts which make up all of the location's water.</param>
internal record FishingArea(string Location, string[] Names, int? Index = null, int Count = 0) : FindPlace
{
    /// <summary>Get the names to show for this place.</summary>
    /// <param name="places">The places which are listed together. If they include every part of the location, only the location is named.</param>
    public string[] GetNames(IEnumerable<FindPlace> places)
    {
        int listed = places
            .OfType<FishingArea>()
            .Where(p => p.Location == this.Location && p.Index.HasValue)
            .Select(p => p.Index)
            .Distinct()
            .Count();

        return this.Count > 0 && listed == this.Count
            ? [this.Location]
            : this.Names;
    }
}

/// <summary>A group of floors in the mines.</summary>
internal enum MineArea
{
    /// <summary>Any floor in the mines.</summary>
    Mines,

    /// <summary>The slime floors in the mines.</summary>
    SlimeFloors,

    /// <summary>The quarry floors in the mines, which aren't listed by number.</summary>
    QuarryFloors,

    /// <summary>The Skull Cavern, whose floors are counted from 1.</summary>
    SkullCavern
}

/// <summary>A version of the mines or Skull Cavern.</summary>
internal enum MineVersion
{
    /// <summary>The source appears in both versions, or only in the normal version while that's the current one.</summary>
    Any,

    /// <summary>The source only appears in the normal version, but the dangerous version is active.</summary>
    Normal,

    /// <summary>The source only appears in the dangerous version.</summary>
    Dangerous
}

/// <summary>A range of floors in the mines or Skull Cavern.</summary>
/// <param name="Area">The group of floors.</param>
/// <param name="From">The first floor.</param>
/// <param name="To">The last floor, or <c>null</c> if there's no last floor.</param>
/// <param name="Version">The version in which the source appears.</param>
internal record MineFloors(MineArea Area, int From, int? To, MineVersion Version = MineVersion.Any) : FindPlace
{
    /*********
    ** Public methods
    *********/
    /// <summary>Get whether this range includes another one.</summary>
    /// <param name="other">The other range.</param>
    public bool Covers(MineFloors other)
    {
        return
            this.Area == other.Area
            && (this.Version == other.Version || this.Version == MineVersion.Any)
            && this.From <= other.From
            && (this.To is null || other.To <= this.To);
    }

    /// <summary>Get whether another range continues this one, either directly or across an elevator floor (which has no monsters or soil).</summary>
    /// <param name="next">The next range.</param>
    public bool Continues(MineFloors next)
    {
        return
            this.Area == next.Area
            && this.Version == next.Version
            && (
                this.To is not { } last
                || next.From <= last + 1
                || (next.From == last + 2 && next.From % 10 == 1 && next.To != next.From)
            );
    }

    /// <summary>Get the display text for a set of ranges in the same area and version.</summary>
    /// <param name="ranges">The ranges to list.</param>
    public static string GetText(MineFloors[] ranges)
    {
        (MineArea area, int from, int? to, MineVersion version) = ranges[0];

        // get text
        string text;
        if (area == MineArea.QuarryFloors)
            text = I18n.Item_WhereToFind_Place_QuarryFloors();
        else if (area == MineArea.SkullCavern && ranges.Length == 1 && to is null)
        {
            text = from > 1
                ? I18n.Item_WhereToFind_Place_SkullCavernFrom(floor: from)
                : I18n.Item_WhereToFind_Place_SkullCavern();
        }
        else
        {
            string[] floors = ranges
                .Select(range => range.From == range.To
                    ? range.From.ToString()
                    : I18n.Generic_Range(min: range.From, max: range.To?.ToString() ?? "...")
                )
                .ToArray();
            string list = floors.Length > 1
                ? I18n.Item_WhereToFind_And(first: I18n.List(floors.Take(floors.Length - 1)), last: floors[^1])
                : floors[0];
            bool isSingle = floors.Length == 1 && from == to;

            text = area switch
            {
                MineArea.Mines when isSingle => I18n.Item_WhereToFind_Place_MineFloor(floor: list),
                MineArea.Mines => I18n.Item_WhereToFind_Place_MineFloors(floors: list),
                MineArea.SlimeFloors => I18n.Item_WhereToFind_Place_SlimeFloors(floors: list),
                MineArea.SkullCavern when isSingle => I18n.Item_WhereToFind_Place_SkullCavernFloor(floor: list),
                MineArea.SkullCavern => I18n.Item_WhereToFind_Place_SkullCavernFloors(floors: list),
                _ => throw new NotSupportedException($"Unknown mine area '{area}'.")
            };
        }

        // add version
        return version switch
        {
            MineVersion.Normal => I18n.Item_WhereToFind_Place_Normal(place: text),
            MineVersion.Dangerous => I18n.Item_WhereToFind_Place_Dangerous(place: text),
            _ => text
        };
    }
}
