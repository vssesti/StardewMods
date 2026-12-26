using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;
using StardewValley;
using StardewValley.Enchantments;
using StardewValley.Extensions;
using StardewValley.Objects;
using StardewValley.Tools;
using SObject = StardewValley.Object;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Tests which make the change from each tip for real, and look the item up again.</summary>
[TestFixture]
internal class TipsComeTrueTests
{
    /*********
    ** Fields
    *********/
    /// <summary>The number of groups into which to split the items, so they can be tested at the same time.</summary>
    private const int Groups = 2;

    /// <summary>The number of groups into which to split the items for the tips at another time.</summary>
    private const int LaterGroups = 8;

    /// <summary>The dates to test.</summary>
    private static readonly Dictionary<string, (Season Season, int Day, int Time, bool IsRaining)> Dates = new()
    {
        ["summer noon"] = (Season.Summer, 10, 1200, false),
        ["spring rain"] = (Season.Spring, 5, 800, true),
        ["winter night"] = (Season.Winter, 12, 2200, false) // SquidFest
    };


    /*********
    ** Unit tests
    *********/
    [TearDown]
    public void TearDown()
    {
        GameSetup.LoadData();
    }

    /// <summary>Get the farm types, dates, and item groups to test.</summary>
    public static IEnumerable<TestCaseData> GetCases()
    {
        int i = 0;
        foreach (string farmType in new[] { "Riverland", "Forest" })
        {
            foreach (string date in TipsComeTrueTests.Dates.Keys)
            {
                for (int group = 0; group < TipsComeTrueTests.Groups; group++)
                    yield return new TestCaseData(farmType, date, group).SetCategory("TipsAll").SetCategory($"Tips{i++}");
            }
        }
    }

    /// <summary>Get the item groups to test at another time.</summary>
    public static IEnumerable<TestCaseData> GetLaterCases()
    {
        return Enumerable.Range(0, TipsComeTrueTests.LaterGroups).Select(i => new TestCaseData(i).SetCategory("TipsAll").SetCategory($"TipsLater{i}"));
    }

