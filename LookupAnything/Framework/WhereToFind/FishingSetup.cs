using StardewValley;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>Everything which affects fishing odds in one place, except when the player fishes there.</summary>
/// <param name="Player">The player's values.</param>
/// <param name="Depth">The distance between the bobber and the nearest land.</param>
/// <param name="Needs">The display text for each thing the player needs for this setup which they don't have now.</param>
internal record FishingSetup(PlayerValues Player, int Depth = FishingSetup.MaxDepth, params string[] Needs)
{
    /*********
    ** Fields
    *********/
    /// <summary>The highest distance from land which the game counts.</summary>
    public const int MaxDepth = 5;


    /*********
    ** Accessors
    *********/
    /// <summary>The fishing level, including any bonus.</summary>
    public int FishingLevel => this.Player.FishingLevel;

    /// <summary>The fishing rod.</summary>
    public RodValues Rod => this.Player.Rod;

    /// <summary>Whether this is a normal rod without bait or tackle which affects the odds.</summary>
    public bool IsPlainRod => !this.Rod.IsTrainingRod && !this.Rod.HasCuriosityLure && this.Tries == 1;

    /// <summary>Whether the rod has Magic Bait.</summary>
    public bool HasMagicBait => this.Rod.BaitId == RodValues.MagicBaitId;

    /// <summary>The number of times that the game tries each catch.</summary>
    public int Tries => this.Rod.BaitId is null or "(O)685" ? 1 : 2;


    /*********
    ** Public methods
    *********/
    /// <summary>Get this setup with a normal rod that has no bait or tackle.</summary>
    public FishingSetup WithPlainRod()
    {
        return this with
        {
            Player = this.Player with { Rod = this.Rod.WithoutAttachments() },
            Needs = this.Rod.IsTrainingRod ? [.. this.Needs, I18n.Item_WhereToFind_Condition_NotTrainingRod()] : this.Needs
        };
    }

    /// <summary>Get this setup with a rod that only has Magic Bait.</summary>
    public FishingSetup WithMagicBait()
    {
        FishingSetup plain = this.WithPlainRod();
        return plain with
        {
            Player = plain.Player with { Rod = plain.Rod with { BaitId = RodValues.MagicBaitId } },
            Needs = [.. this.Needs, I18n.Item_WhereToFind_Condition_WithBait(name: ItemRegistry.GetDataOrErrorItem(RodValues.MagicBaitId).DisplayName)]
        };
    }

    /// <summary>Get this setup for a player with a higher fishing level.</summary>
    /// <param name="level">The fishing level that the player needs.</param>
    public FishingSetup WithFishingLevel(int level)
    {
        return this with
        {
            Player = this.Player.WithFishingLevel(level),
            Needs = [.. this.Needs, I18n.Item_WhereToFind_Condition_FishingLevel(level: level)]
        };
    }

    /// <summary>Get the highest number of fish caught at once in the fishing minigame.</summary>
    /// <param name="isBossFish">Whether the fish is a legendary one.</param>
    public int GetMaxFish(bool isBossFish)
    {
        return this.Rod.BaitId switch
        {
            RodValues.WildBaitId when !isBossFish => 2,
            RodValues.ChallengeBaitId => 3,
            _ => 1
        };
    }
}
