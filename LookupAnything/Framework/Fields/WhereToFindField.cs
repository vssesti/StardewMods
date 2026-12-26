using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pathoschild.Stardew.Common;
using Pathoschild.Stardew.LookupAnything.Framework.Lookups;
using Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

namespace Pathoschild.Stardew.LookupAnything.Framework.Fields;

/// <summary>A metadata field which shows where an item can be found, how likely that is, and how to raise the odds.</summary>
internal class WhereToFindField : GenericField
{
    /*********
    ** Fields
    *********/
    /// <summary>The number of pixels by which to indent the tips below a source.</summary>
    private const int TipIndent = 32;

    /// <summary>The row to show.</summary>
    private readonly FindRow Row;

    /// <summary>The link which shows the tips, or <c>null</c> if there are none or they're already shown.</summary>
    private LinkField? TipsLink;

    /// <summary>The clickable area for the <see cref="TipsLink"/>, or <c>null</c> if it isn't on the screen.</summary>
    private Rectangle? TipsLinkArea;


    /*********
    ** Accessors
    *********/
    /// <inheritdoc />
    public override bool MayHaveLinks => this.TipsLink != null || base.MayHaveLinks;


    /*********
    ** Public methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="label">A short field label.</param>
    /// <param name="row">The sources to list.</param>
    /// <param name="collapseConfig">When to collapse the list by default.</param>
    public WhereToFindField(string label, FindRow row, ModCollapseLargeFieldsConfig collapseConfig)
        : base(label, hasValue: row.Lines.Length > 0)
    {
        this.Row = row;

        if (row.HasTips)
            this.TipsLink = new LinkField(label, I18n.Item_WhereToFind_ShowTips(), () => null); // handled in TryGetLinkAt
        if (row.ShouldCollapse(collapseConfig))
            this.CollapseByDefault(I18n.Item_WhereToFind_Show(count: row.Lines.Length));
    }

    /// <inheritdoc />
    public override Vector2? DrawValue(SpriteBatch spriteBatch, SpriteFont font, Vector2 position, float wrapWidth, float visibleHeight)
    {
        float height = 0;
        foreach ((string text, int indent) in this.GetVisibleLines())
        {
            if (height > visibleHeight)
                break;

            height += spriteBatch.DrawTextBlock(font, text, position + new Vector2(indent, height), wrapWidth - indent).Y;
        }

        this.TipsLinkArea = null;
        if (this.TipsLink != null && height <= visibleHeight)
        {
            Vector2 linkPosition = position + new Vector2(0, height);
            Vector2 linkSize = spriteBatch.DrawTextBlock(font, this.TipsLink.Value, linkPosition, wrapWidth);
            this.TipsLinkArea = new Rectangle((int)linkPosition.X, (int)linkPosition.Y, (int)linkSize.X, (int)linkSize.Y);
            height += linkSize.Y;
        }

        return new Vector2(wrapWidth, height);
    }

    /// <inheritdoc />
    public override bool TryGetLinkAt(int x, int y, [NotNullWhen(true)] out ISubject? subject)
    {
        if (this.ExpandLink is null && this.TipsLinkArea?.Contains(x, y) == true)
        {
            this.TipsLink = null;
            this.TipsLinkArea = null;
            subject = null;
            return false;
        }

        return base.TryGetLinkAt(x, y, out subject);
    }

    /// <summary>Get the lines to show above the link, with the number of pixels by which to indent each one.</summary>
    public IEnumerable<(string Text, int Indent)> GetVisibleLines()
    {
        bool showTips = this.TipsLink is null;
        foreach (FindEntry entry in this.Row.Entries)
        {
            yield return (entry.Text, 0);
            if (showTips)
            {
                foreach (string tip in entry.Tips)
                    yield return (tip, WhereToFindField.TipIndent);
            }
        }

        if (showTips)
        {
            foreach (string line in this.Row.AmountTips)
                yield return (line, 0);
        }
    }
}
