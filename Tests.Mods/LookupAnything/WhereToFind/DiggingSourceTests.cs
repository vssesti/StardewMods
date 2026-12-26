using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;
using StardewValley;
using StardewValley.Enchantments;
using StardewValley.Locations;
using StardewValley.Tools;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Tests for <see cref="DiggingSource"/> which compare it with the game's own code.</summary>
[TestFixture]
internal class DiggingSourceTests
{
    /*********
    ** Unit tests
    *********/
    [SetUp]
    public void SetUp()
    {
        GameSetup.Reset();
    }

    /// <summary>Get the mine levels to test, with the difficulty and the number of lost books found.</summary>
    public static IEnumerable<TestCaseData> GetLevels()
    {
        (int Level, int Difficulty, int LostBooks)[] levels = [(2, 0, 0), (19, 1, 5), (21, 0, 21), (39, 1, 5), (41, 0, 0), (59, 1, 21), (61, 0, 5), (79, 1, 0), (81, 0, 21), (119, 1, 5), (220, 0, 5)];
        return levels.Select((p, i) => new TestCaseData(p.Level, p.Difficulty, p.LostBooks).SetCategory($"Digging{i}"));
    }

    /// <summary>Test that the odds match the game's code on the first and last floor of each group.</summary>
    [TestCaseSource(nameof(GetLevels))]
    public void MatchesGame(int level, int difficulty, int lostBooks)
    {
        // set up
        if (lostBooks > 0)
            Game1.player.mailReceived.Add("lostBookFound");
        Game1.netWorldState.Value.LostBooksFound = lostBooks;
        Hoe hoe = new();
        if (difficulty > 0)
            hoe.enchantments.Add(new GenerousEnchantment());
        Game1.player.Items.Add(hoe);
        Game1.player.CurrentToolIndex = 0;

        // get lines
        bool isSkullCavern = level > MineFloor.SkullCavernOffset;
        int floor = isSkullCavern ? level - MineFloor.SkullCavernOffset : level;
        Dictionary<string, FindLine> lines = RowData.FindAll(_ => new DiggingSource())
            .Select(p => (Id: p.Key, Line: p.Value.SingleOrDefault(line =>
                line.Conditions.Length == 0
                && line.Places.Single() is MineFloors floors
                && isSkullCavern == (floors.Area == MineArea.SkullCavern)
                && floor >= floors.From
                && floor <= (floors.To ?? int.MaxValue)
            )))
            .Where(p => p.Line != null)
            .ToDictionary(p => p.Id, p => p.Line!);

        // compare
        MineShaft mine = MineFloor.Create(level, difficulty > 0);
        Game1.random = new Random(level);
        new GameOdds(1_000_000, i =>
            {
                if (i % 5000 == 0)
                    mine = MineFloor.Create(level, difficulty > 0);
                if (mine.debris.Count > 0)
                    mine.debris.Clear();
                mine.checkForBuriedItem(5, 5, explosion: false, detectOnly: false, Game1.player);
                return mine.debris.Count > 0
                    ? mine.debris.Select(p => (p.item?.QualifiedItemId ?? ItemRegistry.QualifyItemId(p.itemId.Value), p.item?.Stack ?? p.Chunks.Count))
                    : [];
            })
            .ShouldMatch($"Digging, level {level}", lines);
    }

    /// <summary>Test that the Generous enchantment gives a second item 25% of the time, like the row says.</summary>
    [Test]
    public void MatchesGame_GenerousEnchantment()
    {
        Hoe hoe = new();
        hoe.enchantments.Add(new GenerousEnchantment());
        Game1.player.Items.Add(hoe);
        Game1.player.CurrentToolIndex = 0;

        MineShaft mine = MineFloor.Create(41);
        Game1.random = new Random(9);
        int found = 0, doubled = 0;
        for (int i = 0; i < 300_000; i++)
        {
            if (i % 5000 == 0)
                mine = MineFloor.Create(41); // the game tracks every change to a location's debris, so reusing it gets slower
            if (mine.debris.Count > 0)
                mine.debris.Clear();
            mine.checkForBuriedItem(5, 5, explosion: false, detectOnly: false, Game1.player);
            found += mine.debris.Count > 0 ? 1 : 0;
            doubled += mine.debris.Count > 1 ? 1 : 0;
        }

        TestContext.Out.WriteLine($"GAME Generous enchantment: {doubled / (double)found:P2} of {found}");
        (doubled / (double)found).Should().BeApproximately(0.25, 0.01);
    }

    /// <summary>Test the shown floors and conditions.</summary>
    [Test]
    public void Show()
    {
        RowData.Show("(O)122").Should().Contain("Digging, mine floors 41 to 79: 0.1% (1 in 1,016) per dig");
        RowData.Show("(O)386").Should().Contain("Digging, Skull Cavern floor 100: 0.1% (1 in 1,258) per dig");
        RowData.Show("(O)78").Should().Contain("Digging, mine floors 2 to 119 or Skull Cavern: 5.5% (1 in 18) per dig");
        RowData.Show("(O)102").Should().Equal("Digging, mine floors 2 to 119 or Skull Cavern: 0.2% (1 in 635) per dig, after you find your first Lost Book");

        Game1.netWorldState.Value.MinesDifficulty = 1;
        RowData.Show("(O)99").Should().Contain("Digging, mine floors 81 to 109: 0.2% (1 in 508) per dig");

        Game1.netWorldState.Value.LostBooksFound = 21;
        RowData.Show("(O)102").Should().BeEmpty(because: "there are no lost books left to find");
    }
}
