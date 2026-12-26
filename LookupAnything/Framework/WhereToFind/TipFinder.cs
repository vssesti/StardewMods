using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>Finds what the player can change to raise the odds or amount from the sources for an item.</summary>
/// <remarks>This works for any line which has a <see cref="FindRecount"/> and any <see cref="PlayerChange"/>.</remarks>
internal class TipFinder
{
    /*********
    ** Fields
    *********/
    /// <summary>Reads sources, and skips the ones which can't be read.</summary>
    private readonly SourceReader Reader;

    /// <summary>The changes which could help, except those which the player already has.</summary>
    private readonly PlayerChange[] Changes;


    /*********
    ** Public methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="reader">Reads sources, and skips the ones which can't be read.</param>
    /// <param name="lines">The sources which can give the item.</param>
    /// <param name="item">The item to find.</param>
    /// <param name="player">The player's current values.</param>
    public TipFinder(SourceReader reader, IEnumerable<FindLine> lines, Item item, PlayerValues player)
    {
        this.Reader = reader;

        HashSet<SourceKind> kinds = lines.SelectMany(p => p.Recounts).Select(p => p.Kind).ToHashSet();
        this.Changes = reader.TryRead("the changes which raise the odds", () => PlayerChange.GetAll(kinds, item, player, reader).Where(p => !p.IsDone(player)).ToArray()) ?? [];
    }

    /// <summary>Get the display text for each change which raises the odds, from the best to the worst.</summary>
    /// <param name="sources">The sources which are shown on one line.</param>
    public string[] GetTips(IReadOnlyCollection<FindLine> sources)
    {
        FindRecount[] recounts = sources.SelectMany(p => p.Recounts).ToArray();
        if (recounts.Length == 0)
            return [];

        FindLine shown = sources.MaxBy(p => FindRow.GetRank(p.Odds))!;
        return this.Changes
            .Where(change => change.Extra is null)
            .SelectMany(change => this.Reader.TryRead($"the tip '{change.Text}'", () => TipFinder.GetTips(change, shown, recounts).ToArray()) ?? [])
            .OrderBy(p => p.IsNow)
            .ThenByDescending(p => p.Rank)
            .ThenBy(p => p.Text, StringComparer.CurrentCultureIgnoreCase)
            .Select(p => p.Text)
            .ToArray();
    }

    /// <summary>Get the display text for each change which only raises the amount.</summary>
    /// <param name="sources">Every source which can give the item.</param>
    public string[] GetAmountLines(IReadOnlyCollection<FindLine> sources)
    {
        List<string> lines = [];
        foreach (PlayerChange change in this.Changes)
        {
            if (change.Extra != null && this.Reader.TryRead($"the tip '{change.Text}'", () => TipFinder.GetRaisedAttempt(change, sources)) is { } attempt)
                lines.Add(TipFinder.JoinNeeds(I18n.Item_WhereToFind_MoreLine(attempt: attempt, extra: change.Extra, change: change.Text), change));
        }
        return lines.ToArray();
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the tips for one change: one for the time that the line shows, and one for now if only the change makes the source available now.</summary>
    /// <param name="change">The change to make.</param>
    /// <param name="shown">The best source on the line.</param>
    /// <param name="recounts">Every source on the line.</param>
    private static IEnumerable<Tip> GetTips(PlayerChange change, FindLine shown, FindRecount[] recounts)
    {
        // get sources for which the line doesn't already name the change
        (FindRecount Source, PlayerValues Player)[] changed = recounts
            .Where(p => p.Kind == change.Kind && !change.IsDone(p.Player))
            .Select(p => (p, change.Apply(p.Player)))
            .ToArray();
        if (changed.Length == 0)
            yield break;

        // odds for the same time
        FindOdds?[] after = changed.Select(p => p.Source.GetOdds(p.Player)).ToArray();
        if (shown.Odds is FindOdds.Chance before && after.Any(p => p is FindOdds.Chance))
        {
            double best = after.Max(TipFinder.GetChance);
            if (Math.Round(best, 9) > Math.Round(before.Value, 9) && FindRow.GetOdds(best) != FindRow.GetOdds(before.Value))
                yield return GetTip(after, before.IsHighest, isNow: false);
        }
        else if (change.NeverLowersOdds && after.Any(p => p != null))
            yield return new Tip(false, -1, TipFinder.JoinNeeds(I18n.Item_WhereToFind_Tip(change: change.Text, odds: I18n.Item_WhereToFind_BetterOdds()), change));

        // odds now
        if (!recounts.Any(p => p.IsNow))
        {
            FindOdds?[] now = changed.Select(p => p.Source.GetOddsNow?.Invoke(p.Player)).ToArray();
            if (now.Any(p => p is FindOdds.Chance))
                yield return GetTip(now, shown.Odds is FindOdds.Chance { IsHighest: true }, isNow: true);
        }

        Tip GetTip(FindOdds?[] odds, bool isHighest, bool isNow)
        {
            // odds
            double best = odds.Max(TipFinder.GetChance);
            string text = FindRow.GetOdds(best);
            if (isHighest || odds.Any(p => p is not FindOdds.Chance chance || chance.IsHighest || FindRow.GetOdds(chance.Value) != text))
                text = I18n.Item_WhereToFind_TipUpTo(odds: text);
            if (isNow)
                text = I18n.Item_WhereToFind_TipNow(odds: text);

            // amount
            (FindRecount source, PlayerValues player) = changed[Array.FindIndex(odds, p => TipFinder.GetChance(p) >= best)];
            if (source.GetAmount(player) is { } amount && amount != shown.Amount)
                text = I18n.List([text, FindRow.GetAmount(amount)]);

            return new Tip(isNow, Math.Round(best, 9), TipFinder.JoinNeeds(I18n.Item_WhereToFind_Tip(change: change.Text, odds: text), change));
        }
    }

    /// <summary>Get the display text for one attempt at a source whose amount is raised by a change, or <c>null</c> if it doesn't raise any.</summary>
    /// <param name="change">The change to make.</param>
    /// <param name="sources">Every source which can give the item.</param>
    private static string? GetRaisedAttempt(PlayerChange change, IEnumerable<FindLine> sources)
    {
        foreach (FindLine source in sources)
        {
            string? attempt = source.Odds switch
            {
                FindOdds.Chance chance => chance.Attempt,
                FindOdds.Unknown unknown => unknown.Attempt,
                _ => null
            };
            bool isRaised = source.Recounts.Any(p =>
                p.Kind == change.Kind
                && !change.IsDone(p.Player)
                && p.GetAmount(change.Apply(p.Player)) is { } amount
                && (amount.Max is null || amount.Max > source.Amount.Max)
            );
            if (attempt != null && isRaised)
                return attempt;
        }
        return null;
    }

    /// <summary>Get the chance as a number, or zero if there is none.</summary>
    /// <param name="odds">The odds, or <c>null</c> if the source can't give the item.</param>
    private static double GetChance(FindOdds? odds)
    {
        return odds is FindOdds.Chance chance
            ? chance.Value
            : 0;
    }

    /// <summary>Add what the player needs before they can make a change, if anything.</summary>
    /// <param name="text">The text to extend.</param>
    /// <param name="change">The change to make.</param>
    private static string JoinNeeds(string text, PlayerChange change)
    {
        return change.Needs != null
            ? I18n.List([text, change.Needs])
            : text;
    }

    /// <summary>A change which raises the odds of a line.</summary>
    /// <param name="IsNow">Whether the odds are for now, while the line shows another time.</param>
    /// <param name="Rank">A value to sort by, where a higher value is better.</param>
    /// <param name="Text">The display text.</param>
    private record Tip(bool IsNow, double Rank, string Text);
}