    /// <summary>Test that each tip for now shows what the row shows after the change, and that the other tips don't promise more than that.</summary>
    /// <param name="farmType">The player's farm type.</param>
    /// <param name="date">The date to test.</param>
    /// <param name="group">The group of items to test.</param>
    [TestCaseSource(nameof(GetCases))]
    public void EveryTip(string farmType, string date, int group)
    {
        // The player on the riverland farm has nothing yet, like in the spec. The one on the forest farm has things which other changes replace.
        TipsComeTrueTests.SetUp(farmType, TipsComeTrueTests.Dates[date]);

        ItemFinder finder = new(new TestMonitor(null));
        int now = 0, later = 0, amounts = 0, availableNow = 0, noTip = 0, otherPart = 0, higherLater = 0;
        List<string> errors = [];
        string[] ids = RowData.GetAllItemIds();
        for (int i = group; i < ids.Length; i += TipsComeTrueTests.Groups)
        {
            Item item = ItemRegistry.Create(ids[i]);
            FindRow row = finder.GetRow(item, showUncaughtFish: true);
            if (!row.HasTips)
                continue;
            FindLine[] before = finder.Find(item, showUncaughtFish: true);

            // tips
            ShownLine[] shown = before
                .GroupBy(line => (line.Name, FindRow.GetDetails(line)))
                .Select(p => new ShownLine(p.ToArray(), FindRow.Create(p).Lines.Single()))
                .ToArray();
            shown.Select(p => p.Text).Should().BeEquivalentTo(row.Lines);
            HashSet<SourceKind> kinds = before.SelectMany(p => p.Recounts).Select(p => p.Kind).ToHashSet();
            PlayerValues player = PlayerValues.FromPlayer(Game1.player);
            foreach (string change in PlayerChange.GetAll(kinds, item, player, new SourceReader(new TestMonitor(null))).Where(p => p.Extra is null && !p.IsDone(player)).Select(p => p.Text).ToArray())
            {
                Action undo = TipsComeTrueTests.Make(change, item);
                FindLine[] after = finder.Find(item, showUncaughtFish: true);
                FindRow rowAfter = finder.GetRow(item, showUncaughtFish: true);
                undo();

                // the same for lines which need Magic Bait, whose tips are for a player who has it
                FindLine[] afterWithMagicBait = [];
                if (row.Lines.Any(TipsComeTrueTests.NeedsMagicBait))
                {
                    Action undoBait = TipsComeTrueTests.Make("with Magic Bait", item);
                    undo = TipsComeTrueTests.Make(change, item);
                    afterWithMagicBait = finder.Find(item, showUncaughtFish: true);
                    undo();
                    undoBait();
                }

                if (rowAfter.Entries.SelectMany(p => p.Tips).Any(p => p.StartsWith(change + ": ")))
                    errors.Add($"{item.DisplayName}: '{change}' is still listed after the change");

                foreach (FindEntry entry in row.Entries)
                {
                    ShownLine line = shown.Single(p => p.Text == entry.Text);

                    // check that no tip is missing
                    if (line.IsNow && line.Sources[0].Odds is FindOdds.Chance && !entry.Tips.Any(p => p.StartsWith(change + ": ")))
                    {
                        FindLine? best = (TipsComeTrueTests.NeedsMagicBait(entry.Text) ? afterWithMagicBait : after)
                            .Where(p => line.Sources.Any(source => TipsComeTrueTests.IsSameSource(source, p)) && p.Recounts.Any(recount => recount.IsNow))
                            .MaxBy(p => FindRow.GetRank(p.Odds));
                        double shownRank = line.Sources.Max(p => FindRow.GetRank(p.Odds));
                        if (best?.Odds is FindOdds.Chance chance && FindRow.GetRank(chance) > shownRank && FindRow.GetOdds(chance.Value) != FindRow.GetOdds(shownRank))
                        {
                            if (line.Text.Contains("Sunny Farm ("))
                                otherPart++;
                            else
                                errors.Add($"{item.DisplayName}, '{entry.Text}': no tip '{change}', but the row shows {FindRow.GetOdds(chance.Value)} after the change");
                        }
                        else
                            noTip++;
                    }

                    foreach (string tip in entry.Tips.Where(p => p.StartsWith(change + ": ")))
                    {
                        // get the lines for the same places after the change
                        FindLine[] same = (TipsComeTrueTests.NeedsMagicBait(entry.Text) ? afterWithMagicBait : after).Where(p => line.Sources.Any(source => TipsComeTrueTests.IsSameSource(source, p))).ToArray();
                        FindLine[] sameNow = same.Where(p => p.Recounts.Any(recount => recount.IsNow)).ToArray();
                        string details = tip[(change.Length + 2)..];
                        string name = $"{item.DisplayName}, '{entry.Text}': '{tip}'";

                        if (details.EndsWith(" now") || line.IsNow)
                        {
                            FindLine? best = sameNow.MaxBy(p => FindRow.GetRank(p.Odds));
                            string expected = best?.Odds is FindOdds.Chance chance
                                ? FindRow.GetOdds(chance.Value) + (best.Amount != line.Sources[0].Amount ? $", {FindRow.GetAmount(best.Amount)}" : "")
                                : "nothing";
                            string actual = details.Replace("up to ", "").Replace(" now", "");
                            if (actual == expected)
                            {
                                now++;
                                if (details.EndsWith(" now"))
                                    availableNow++;
                            }
                            else if (line.Text.Contains("Sunny Farm (") && best?.Places.Single() != line.Sources[0].Places.Single() && Percent(expected) > Percent(actual))
                                otherPart++; // another part of the farm is the best one after the change
                            else
                                errors.Add($"{name}, but the row shows {expected} after the change");
                        }
                        else if (sameNow.Length > 0)
                            continue; // the change makes it available now, so the row no longer shows the other time
                        else
                        {
                            FindLine? best = same.MaxBy(p => FindRow.GetRank(p.Odds));
                            double percent = best?.Odds is FindOdds.Chance chance ? Percent(FindRow.GetOdds(chance.Value)) : 0;
                            if (percent >= Percent(details))
                            {
                                later++;
                                if (percent > Percent(details))
                                    higherLater++;
                            }
                            else
                                errors.Add($"{name}, but the row shows {percent}% after the change");
                        }
                    }
                }
            }

            // amounts
            foreach (string tip in row.AmountTips)
            {
                string change = tip[new[] { " with ", " after " }.Max(p => tip.LastIndexOf(p, StringComparison.Ordinal) + 1)..];
                Action undo = TipsComeTrueTests.Make(change, item);
                FindRow rowAfter = finder.GetRow(item, showUncaughtFish: true);
                undo();

                if (rowAfter.AmountTips.Contains(tip))
                    errors.Add($"{item.DisplayName}: '{tip}' is still listed after the change");
                amounts++;
            }
        }

        TestContext.Out.WriteLine($"TIPS {farmType}, {date}, group {group}: {now} for now ({availableNow} only available with the change), {noTip} without a tip for now, {later} for another time ({higherLater} are higher in the row), {otherPart} where another part of the farm is even better, {amounts} amounts, {errors.Count} wrong");
        if (errors.Count > 0)
            Assert.Fail($"{errors.Count} wrong tips:\n- {string.Join("\n- ", errors.Take(20))}");
        now.Should().BeGreaterThan(50);
        amounts.Should().BeGreaterThan(50);

        static double Percent(string text)
        {
            return text.Contains("less than") || !text.Contains('%') ? 0 : double.Parse(text[..text.IndexOf('%')].Split(' ')[^1]);
        }
    }

