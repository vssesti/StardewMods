using System.Globalization;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Unit tests for <see cref="FindRow"/>.</summary>
[TestFixture]
internal class FindRowTests
{
    /*********
    ** Fields
    *********/
    /// <summary>The culture to restore after each test.</summary>
    private CultureInfo PreviousCulture = null!;


    /*********
    ** Unit tests
    *********/
    [SetUp]
    public void SetUp()
    {
        this.PreviousCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    }

    [TearDown]
    public void TearDown()
    {
        CultureInfo.CurrentCulture = this.PreviousCulture;
    }

    /// <summary>Test how odds are rounded.</summary>
    [TestCase(1, "100% per kill")]
    [TestCase(0.966, "97% per kill")]
    [TestCase(0.105, "11% per kill")]
    [TestCase(0.10, "10% per kill")]
    [TestCase(0.099, "9.9% (1 in 10) per kill")]
    [TestCase(0.08, "8.0% (1 in 13) per kill")]
    [TestCase(1 / 1016d, "0.1% (1 in 1,016) per kill")]
    [TestCase(0.0005, "0.1% (1 in 2,000) per kill")]
    [TestCase(0.0004, "less than 0.1% (1 in 2,500) per kill")]
    [TestCase(0.0000001, "less than 0.1% (1 in 10,000,000) per kill")]
    public void Odds(double chance, string expected)
    {
        this.GetLines(this.Line("Ghost", chance)).Should().Equal($"Ghost: {expected}");
    }

    /// <summary>Test that odds which vary show the highest value.</summary>
    [Test]
    public void Odds_ThatVary()
    {
        this.GetLines(new FindLine("Town", [], new FindOdds.Chance(0.24, "per cast", IsHighest: true), FindAmount.One, "in rain", "6:00 am to 12:00 am"))
            .Should().Equal("Town: up to 24% per cast, in rain, 6:00 am to 12:00 am");
    }

    /// <summary>Test that odds which can't be calculated are shown without a number.</summary>
    [Test]
    public void Odds_Unknown()
    {
        this.GetLines(new FindLine("Strange Geode", [], new FindOdds.Unknown("per geode"), FindAmount.One))
            .Should().Equal("Strange Geode: unknown odds per geode");
    }

    /// <summary>Test how the number of items is shown.</summary>
    [TestCase(1, 1, "50% per kill")]
    [TestCase(5, 5, "50% per kill, 5")]
    [TestCase(1, 4, "50% per kill, 1 to 4")]
    [TestCase(1, null, "50% per kill, 1 or more")]
    public void Amount(int min, int? max, string expected)
    {
        this.GetLines(new FindLine("Ghost", [], new FindOdds.Chance(0.5, "per kill"), new FindAmount(min, max)))
            .Should().Equal($"Ghost: {expected}");
    }

    /// <summary>Test that certain sources are first, then the others from the best to the worst odds, then by name.</summary>
    [Test]
    public void Order()
    {
        this
            .GetLines(
                new FindLine("Strange Geode", [], new FindOdds.Unknown("per geode"), FindAmount.One),
                this.Line("Omni Geode", 0.05),
                this.Line("Ghost", 0.08),
                this.Line("Magma Geode", 0.1 * 0.5),
                this.Line("Iridium Bat", 0.97),
                new FindLine("Sewing machine", [], new FindOdds.Certain("Cloth and Magma Cap"), FindAmount.One),
                new FindLine("Mail", [], new FindOdds.Certain(), FindAmount.One)
            )
            .Should().Equal(
                "Mail",
                "Sewing machine: Cloth and Magma Cap",
                "Iridium Bat: 97% per kill",
                "Ghost: 8.0% (1 in 13) per kill",
                "Magma Geode: 5.0% (1 in 20) per kill",
                "Omni Geode: 5.0% (1 in 20) per kill",
                "Strange Geode: unknown odds per geode"
            );
    }

    /// <summary>Test that a source's places share a line only if they have the same shown odds, amount, and conditions.</summary>
    [Test]
    public void Places_ShareLine()
    {
        FindPlace mines = new MineFloors(MineArea.Mines, 71, 79);
        FindPlace quarry = new NamedPlace("Quarry Mine");
        FindPlace farm = new NamedPlace("farm at night");

        this.GetLines(this.Line("Skeleton", 0.04, mines), this.Line("Skeleton", 0.0400001, quarry), this.Line("Skeleton", 0.03, farm))
            .Should().Equal(
                "Skeleton, mine floors 71 to 79 or Quarry Mine: 4.0% (1 in 25) per kill",
                "Skeleton, farm at night: 3.0% (1 in 33) per kill"
            );
        this.GetLines(this.Line("Skeleton", 0.04, mines), this.Line("Ghost", 0.04, quarry))
            .Should().HaveCount(2, because: "different monsters don't share a line");
    }

