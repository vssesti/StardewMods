using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using FluentAssertions;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.Fields;
using Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;
using StardewValley;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Tests for the links in <see cref="WhereToFindField"/>.</summary>
[TestFixture]
internal class WhereToFindFieldTests
{
    /*********
    ** Fields
    *********/
    /// <summary>The position at which to draw the field.</summary>
    private static readonly Vector2 Position = new(100, 50);

    /// <summary>The height of one line in the test font.</summary>
    private const int LineHeight = 20;


    /*********
    ** Unit tests
    *********/
    /// <summary>Test that a click on the link shows the tips and removes the link, and that the sources stay the same.</summary>
    [Test]
    public void ShowTips()
    {
        WhereToFindField field = this.GetField(
            [new FindEntry("Ghost: 8.0%", ["with a ring: 15%"]), new FindEntry("Geode: 5.0%", [])],
            ["More per kill: a book"]
        );
        string[] sources = ["Ghost: 8.0%", "Geode: 5.0%"];

        // before
        field.MayHaveLinks.Should().BeTrue();
        this.GetText(field).Should().Equal(sources);
        this.Draw(field).Should().Be(WhereToFindFieldTests.LineHeight * 3, because: "it draws the sources and the link");

        // click elsewhere
        this.Click(field, line: 0);
        this.Click(field, line: 1);
        this.Click(field, line: 3);
        field.TryGetLinkAt((int)WhereToFindFieldTests.Position.X + 600, 95, out _).Should().BeFalse();
        this.GetText(field).Should().Equal(sources);

        // click link
        this.Click(field, line: 2);
        this.GetText(field).Should().Equal("Ghost: 8.0%", "    with a ring: 15%", "Geode: 5.0%", "More per kill: a book");
        this.Draw(field).Should().Be(WhereToFindFieldTests.LineHeight * 4, because: "the link is gone");
        field.MayHaveLinks.Should().BeFalse();

        // click again
        this.Click(field, line: 2);
        this.GetText(field).Should().HaveCount(4);
    }

    /// <summary>Test that a row without tips has no link, and that a change which only raises the amount is enough for one.</summary>
    [Test]
    public void HasLink()
    {
        FindEntry[] sources = [new FindEntry("Geode: 5.0%", [])];

        WhereToFindField without = this.GetField(sources, []);
        without.MayHaveLinks.Should().BeFalse();
        this.Draw(without).Should().Be(WhereToFindFieldTests.LineHeight);

        WhereToFindField withAmount = this.GetField(sources, ["More per dig: a hoe"]);
        withAmount.MayHaveLinks.Should().BeTrue();
        this.Draw(withAmount).Should().Be(WhereToFindFieldTests.LineHeight * 2);
    }

    /// <summary>Test that a collapsed row only shows the link to its sources first.</summary>
    [Test]
    public void Collapsed()
    {
        WhereToFindField field = this.GetField(Enumerable.Range(1, 11).Select(i => new FindEntry($"Geode {i}: 5.0%", ["with a ring: 15%"])).ToArray(), []);
        field.ExpandLink!.Value!.Single().Text.Should().Be("show 11 sources");

        // first click
        this.Click(field, line: 0);
        field.ExpandLink.Should().BeNull();
        this.GetText(field).Should().HaveCount(11);
        field.MayHaveLinks.Should().BeTrue();

        // second click
        this.Draw(field).Should().Be(WhereToFindFieldTests.LineHeight * 12);
        this.Click(field, line: 11);
        this.GetText(field).Should().HaveCount(22);
        field.MayHaveLinks.Should().BeFalse();
    }

    /// <summary>Test that a link which is scrolled out of view can't be clicked.</summary>
    [Test]
    public void OutOfView()
    {
        WhereToFindField field = this.GetField(Enumerable.Range(1, 9).Select(i => new FindEntry($"Geode {i}: 5.0%", [])).ToArray(), ["More per dig: a hoe"]);

        this.Draw(field);
        this.Draw(field, visibleHeight: 50);
        this.Click(field, line: 9);
        this.GetText(field).Should().HaveCount(9);
    }

    /// <summary>Test that the clickable area moves with the link when the player scrolls.</summary>
    [Test]
    public void Scrolled()
    {
        WhereToFindField field = this.GetField([new FindEntry("Geode: 5.0%", [])], ["More per dig: a hoe"]);

        this.Draw(field);
        this.Draw(field, scroll: 200);
        this.Click(field, line: 1);
        this.GetText(field).Should().HaveCount(1, because: "the link is no longer there");
        this.Click(field, line: 1, scroll: 200);
        this.GetText(field).Should().HaveCount(2);
    }

    /// <summary>Test the text of the link.</summary>
    [Test]
    public void LinkText()
    {
        I18n.Item_WhereToFind_ShowTips().Should().Be("how to improve the odds");
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Create a field.</summary>
    private WhereToFindField GetField(FindEntry[] sources, string[] amountTips)
    {
        return new WhereToFindField("Where to find", new FindRow(sources, amountTips), new ModCollapseLargeFieldsConfig());
    }

    /// <summary>Get the text above the link, where tips are indented by four spaces.</summary>
    private string[] GetText(WhereToFindField field)
    {
        return field.GetVisibleLines().Select(p => (p.Indent > 0 ? "    " : "") + p.Text).ToArray();
    }

    /// <summary>Click the left side of a line.</summary>
    /// <param name="field">The field to click.</param>
    /// <param name="line">The line's index.</param>
    /// <param name="scroll">The number of pixels by which the field is scrolled down.</param>
    private void Click(WhereToFindField field, int line, int scroll = 0)
    {
        field.TryGetLinkAt((int)WhereToFindFieldTests.Position.X + 5, (int)WhereToFindFieldTests.Position.Y - scroll + line * WhereToFindFieldTests.LineHeight + 10, out _).Should().BeFalse(because: "no link opens another page");
    }

    /// <summary>Draw the field like the lookup menu does, and get its height.</summary>
    /// <param name="field">The field to draw.</param>
    /// <param name="visibleHeight">The height of the part which is on the screen.</param>
    /// <param name="scroll">The number of pixels by which the field is scrolled down.</param>
    private float Draw(WhereToFindField field, float visibleHeight = 1000, int scroll = 0)
    {
        // create a sprite batch which collects the text without a graphics device
        const BindingFlags anyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        SpriteBatch batch = (SpriteBatch)FormatterServices.GetUninitializedObject(typeof(SpriteBatch));
        ConstructorInfo batcher = typeof(SpriteBatch).Assembly.GetType("Microsoft.Xna.Framework.Graphics.SpriteBatcher")!.GetConstructors(anyInstance).Single();
        GameSetup.Set(typeof(SpriteBatch), batch, "_batcher", batcher.Invoke(batcher.GetParameters().Select(p => p.ParameterType == typeof(int) ? (object)256 : null).ToArray()));
        GameSetup.Set(typeof(SpriteBatch), batch, "_beginCalled", true);

        return field.DrawValue(batch, Game1.smallFont, WhereToFindFieldTests.Position - new Vector2(0, scroll), wrapWidth: 600, visibleHeight)!.Value.Y;
    }
}
