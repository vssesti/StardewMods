using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Unit tests for <see cref="CatchOdds"/>.</summary>
[TestFixture]
internal class CatchOddsTests
{
    /*********
    ** Unit tests
    *********/
    /// <summary>Test that the odds are the same as when following the game's steps for every possible order of the entries.</summary>
    [Test]
    public void MatchesEveryOrder([Values(1, 2, 3, 5, 6)] int count, [Values(null, "a")] string? targetId, [Values(1, 2)] int tries, [Values(1, 2, 3)] int seed)
    {
        // get random entries, including some which always catch something
        Random random = new(seed * 100 + count);
        string[] ids = ["a", "b", "c", "d"];
        CatchEntry[] entries = Enumerable.Range(0, count)
            .Select(i => new CatchEntry(
                Precedence: i % 4 == 3 ? 1 : 0,
                Items: ids.OrderBy(_ => random.Next()).Take(random.Next(1, 3)).Select(id => (id, i == 2 && seed == 2 ? 0.5 : random.NextDouble() / 2)).ToArray()
            ))
            .ToArray();

        // follow the game's steps for each order
        CatchEntry[][] orders = CatchOddsTests.GetOrders(entries).Where(order => order.Zip(order.Skip(1)).All(p => p.First.Precedence <= p.Second.Precedence)).ToArray();
        Dictionary<string, double> expected = [];
        foreach (CatchEntry[] order in orders)
            CatchOddsTests.Follow(expected, Enumerable.Repeat(order, tries).SelectMany(p => p).ToArray(), 0, 1d / orders.Length, targetId, null, 0);

        // compare
        Dictionary<string, double> actual = CatchOdds.Calculate(entries, targetId, tries);
        foreach (string id in ids)
            actual.GetValueOrDefault(id).Should().BeApproximately(expected.GetValueOrDefault(id), 1e-12, $"item {id} should have exact odds");
    }

    /// <summary>Test that the odds stay exact for long lists, where every item in the same position is equally likely.</summary>
    [TestCase(23)]
    [TestCase(150)]
    public void ManyEntries(int count)
    {
        CatchEntry[] entries = Enumerable.Range(0, count).Select(i => new CatchEntry(0, [(i.ToString(), 0.3)])).ToArray();

        Dictionary<string, double> odds = CatchOdds.Calculate(entries, null, 1);

        odds.Should().HaveCount(count);
        odds.Values.Should().OnlyContain(chance => Math.Abs(chance - (1 - Math.Pow(0.7, count)) / count) < 1e-12);
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get every order of some entries.</summary>
    private static IEnumerable<CatchEntry[]> GetOrders(CatchEntry[] entries)
    {
        if (entries.Length <= 1)
            return [entries];

        return entries.SelectMany((first, i) => CatchOddsTests.GetOrders(entries.Where((_, j) => j != i).ToArray()).Select(rest => rest.Prepend(first).ToArray()));
    }

    /// <summary>Follow the game's steps from one entry on, and add the chance of each result.</summary>
    private static void Follow(Dictionary<string, double> odds, CatchEntry[] order, int index, double chance, string? targetId, string? firstSkipped, int skipped)
    {
        if (index == order.Length)
        {
            if (firstSkipped != null)
                odds[firstSkipped] = odds.GetValueOrDefault(firstSkipped) + chance;
            return;
        }

        double nothing = 1;
        foreach ((string id, double itemChance) in order[index].Items)
        {
            nothing -= itemChance;
            if (targetId is null || id == targetId || skipped >= 2)
                odds[id] = odds.GetValueOrDefault(id) + chance * itemChance;
            else
                CatchOddsTests.Follow(odds, order, index + 1, chance * itemChance, targetId, firstSkipped ?? id, skipped + 1);
        }
        CatchOddsTests.Follow(odds, order, index + 1, chance * nothing, targetId, firstSkipped, skipped);
    }
}