    /// <summary>Test that floors are named by their first and last floor.</summary>
    [Test]
    public void Places_Floors()
    {
        this.Places(this.Floors(2, 19), this.Floors(21, 39)).Should().Be("mine floors 2 to 39", because: "floor 20 has no soil or monsters");
        this.Places(this.Floors(2, 39), this.Floors(81, 119)).Should().Be("mine floors 2 to 39 and 81 to 119");
        this.Places(this.Floors(20, 20), this.Floors(60, 60)).Should().Be("mine floors 20 and 60");
        this.Places(this.Floors(100, 100)).Should().Be("mine floor 100");
        this.Places(new MineFloors(MineArea.SlimeFloors, 6, 29), new MineFloors(MineArea.SlimeFloors, 46, 69), new MineFloors(MineArea.SlimeFloors, 86, 109))
            .Should().Be("mine slime floors 6 to 29, 46 to 69 and 86 to 109");
    }

    /// <summary>Test that Skull Cavern floors are counted from 1.</summary>
    [Test]
    public void Places_SkullCavern()
    {
        this.Places(new MineFloors(MineArea.SkullCavern, 1, null)).Should().Be("Skull Cavern");
        this.Places(new MineFloors(MineArea.SkullCavern, 51, null), new NamedPlace("farm at night")).Should().Be("Skull Cavern from floor 51 or farm at night");
        this.Places(new MineFloors(MineArea.SkullCavern, 20, 20), new MineFloors(MineArea.SkullCavern, 40, 40)).Should().Be("Skull Cavern floors 20 and 40");
        this.Places(new MineFloors(MineArea.SkullCavern, 100, 100)).Should().Be("Skull Cavern floor 100");
    }

    /// <summary>Test that a place is only called dangerous if the source isn't on the same normal floors.</summary>
    [Test]
    public void Places_Dangerous()
    {
        this.Places(new MineFloors(MineArea.Mines, 41, 49, MineVersion.Dangerous)).Should().Be("dangerous mine floors 41 to 49");
        this.Places(this.Floors(41, 79), new MineFloors(MineArea.Mines, 41, 69, MineVersion.Dangerous)).Should().Be("mine floors 41 to 79");
        this.Places(this.Floors(11, 29), new MineFloors(MineArea.Mines, 41, 49, MineVersion.Dangerous)).Should().Be("mine floors 11 to 29 or dangerous mine floors 41 to 49");
        this.Places(new MineFloors(MineArea.SkullCavern, 1, null, MineVersion.Dangerous)).Should().Be("dangerous Skull Cavern");
        this.Places(new MineFloors(MineArea.Mines, 51, 79, MineVersion.Normal)).Should().Be("normal mine floors 51 to 79");
        this.Places(new MineFloors(MineArea.Mines, 81, 119, MineVersion.Normal), new MineFloors(MineArea.Mines, 81, 119, MineVersion.Dangerous)).Should().Be("mine floors 81 to 119");
        this.Places(new MineFloors(MineArea.Mines, 41, 79, MineVersion.Normal), new MineFloors(MineArea.Mines, 41, 49, MineVersion.Dangerous)).Should().Be("normal mine floors 41 to 79 or dangerous mine floors 41 to 49");
    }

    /// <summary>Test that a place names what it still needs, and that the lowest requirement is shown.</summary>
    [Test]
    public void Places_Needs()
    {
        this.Places(new NamedPlace("farm at night", Needs: "combat level 8"), new NamedPlace("farm at night", Needs: "combat level 10"), new NamedPlace("Quarry Mine"))
            .Should().Be("farm at night (combat level 8) or Quarry Mine");
        this.Places(new NamedPlace("farm at night", Needs: "combat level 10"), new NamedPlace("farm at night"))
            .Should().Be("farm at night");
    }

    /// <summary>Test when the list is replaced by a link.</summary>
    [TestCase(10, true, 10, false)]
    [TestCase(11, true, 10, true)]
    [TestCase(11, false, 10, false)]
    [TestCase(11, true, 11, false)]
    public void ShouldCollapse(int lines, bool enabled, int limit, bool expected)
    {
        FindRow row = FindRow.Create(Enumerable.Range(1, lines).Select(i => this.Line($"Monster {i}", 0.5)));

        row.ShouldCollapse(new ModCollapseLargeFieldsConfig { Enabled = enabled, ItemFindSources = limit }).Should().Be(expected);
    }

    /// <summary>Test the default limit.</summary>
    [Test]
    public void DefaultLimit()
    {
        new ModCollapseLargeFieldsConfig().ItemFindSources.Should().Be(10);
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the text shown for a set of sources.</summary>
    private string[] GetLines(params FindLine[] lines)
    {
        return FindRow.Create(lines).Lines;
    }

    /// <summary>Get the text shown for a set of places.</summary>
    private string Places(params FindPlace[] places)
    {
        string line = this.GetLines(this.Line("Ghost", 0.5, places)).Single();
        return line["Ghost, ".Length..^": 50% per kill".Length];
    }

    /// <summary>Create a monster line.</summary>
    private FindLine Line(string name, double chance, params FindPlace[] places)
    {
        return new FindLine(name, places, new FindOdds.Chance(chance, "per kill"), FindAmount.One);
    }

    /// <summary>Create a range of mine floors.</summary>
    private FindPlace Floors(int from, int to)
    {
        return new MineFloors(MineArea.Mines, from, to);
    }
}