    /// <summary>Test that each tip for another time shows what the row shows at that time after the change.</summary>
    /// <param name="group">The group of items to test.</param>
    [TestCaseSource(nameof(GetLaterCases))]
    public void EveryTip_AtItsTime(int group)
    {
        TipsComeTrueTests.SetUp("Riverland", TipsComeTrueTests.Dates["summer noon"]);
        ItemFinder finder = new(new TestMonitor(null));

        // get tips for another time, from lines for a single place
        List<(Item Item, FindLine Line, string[] Tips)> cases = [];
        string[] ids = RowData.GetAllItemIds();
        for (int i = group; i < ids.Length; i += TipsComeTrueTests.LaterGroups)
        {
            Item item = ItemRegistry.Create(ids[i]);
            FindRow row = finder.GetRow(item, showUncaughtFish: true);
            foreach (FindLine line in finder.Find(item, showUncaughtFish: true))
            {
                string text = FindRow.Create([line]).Lines.Single();
                if (line.Recounts.Length == 1 && !line.Recounts[0].IsNow && row.Entries.FirstOrDefault(p => p.Text == text) is { } entry)
                    cases.Add((item, line, entry.Tips.Where(p => !p.EndsWith(" now")).ToArray()));
            }
        }

        // A line which waits for a special order can already show the odds for the current time, as if the order were active.
        HashSet<FindLine> forThisTime = [];
        foreach ((Item item, FindLine line, _) in cases)
        {
            if (line.Conditions.Any(p => p.StartsWith("during the special order ")))
            {
                StartOrder(line);
                if (GetNow(item, line) is { } now && Math.Abs(now - ((FindOdds.Chance)line.Odds).Value) < 0.0000001)
                    forThisTime.Add(line);
            }
        }

        // get the best odds after each change at the times with the shown odds
        Dictionary<string, double> highest = cases.SelectMany(p => p.Tips.Select(tip => Key(p.Item, p.Line, tip))).Distinct().ToDictionary(p => p, _ => 0d);
        foreach ((Season season, int day) in new[] { (Season.Spring, 10), (Season.Summer, 10), (Season.Fall, 10), (Season.Winter, 10), (Season.Spring, 15), (Season.Summer, 20), (Season.Winter, 12), (Season.Winter, 15) })
        {
            foreach (bool isRaining in new[] { false, true })
            {
                foreach (int time in new[] { 600, 610, 900, 1000, 1100, 1200, 1300, 1400, 1600, 1700, 1800, 1900, 2000, 2200, 2300, 2400, 2500 })
                {
                    GameWorld.SetDate(season, day, time);
                    GameWorld.SetWeather("Default", isRaining);
                    GameWorld.SetWeather("Island", isRaining);
                    foreach ((Item item, FindLine line, string[] tips) in cases)
                    {
                        if (tips.Length == 0 || (day != 10) != line.Conditions.Any(TipsComeTrueTests.IsFestival))
                            continue;
                        if (forThisTime.Contains(line) && (season, day, time, isRaining) != TipsComeTrueTests.Dates["summer noon"])
                            continue;
                        StartOrder(line);
                        if (GetNow(item, line) is not { } now || Math.Abs(now - ((FindOdds.Chance)line.Odds).Value) > 0.0000001)
                            continue;

                        foreach (string tip in tips)
                        {
                            Action undo = TipsComeTrueTests.Make(tip.Split(": ")[0], item);
                            string key = Key(item, line, tip);
                            highest[key] = Math.Max(highest[key], GetNow(item, line) ?? 0);
                            undo();
                        }
                    }
                }
            }
        }

        string[] wrong = highest
            .Where(p => p.Value <= 0 || p.Key.Split(": ")[^1].Replace("up to ", "") != FindRow.GetOdds(p.Value))
            .Select(p => $"{p.Key}, but the row shows {p.Value:P1}")
            .ToArray();
        TestContext.Out.WriteLine($"TIPS AT THEIR TIME, group {group}: {highest.Count - wrong.Length} of {highest.Count} tips match");
        highest.Count.Should().BeGreaterThan(5);
        wrong.Should().BeEmpty();

        static string Key(Item item, FindLine line, string tip) => $"{item.QualifiedItemId}, {FindRow.Create([line]).Lines[0]}: {tip}";
        static void StartOrder(FindLine line)
        {
            Game1.player.team.specialOrders.Clear();
            if (line.Conditions.FirstOrDefault(p => p.StartsWith("during the special order ")) is { } order)
                RowData.StartSpecialOrder(order.Contains("Extended Family") ? "QiChallenge8" : "QiChallenge2");
        }

        double? GetNow(Item item, FindLine line)
        {
            return finder.Find(item, showUncaughtFish: true)
                .Where(p => TipsComeTrueTests.IsSameSource(line, p) && p.Recounts.Any(recount => recount.IsNow) && p.Odds is FindOdds.Chance)
                .Select(p => (double?)((FindOdds.Chance)p.Odds).Value)
                .FirstOrDefault();
        }
    }

