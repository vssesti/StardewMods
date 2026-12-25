using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pathoschild.Stardew.Common;
using Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

namespace Pathoschild.Stardew.LookupAnything.Framework.Fields;

/// <summary>A metadata field which shows where an item can be found, and how likely that is.</summary>
internal class WhereToFindField : GenericField
{
    /*********
    ** Fields
    *********/
    /// <summary>The lines to show.</summary>
    private readonly string[] Lines;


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
        this.Lines = row.Lines;

        if (row.ShouldCollapse(collapseConfig))
            this.CollapseByDefault(I18n.Item_WhereToFind_Show(count: row.Lines.Length));
    }

    /// <inheritdoc />
    public override Vector2? DrawValue(SpriteBatch spriteBatch, SpriteFont font, Vector2 position, float wrapWidth, float visibleHeight)
    {
        float height = 0;
        foreach (string line in this.Lines)
        {
            if (height > visibleHeight)
                break;

            height += spriteBatch.DrawTextBlock(font, line, position + new Vector2(0, height), wrapWidth).Y;
        }

        return new Vector2(wrapWidth, height);
    }
}
