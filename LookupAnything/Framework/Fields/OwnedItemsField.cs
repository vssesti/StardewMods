using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pathoschild.Stardew.Common;
using Pathoschild.Stardew.LookupAnything.Framework.OwnedItems;

namespace Pathoschild.Stardew.LookupAnything.Framework.Fields;

/// <summary>A metadata field which shows how many of an item the player owns, and where they are.</summary>
internal class OwnedItemsField : GenericField
{
    /*********
    ** Fields
    *********/
    /// <summary>The number of pixels by which to indent the places within a location.</summary>
    private const int Indent = 20;

    /// <summary>The number of pixels on each side of a color swatch.</summary>
    private const int SwatchMargin = 6;

    /// <summary>The width of a color swatch's border.</summary>
    private const int SwatchBorder = 2;

    /// <summary>The summary text shown above the list.</summary>
    private readonly string Summary;

    /// <summary>The lines listing where the items are.</summary>
    private readonly Line[] Lines;


    /*********
    ** Public methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="label">A short field label.</param>
    /// <param name="summary">The summary text shown above the list.</param>
    /// <param name="owned">The owned items to list.</param>
    /// <param name="collapseConfig">When to collapse the list by default.</param>
    public OwnedItemsField(string label, string summary, OwnedBreakdown owned, ModCollapseLargeFieldsConfig collapseConfig)
        : base(label, summary)
    {
        this.Summary = summary;
        this.Lines = owned.Groups.SelectMany(this.GetLines).ToArray();

        if (collapseConfig.Enabled && owned.PlaceCount > collapseConfig.ItemOwnedPlaces)
            this.CollapseByDefault(I18n.Item_OwnedPlaces_Show(summary: summary, count: owned.PlaceCount));
    }

    /// <inheritdoc />
    public override Vector2? DrawValue(SpriteBatch spriteBatch, SpriteFont font, Vector2 position, float wrapWidth, float visibleHeight)
    {
        float height = spriteBatch.DrawTextBlock(font, this.Summary, position, wrapWidth).Y;

        foreach (Line line in this.Lines)
        {
            if (height > visibleHeight)
                break;

            float indent = line.IsIndented ? OwnedItemsField.Indent : 0;
            height += this.DrawLine(spriteBatch, font, line, position + new Vector2(indent, height), wrapWidth - indent);
        }

        return new Vector2(wrapWidth, height);
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Draw a line to the screen.</summary>
    /// <param name="spriteBatch">The sprite batch being drawn.</param>
    /// <param name="font">The font with which to draw.</param>
    /// <param name="line">The line to draw.</param>
    /// <param name="position">The position at which to draw.</param>
    /// <param name="wrapWidth">The width at which to wrap the text.</param>
    /// <returns>Returns the drawn height.</returns>
    private float DrawLine(SpriteBatch spriteBatch, SpriteFont font, Line line, Vector2 position, float wrapWidth)
    {
        if (line.Swatch is not { } color)
            return spriteBatch.DrawTextBlock(font, line.Name + line.Details, position, wrapWidth).Y;

        // draw name
        Vector2 nameSize = spriteBatch.DrawTextBlock(font, line.Name, position, wrapWidth);

        // draw swatch
        float lineHeight = font.MeasureString("ABC").Y;
        int size = (int)(lineHeight * 0.6f);
        Vector2 swatchPosition = position + new Vector2(nameSize.X + OwnedItemsField.SwatchMargin, (int)((lineHeight - size) / 2));
        spriteBatch.DrawLine(swatchPosition.X, swatchPosition.Y, new Vector2(size), Color.Black);
        spriteBatch.DrawLine(swatchPosition.X + OwnedItemsField.SwatchBorder, swatchPosition.Y + OwnedItemsField.SwatchBorder, new Vector2(size - OwnedItemsField.SwatchBorder * 2), color);

        // draw details
        float detailsOffset = nameSize.X + size + OwnedItemsField.SwatchMargin * 2;
        Vector2 detailsSize = spriteBatch.DrawTextBlock(font, line.Details, position + new Vector2(detailsOffset, 0), wrapWidth - detailsOffset);

        return Math.Max(nameSize.Y, detailsSize.Y);
    }

    /// <summary>Get the lines to show for a group.</summary>
    /// <param name="group">The group to list.</param>
    private IEnumerable<Line> GetLines(OwnedGroup group)
    {
        string heading = this.GetHeadingText(group.Heading);

        // one combined line
        if (group.Kind != OwnedGroupKind.Location)
        {
            foreach (OwnedPlace place in group.Places)
                yield return new Line(I18n.Item_OwnedPlaces_Entry(name: heading, amount: this.GetAmountText(place)));
            yield break;
        }

        // heading + places
        yield return new Line(I18n.Item_OwnedPlaces_Entry(name: heading, amount: group.Count));
        foreach (OwnedPlace place in group.Places)
        {
            string name = place.ContainerCount > 1
                ? I18n.Item_OwnedPlaces_MultipleContainers(count: place.ContainerCount, name: place.Name)
                : place.Name;
            string position = place.Position != null
                ? $", {this.GetPositionText(place.Position)}"
                : "";

            yield return new Line($"- {name}", I18n.Item_OwnedPlaces_Entry(name: position, amount: this.GetAmountText(place)), place.Color, IsIndented: true);
        }
    }

    /// <summary>Get the display text for the number of items in a place.</summary>
    /// <param name="place">The place to describe.</param>
    private string GetAmountText(OwnedPlace place)
    {
        return place.Flavors.Any()
            ? I18n.List(place.Flavors.Select(flavor => I18n.Item_OwnedPlaces_Flavor(count: flavor.Count, name: flavor.Name)))
            : place.Count.ToString();
    }

    /// <summary>Get the display text for a location heading.</summary>
    /// <param name="heading">The heading to describe.</param>
    private string GetHeadingText(LocationHeading heading)
    {
        string text = heading.Name;
        if (heading.Number.HasValue)
            text = I18n.Item_OwnedPlaces_NumberedLocation(name: text, number: heading.Number.Value);
        if (heading.Position != null)
            text = I18n.Item_OwnedPlaces_LocationPosition(name: text, position: this.GetPositionText(heading.Position));
        return text;
    }

    /// <summary>Get the display text for a position.</summary>
    /// <param name="position">The position to describe.</param>
    private string GetPositionText(PositionLabel position)
    {
        return position switch
        {
            PositionLabel.Near near => I18n.Item_OwnedPlaces_Near(name: near.Name),
            PositionLabel.InArea { Area: var area } => area switch
            {
                MapArea.NorthWest => I18n.Item_OwnedPlaces_Area_NorthWest(),
                MapArea.North => I18n.Item_OwnedPlaces_Area_North(),
                MapArea.NorthEast => I18n.Item_OwnedPlaces_Area_NorthEast(),
                MapArea.West => I18n.Item_OwnedPlaces_Area_West(),
                MapArea.Center => I18n.Item_OwnedPlaces_Area_Center(),
                MapArea.East => I18n.Item_OwnedPlaces_Area_East(),
                MapArea.SouthWest => I18n.Item_OwnedPlaces_Area_SouthWest(),
                MapArea.South => I18n.Item_OwnedPlaces_Area_South(),
                MapArea.SouthEast => I18n.Item_OwnedPlaces_Area_SouthEast(),
                _ => throw new NotSupportedException($"Unknown map area '{area}'.")
            },
            _ => throw new NotSupportedException($"Unknown position type '{position.GetType()}'.")
        };
    }

    /// <summary>A line of text to draw.</summary>
    /// <param name="Name">The text to draw before the swatch.</param>
    /// <param name="Details">The text to draw after the swatch.</param>
    /// <param name="Swatch">The color swatch to draw, if any.</param>
    /// <param name="IsIndented">Whether to indent the line.</param>
    private record Line(string Name, string Details = "", Color? Swatch = null, bool IsIndented = false);
}
