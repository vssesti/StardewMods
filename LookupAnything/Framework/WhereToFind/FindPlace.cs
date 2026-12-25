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
            string? name = place switch
            {
                NamedPlace named => places
                    .OfType<NamedPlace>()
                    .Where(p => p.Name == named.Name)
                    .OrderBy(p => p.Needs != null)
                    .First()
                    .GetText(),
                MineFloors mine => MineFloors.GetText(floors.Where(p => p.Area == mine.Area && p.IsDangerous == mine.IsDangerous).ToArray()),
                _ => throw new NotSupportedException($"Unknown place type '{place.GetType()}'.")
            };

            if (name != null && !names.Contains(name))
                names.Add(name);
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
    /// <summary>Merge floor ranges which continue each other, and remove dangerous floors which are the same as the normal ones.</summary>
    /// <param name="floors">The floor ranges to merge.</param>
    private static MineFloors[] MergeFloors(IEnumerable<MineFloors> floors)
    {
        var merged = new List<MineFloors>();
        foreach (MineFloors range in floors.Distinct().OrderBy(p => p.IsDangerous).ThenBy(p => p.Area).ThenBy(p => p.From))
        {
            if (merged.Any(p => p.Covers(range)))
                continue;

            if (merged.LastOrDefault() is { } last && last.Continues(range))
                merged[^1] = last with { To = range.To is null || last.To is null ? null : Math.Max(last.To.Value, range.To.Value) };
            else
                merged.Add(range);
        }

        return merged.Where(range => !merged.Any(p => p != range && p.Covers(range))).ToArray();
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

/// <summary>A range of floors in the mines or Skull Cavern.</summary>
/// <param name="Area">The group of floors.</param>
/// <param name="From">The first floor.</param>
/// <param name="To">The last floor, or <c>null</c> if there's no last floor.</param>
/// <param name="IsDangerous">Whether the source only appears in the dangerous version.</param>
internal record MineFloors(MineArea Area, int From, int? To, bool IsDangerous = false) : FindPlace
{
    /*********
    ** Public methods
    *********/
    /// <summary>Get whether this range already names another one, since a place which isn't marked as dangerous includes the dangerous version.</summary>
    /// <param name="other">The other range.</param>
    public bool Covers(MineFloors other)
    {
        return
            this.Area == other.Area
            && (this.IsDangerous == other.IsDangerous || !this.IsDangerous)
            && this.From <= other.From
            && (this.To is null || other.To <= this.To);
    }

    /// <summary>Get whether another range continues this one, either directly or across an elevator floor (which has no monsters or soil).</summary>
    /// <param name="next">The next range.</param>
    public bool Continues(MineFloors next)
    {
        return
            this.Area == next.Area
            && this.IsDangerous == next.IsDangerous
            && (
                this.To is not { } last
                || next.From <= last + 1
                || (next.From == last + 2 && next.From % 10 == 1 && next.To != next.From)
            );
    }

    /// <summary>Get the display text for a set of ranges in the same area, if any.</summary>
    /// <param name="ranges">The ranges to list.</param>
    public static string? GetText(MineFloors[] ranges)
    {
        if (ranges.Length == 0)
            return null;

        (MineArea area, int from, int? to, bool isDangerous) = ranges[0];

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

        // add prefix
        return isDangerous
            ? I18n.Item_WhereToFind_Place_Dangerous(place: text)
            : text;
    }
}