    /// <summary>Test that tips match the game's own code at the time that they show.</summary>
    [TestCase("(O)143", "Woods", "Spring rain", "with Catfish Bait")]
    [TestCase("(O)143", "Woods", "Spring rain", "after eating Seafoam Pudding (+4 fishing)")]
    [TestCase("(O)143", "Woods", "Summer sun", "with Magic Bait")]
    [TestCase("(O)163", "Mountain", "Spring rain", "with a Curiosity Lure")]
    [TestCase("(O)163", "Mountain", "Spring rain", "with Legend Bait")]
    [TestCase("(O)142", "Woods", "Summer sun", "with a Training Rod")]
    [TestCase("(O)734", "Farm", "Summer sun", "on a day with the best luck")]
    [TestCase("(O)734", "Farm", "Summer sun", "with the Special Charm")]
    [TestCase("(O)734", "Farm", "Summer sun", "with the Master enchantment on your rod (+1 fishing)")]
    [Category("TipsGame")]
    public void MatchesGame(string itemId, string locationName, string date, string change)
    {
        // get tip
        TipsComeTrueTests.SetUp("Riverland", TipsComeTrueTests.Dates["summer noon"]);
        GameWorld.Load("Forest");
        Item item = ItemRegistry.Create(itemId);
        string place = locationName switch { "Woods" => "Secret Woods", "Mountain" => "Mountains", _ => "Sunny Farm" };
        FindEntry entry = new ItemFinder(new TestMonitor(null)).GetRow(item, showUncaughtFish: true).Entries.Single(p => p.Text.StartsWith($"Fishing, {place}: "));
        string tip = entry.Tips.Single(p => p.StartsWith(change + ": "));
        double shown = double.Parse(tip[(change.Length + 2)..tip.IndexOf('%')].Replace("up to ", "")) / 100;

        // make the change and go there
        if (itemId == "(O)163")
            Game1.player.fishingLevel.Value = 10; // the line names it
        TipsComeTrueTests.Make(change, item);
        GameWorld.SetDate(Enum.Parse<Season>(date.Split(' ')[0]), 10, 1200);
        GameWorld.SetWeather("Default", date.EndsWith("rain"));
        if (tip.Contains("up to ")) // go there at the best time
        {
            GameWorld.SetDate(Game1.season, 10, new[] { 600, 1200, 1700, 1900, 2000, 2200, 2400 }.MaxBy(time =>
            {
                GameWorld.SetDate(Game1.season, 10, time);
                return RowData.Find(itemId).Where(p => FindPlace.Format(p.Places) == place).Max(p => FindRow.GetRank(p.Odds));
            }));
        }
        FishingPlace spot = new FishingPlaces(new SourceReader(new TestMonitor(null))).GetAll().Where(p => p.Location.Name == locationName && p.SpotEntries is null).MaxBy(p => p.Size)!;
        GameWorld.SetLocation(locationName);
        Game1.player.Position = new Microsoft.Xna.Framework.Vector2(-50, -50) * Game1.tileSize;

        // compare
        const int casts = 40_000;
        Game1.random = new Random(17);
        int caught = 0;
        for (int i = 0; i < casts; i++)
        {
            Game1.stats.Set("PreciseFishCaught", (uint)i);
            Game1.stats.TimesFished = (uint)i;
            if (spot.Location.getFish(0, null, spot.Depth, Game1.player, 0, spot.Tile.Bobber!.Value).QualifiedItemId == itemId)
                caught++;
        }
        double measured = caught / (double)casts;
        TestContext.Out.WriteLine($"GAME {item.DisplayName}, {place}, {date}: '{tip}', the game gives {measured:P2}");
        double rounding = shown >= 0.1 ? 0.005 : 0.0005;
        double noise = Math.Sqrt(shown * (1 - shown) / casts);
        measured.Should().BeApproximately(shown, rounding + 4.5 * noise);
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Prepare the player and world.</summary>
    /// <param name="farmType">The player's farm type.</param>
    /// <param name="date">The date.</param>
    private static void SetUp(string farmType, (Season Season, int Day, int Time, bool IsRaining) date)
    {
        GameSetup.Reset();
        GameWorld.Load(farmType);
        GameWorld.SetDate(date.Season, date.Day, date.Time);
        GameWorld.SetWeather("Default", date.IsRaining);
        Farmer player = Game1.player;
        player.fishingLevel.Value = 5;
        player.combatLevel.Value = 10;
        player.deepestMineLevel = 120;
        player.timesReachedMineBottom = 1;
        player.stats.Set("GeodesCracked", 100u);
        player.team.sharedDailyLuck.Value = 0;
        GameWorld.HoldRod();

        if (farmType == "Forest")
        {
            GameWorld.HoldRod("bait 774");
            TipsComeTrueTests.Eat("Lucky Lunch");
        }
    }

    /// <summary>Make the change named in a tip.</summary>
    /// <param name="change">The display text for the change.</param>
    /// <param name="item">The item for which it was shown.</param>
    /// <returns>Returns a method which undoes the change.</returns>
    private static Action Make(string change, Item item)
    {
        Farmer player = Game1.player;
        FishingRod rod = (FishingRod)player.CurrentTool;
        SObject? bait = rod.attachments[0];
        SObject? tackle = rod.attachments[1];
        int skill = player.fishingLevel.Value;
        double luck = player.team.sharedDailyLuck.Value;
        Buff[] buffs = player.buffs.AppliedBuffs.Values.ToArray();

        switch (change)
        {
            case "with the Burglar's Ring":
                player.leftRing.Value = new Ring("526");
                break;

            case "with a Lucky Ring (+1 luck)":
                player.leftRing.Value = new Ring("859");
                break;

            case "with a Curiosity Lure":
                rod.attachments[1] = ItemRegistry.Create<SObject>("(O)856");
                break;

            case "with a Training Rod":
                player.Items[0] = ItemRegistry.Create("(T)TrainingRod");
                break;

            case "with Magic Bait":
                rod.attachments[0] = ItemRegistry.Create<SObject>("(O)908");
                break;

            case "with Wild Bait":
                rod.attachments[0] = ItemRegistry.Create<SObject>("(O)774");
                break;

            case "with Challenge Bait":
                rod.attachments[0] = ItemRegistry.Create<SObject>("(O)ChallengeBait");
                break;

            case var _ when change == $"with {item.DisplayName} Bait":
                rod.attachments[0] = ItemRegistry.GetObjectTypeDefinition().CreateFlavoredBait((SObject)item);
                break;

            case "at fishing level 10":
                player.fishingLevel.Value = 10;
                break;

            case "with the Master enchantment on your rod (+1 fishing)":
                rod.enchantments.Add(new MasterEnchantment());
                break;

            case "with the Generous enchantment on your hoe":
                Hoe hoe = new();
                hoe.enchantments.Add(new GenerousEnchantment());
                player.Items.Add(hoe);
                break;

            case "after reading the Monster Compendium":
                player.stats.Set("Book_Void", 1u);
                break;

            case "on a day with the best luck":
                player.team.sharedDailyLuck.Value = 0.1;
                break;

            case "with the Special Charm":
                player.hasSpecialCharm = true;
                break;

            case var _ when change.StartsWith("after eating ") || change.StartsWith("after drinking "):
                TipsComeTrueTests.Eat(change[change.IndexOf("ing ", StringComparison.Ordinal)..change.LastIndexOf(" (", StringComparison.Ordinal)][4..]);
                break;

            default:
                throw new NotSupportedException($"Unknown change '{change}'.");
        }
        player.buffs.Dirty = true;

        return () =>
        {
            player.leftRing.Value = null;
            rod.attachments[0] = bait;
            rod.attachments[1] = tackle;
            rod.enchantments.Clear();
            player.Items.Clear();
            player.Items.Add(rod);
            player.fishingLevel.Value = skill;
            player.stats.Set("Book_Void", 0u);
            player.team.sharedDailyLuck.Value = luck;
            player.hasSpecialCharm = false;
            foreach (string id in player.buffs.AppliedBuffs.Keys.ToArray())
                player.buffs.Remove(id);
            foreach (Buff buff in buffs)
                player.buffs.Apply(buff);
            player.buffs.Dirty = true;
        };
    }

    /// <summary>Get whether a line says that the player needs Magic Bait.</summary>
    /// <param name="line">The display text.</param>
    private static bool NeedsMagicBait(string line)
    {
        return line.EndsWith(", with Magic Bait");
    }

    /// <summary>Let the player eat or drink an item.</summary>
    /// <param name="name">The item's display name.</param>
    private static void Eat(string name)
    {
        string id = Game1.objectData.Single(p => p.Value.Buffs?.Count > 0 && ItemRegistry.GetData("(O)" + p.Key).DisplayName == name).Key;
        foreach (Buff buff in ItemRegistry.Create("(O)" + id).GetFoodOrDrinkBuffs())
            Game1.player.buffs.Apply(buff);
    }

    /// <summary>Get whether a condition on a line is a festival.</summary>
    /// <param name="condition">The display text.</param>
    private static bool IsFestival(string condition)
    {
        return condition.StartsWith("during ") && !condition.StartsWith("during the special order ");
    }

    /// <summary>Get whether two lines are for the same source, place, and festival. The best part of the farm can be different.</summary>
    private static bool IsSameSource(FindLine a, FindLine b)
    {
        return
            a.Name == b.Name
            && a.Conditions.FirstOrDefault(TipsComeTrueTests.IsFestival) == b.Conditions.FirstOrDefault(TipsComeTrueTests.IsFestival)
            && a.Places.Select(GetName).SequenceEqual(b.Places.Select(GetName));

        static string GetName(FindPlace place)
        {
            string name = FindPlace.Format([place]);
            return name.StartsWithIgnoreCase("Sunny Farm") ? "Sunny Farm" : name;
        }
    }

    /// <summary>A line in the row, and the sources which it shows.</summary>
    private record ShownLine(FindLine[] Sources, string Text)
    {
        /// <summary>Whether the line shows the odds for now.</summary>
        public bool IsNow => this.Sources.SelectMany(p => p.Recounts).Any(p => p.IsNow);
    }
}
