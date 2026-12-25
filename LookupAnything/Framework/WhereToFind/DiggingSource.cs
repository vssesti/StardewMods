using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.Enchantments;
using StardewValley.Locations;
using StardewValley.Tools;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>Finds the mine floors where digging can give an item.</summary>
/// <remarks>Derived from <see cref="MineShaft.checkForBuriedItem"/> and <see cref="MineShaft.getOreIdForLevel"/>. This is copied by hand from the game, and <c>DiggingSourceTests</c> fails if the game no longer matches it.</remarks>
internal class DiggingSource : IItemSource
{
    /*********
    ** Fields
    *********/
    /// <summary>The Skull Cavern floor for which to show the odds, since they change slightly with each floor.</summary>
    private const int SkullCavernFloor = 100;


    /*********
    ** Public methods
    *********/
    /// <inheritdoc />
    public IEnumerable<FindLine> GetLines(Item item, bool showUncaughtFish)
    {
        foreach (MineFloors floors in DiggingSource.GetFloorsWithSoil(isDangerous: Game1.netWorldState.Value.MinesDifficulty > 0))
        {
            // get drop
            bool isSkullCavern = floors.Area == MineArea.SkullCavern;
            SourceDrop? drop = SourceDrop.Combine(DiggingSource.GetDrops(floors.From, isSkullCavern).Where(p => p.Gives(item)), onlyOnePerAttempt: true);
            if (drop is null)
                continue;

            // name the floor if it has a large effect
            FindPlace place = isSkullCavern && item.QualifiedItemId == "(O)386"
                ? new MineFloors(MineArea.SkullCavern, DiggingSource.SkullCavernFloor, DiggingSource.SkullCavernFloor)
                : floors;

            yield return drop.ToLine(I18n.Item_WhereToFind_Digging(), I18n.Item_WhereToFind_Attempt_Dig(), place);
        }
    }

    /// <summary>Get the groups of floors with soil, split where the odds change.</summary>
    /// <param name="isDangerous">Whether to get the floors for the dangerous mines.</param>
    public static MineFloors[] GetFloorsWithSoil(bool isDangerous)
    {
        return [
            new(MineArea.Mines, 2, 19),
            new(MineArea.Mines, 21, isDangerous ? 29 : 39),
            new(MineArea.Mines, 41, 59),
            new(MineArea.Mines, 61, 79),
            new(MineArea.Mines, 81, isDangerous ? 109 : 119),
            new(MineArea.SkullCavern, 1, null)
        ];
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get everything that digging one tile can give.</summary>
    /// <param name="floor">The mine floor.</param>
    /// <param name="isSkullCavern">Whether to get the drops for Skull Cavern instead of the mines.</param>
    private static IEnumerable<SourceDrop> GetDrops(int floor, bool isSkullCavern)
    {
        const string clay = "(O)330";
        const double found = 0.15;
        const double artifact = found * 0.07;
        const double other = found * 0.93;
        const double notOre = other * 0.81;
        const double notClay = notOre * 0.55;

        // artifacts found on any floor
        const double common = artifact * 0.75 / 5;
        bool hasLibrary = Game1.player.hasOrWillReceiveMail("lostBookFound");
        bool hasAllBooks = Game1.netWorldState.Value.LostBooksFound >= 21;
        yield return DiggingSource.Drop("(O)96", common);
        yield return DiggingSource.Drop("(O)110", common);
        yield return DiggingSource.Drop("(O)112", common);
        yield return DiggingSource.Drop("(O)585", common);
        yield return DiggingSource.Drop("(O)102", common, new SourceCondition(I18n.Item_WhereToFind_Condition_LostBookFound(), IsMet: hasLibrary && !hasAllBooks, IsPossible: !hasAllBooks));
        yield return DiggingSource.Drop("(O)770", common, new SourceCondition(I18n.Item_WhereToFind_Condition_AllLostBooksFound(), IsMet: !hasLibrary || hasAllBooks));

        // artifacts found on some floors
        const double local = artifact * 0.25 * 0.75;
        if (isSkullCavern)
            yield return DiggingSource.Drop(clay, local);
        else if (floor < 40)
        {
            yield return DiggingSource.Drop("(O)121", local / 2);
            yield return DiggingSource.Drop("(O)97", local / 2);
        }
        else if (floor < 80)
        {
            yield return DiggingSource.Drop("(O)122", local / 2);
            yield return DiggingSource.Drop("(O)336", local / 2);
        }
        else
            yield return DiggingSource.Drop("(O)99", local);

        // strange dolls
        const double doll = artifact * 0.25 * 0.25;
        yield return DiggingSource.Drop("(O)126", doll / 2);
        yield return DiggingSource.Drop("(O)127", doll / 2);

        // stone or ore
        const double ore = other * 0.19 / 2;
        yield return DiggingSource.Drop("(O)390", ore);
        foreach ((string id, double share) in DiggingSource.GetOres(isSkullCavern ? null : floor))
            yield return DiggingSource.Drop(id, ore * share);

        // clay
        yield return DiggingSource.Drop(clay, notOre * 0.45);

        // geodes
        const double geode = notClay * 0.12;
        yield return DiggingSource.Drop("(O)749", geode * 0.25);
        yield return DiggingSource.Drop(
            isSkullCavern
                ? clay
                : floor switch
                {
                    < 40 => "(O)535",
                    < 80 => "(O)536",
                    _ => "(O)537"
                },
            geode * 0.75
        );

        // cave carrot
        yield return DiggingSource.Drop("(O)78", notClay * 0.88);
    }

    /// <summary>Get the ores found on a floor, and their share of all ore.</summary>
    /// <param name="floor">The mine floor, or <c>null</c> for Skull Cavern.</param>
    private static (string Id, double Share)[] GetOres(int? floor)
    {
        const string copper = "(O)378";
        const string iron = "(O)380";
        const string gold = "(O)384";

        switch (floor)
        {
            case < 20:
                return [(copper, 1)];
            case < 40:
                return [(iron, 0.1), (copper, 0.9)];
            case < 60:
                return [(iron, 0.75), (copper, 0.25)];
            case < 80:
                return [(gold, 0.1), (iron, 0.9 * 0.75), (copper, 0.9 * 0.25)];
            case < 120:
                return [(gold, 0.75), (iron, 0.25 * 0.75), (copper, 0.25 * 0.25)];
            default:
                {
                    const double iridium = 0.01 + DiggingSource.SkullCavernFloor / 2000d;
                    return [("(O)386", iridium), (gold, (1 - iridium) * 0.75), (iron, (1 - iridium) * 0.25 * 0.75), (copper, (1 - iridium) * 0.25 * 0.25)];
                }
        }
    }

    /// <summary>Get a drop.</summary>
    /// <param name="itemId">The qualified item ID.</param>
    /// <param name="chance">The chance to get the item.</param>
    /// <param name="conditions">Everything that must be true to get the item.</param>
    private static SourceDrop Drop(string itemId, double chance, params SourceCondition[] conditions)
    {
        bool canDouble = Game1.player.Items.OfType<Hoe>().Any(hoe => hoe.hasEnchantmentOfType<GenerousEnchantment>());
        return new SourceDrop(itemId, chance, new FindAmount(1, canDouble ? 2 : 1), conditions);
    }
}
