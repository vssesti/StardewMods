using StardewValley;
using StardewValley.Tools;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>Everything about the player and rod which affects fishing odds.</summary>
/// <param name="FishingLevel">The fishing level, including buffs.</param>
/// <param name="Depth">The distance between the bobber and the nearest land.</param>
/// <param name="Needs">The display text for each thing the player needs for this setup which they don't have now.</param>
internal record FishingSetup(int FishingLevel, int Depth = FishingSetup.MaxDepth, params string[] Needs)
{
    /*********
    ** Fields
    *********/
    /// <summary>The highest distance from land which the game counts.</summary>
    public const int MaxDepth = 5;

    /// <summary>The qualified ID for Magic Bait.</summary>
    private const string MagicBaitId = "(O)908";


    /*********
    ** Accessors
    *********/
    /// <summary>Whether the player uses a Training Rod.</summary>
    public bool IsTrainingRod { get; init; }

    /// <summary>Whether the rod has a Curiosity Lure.</summary>
    public bool HasCuriosityLure { get; init; }

    /// <summary>The qualified item ID for the bait, if any.</summary>
    public string? BaitId { get; init; }

    /// <summary>The bait's internal name, or an empty string if there's no bait.</summary>
    public string BaitName { get; init; } = "";

    /// <summary>The qualified ID of the fish which the bait targets, if any.</summary>
    public string? TargetId { get; init; }

    /// <summary>Whether this is a normal rod without bait or tackle which affects the odds.</summary>
    public bool IsPlainRod => !this.IsTrainingRod && !this.HasCuriosityLure && this.Tries == 1;

    /// <summary>Whether the rod has Magic Bait.</summary>
    public bool HasMagicBait => this.BaitId == FishingSetup.MagicBaitId;

    /// <summary>The number of times that the game tries each catch.</summary>
    public int Tries => this.BaitId is null or "(O)685" ? 1 : 2;


    /*********
    ** Public methods
    *********/
    /// <summary>Get the setup for the rod that the player is holding, or a rod without bait or tackle if they aren't holding one.</summary>
    /// <param name="player">The player.</param>
    public static FishingSetup FromPlayer(Farmer player)
    {
        FishingSetup setup = new(player.FishingLevel);
        if (player.CurrentTool is not FishingRod rod)
            return setup;

        StardewValley.Object? bait = rod.GetBait();
        return setup with
        {
            IsTrainingRod = rod.QualifiedItemId.Contains("TrainingRod"),
            HasCuriosityLure = rod.HasCuriosityLure(),
            BaitId = bait?.QualifiedItemId,
            BaitName = bait?.Name ?? "",
            TargetId = bait is { QualifiedItemId: "(O)SpecificBait", preservedParentSheetIndex.Value: { } fishId } ? ItemRegistry.type_object + fishId : null
        };
    }

    /// <summary>Get this setup with a normal rod that has no bait or tackle.</summary>
    public FishingSetup WithPlainRod()
    {
        return new FishingSetup(this.FishingLevel, this.Depth, this.IsTrainingRod ? [.. this.Needs, I18n.Item_WhereToFind_Condition_NotTrainingRod()] : this.Needs);
    }

    /// <summary>Get the highest number of fish caught at once in the fishing minigame.</summary>
    /// <param name="isBossFish">Whether the fish is a legendary one.</param>
    public int GetMaxFish(bool isBossFish)
    {
        return this.BaitId switch
        {
            "(O)774" when !isBossFish => 2, // Wild Bait
            "(O)ChallengeBait" => 3,
            _ => 1
        };
    }

    /// <summary>Get this setup with a rod that only has Magic Bait.</summary>
    public FishingSetup WithMagicBait()
    {
        return this.WithPlainRod() with
        {
            BaitId = FishingSetup.MagicBaitId,
            Needs = [.. this.Needs, I18n.Item_WhereToFind_Condition_WithBait(name: ItemRegistry.GetDataOrErrorItem(FishingSetup.MagicBaitId).DisplayName)]
        };
    }
}
