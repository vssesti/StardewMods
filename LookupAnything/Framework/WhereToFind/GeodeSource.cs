using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.GameData.Objects;
using StardewValley.ItemTypeDefinitions;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>Finds the geodes which can contain an item, including Artifact Troves and Golden Coconuts.</summary>
/// <remarks>Derived from <see cref="Utility.getTreasureFromGeode"/>. This doesn't include Mystery Boxes.</remarks>
internal class GeodeSource : IItemSource
{
    /*********
    ** Fields
    *********/
    /// <summary>Reads sources, and skips the ones which can't be read.</summary>
    private readonly SourceReader Reader;


    /*********
    ** Public methods
    *********/
    /// <summary>Construct an instance.</summary>
    /// <param name="reader">Reads sources, and skips the ones which can't be read.</param>
    public GeodeSource(SourceReader reader)
    {
        this.Reader = reader;
    }

    /// <inheritdoc />
    public IEnumerable<FindLine> GetLines(Item item, bool showUncaughtFish, PlayerValues player)
    {
        foreach ((string id, ObjectData data) in Game1.objectData)
        {
            if (GeodeSource.IsGeode(id, data))
            {
                foreach (FindLine line in this.Reader.Read($"geode '{id}'", () => GeodeSource.GetLines(id, data, item, player)))
                    yield return line;
            }
        }
    }

    /// <summary>Get whether an object is a geode.</summary>
    /// <param name="id">The object's unqualified item ID.</param>
    /// <param name="data">The object data.</param>
    /// <remarks>Derived from <see cref="Utility.IsGeode"/>.</remarks>
    public static bool IsGeode(string id, ObjectData? data)
    {
        return
            data != null
            && !id.Contains("MysteryBox")
            && (data.GeodeDropsDefaultItems || data.GeodeDrops?.Count > 0);
    }

    /// <summary>Get everything a geode can contain.</summary>
    /// <param name="id">The geode's unqualified item ID.</param>
    /// <param name="data">The geode's object data.</param>
    /// <param name="player">The player's values.</param>
    public static IEnumerable<SourceDrop> GetDrops(string id, ObjectData data, PlayerValues player)
    {
        double left = 1;

        // Qi beans
        SourceCondition beansActive = SpawnConditions.DuringSpecialOrderWithRule("DROP_QI_BEANS");
        yield return new SourceDrop("(O)890", 0.1, new FindAmount(1, 5), beansActive);
        if (beansActive.IsMet)
            left *= 0.9;

        // drops in data
        if (data.GeodeDrops?.Count > 0)
        {
            double reached = data.GeodeDropsDefaultItems ? left / 2 : left;
            left -= reached;

            foreach (ObjectGeodeDropData drop in data.GeodeDrops.OrderBy(p => p.Precedence))
            {
                SpawnConditions spawn = SpawnConditions.Read(drop.Condition, drop.SetFlagOnPickup);
                SourceCondition[] conditions = spawn.GetAll();
                double chance = Math.Clamp(drop.Chance, 0, 1) * spawn.GetChance(player);

                double passed = 0;
                foreach (SpawnItem item in SpawnItems.GetItems(drop))
                {
                    SourceDrop result = new(
                        ItemId: item.ItemId,
                        Chance: reached * chance * item.Share,
                        Amount: SpawnItems.GetAmount(drop, item.ItemId),
                        Conditions: item.Condition != null ? [.. conditions, item.Condition] : conditions
                    )
                    { FlavorId = item.FlavorId };

                    yield return result;
                    if (result.Conditions.All(p => p.IsMet))
                        passed += item.Share ?? 1;
                }

                reached *= 1 - chance * (passed > 0.999999 ? 1 : passed); // avoid leaving a tiny chance due to rounding
            }

            left += reached;
        }

        // default drops
        foreach (SourceDrop drop in GeodeSource.GetDefaultDrops(id, player.DeepestMineLevel))
            yield return drop with { Chance = drop.Chance * left };
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the lines for an item in a geode.</summary>
    /// <param name="id">The geode's unqualified item ID.</param>
    /// <param name="data">The geode's object data.</param>
    /// <param name="item">The item to find.</param>
    /// <param name="player">The player's values.</param>
    private static IEnumerable<FindLine> GetLines(string id, ObjectData data, Item item, PlayerValues player)
    {
        if (GetDrop(player) is not { } drop)
            yield break;

        ParsedItemData geode = ItemRegistry.GetDataOrErrorItem(ItemRegistry.type_object + id);
        string attempt = geode.QualifiedItemId switch
        {
            "(O)275" => I18n.Item_WhereToFind_Attempt_Trove(),
            "(O)791" => I18n.Item_WhereToFind_Attempt_Coconut(),
            _ => I18n.Item_WhereToFind_Attempt_Geode()
        };
        yield return drop.ToLine(geode.DisplayName, attempt, GetDrop, SourceKind.Geode, player);

        SourceDrop? GetDrop(PlayerValues values)
        {
            return SourceDrop.Combine(GeodeSource.GetDrops(id, data, values).Where(p => p.Gives(item)), onlyOnePerAttempt: true);
        }
    }

    /// <summary>Get the drops which only exist in the game's code, with their odds if the geode gives one of them.</summary>
    /// <param name="id">The geode's unqualified item ID.</param>
    /// <param name="deepestMineLevel">The deepest mine floor reached by the player.</param>
    private static IEnumerable<SourceDrop> GetDefaultDrops(string id, int deepestMineLevel)
    {
        FindAmount amount = new(1, 20);

        // stone, clay, or crystal
        yield return new SourceDrop("(O)390", 1 / 4d, amount);
        yield return new SourceDrop("(O)330", 1 / 8d, FindAmount.One);
        switch (id)
        {
            case "749":
                yield return new SourceDrop("(O)82", 1 / 24d, FindAmount.One);
                yield return new SourceDrop("(O)84", 1 / 24d, FindAmount.One);
                yield return new SourceDrop("(O)86", 1 / 24d, FindAmount.One);
                break;

            case "535":
                yield return new SourceDrop("(O)86", 1 / 8d, FindAmount.One);
                break;

            case "536":
                yield return new SourceDrop("(O)84", 1 / 8d, FindAmount.One);
                break;

            default:
                yield return new SourceDrop("(O)82", 1 / 8d, FindAmount.One);
                break;
        }

        // ore or coal
        switch (id)
        {
            case "535":
                yield return new SourceDrop("(O)378", 1 / 6d, amount);
                yield return new SourceDrop("(O)378", 1 / 6d, amount, BeforeFloor(26));
                yield return new SourceDrop("(O)380", 1 / 6d, amount, AfterFloor(26));
                yield return new SourceDrop("(O)382", 1 / 6d, amount);
                break;

            case "536":
                yield return new SourceDrop("(O)378", 1 / 8d, amount);
                yield return new SourceDrop("(O)380", 1 / 8d, amount);
                yield return new SourceDrop("(O)380", 1 / 8d, amount, BeforeFloor(76));
                yield return new SourceDrop("(O)384", 1 / 8d, amount, AfterFloor(76));
                yield return new SourceDrop("(O)382", 1 / 8d, amount);
                break;

            default:
                yield return new SourceDrop("(O)378", 1 / 10d, amount);
                yield return new SourceDrop("(O)380", 1 / 10d, amount);
                yield return new SourceDrop("(O)382", 1 / 10d, amount);
                yield return new SourceDrop("(O)384", 1 / 10d, amount);
                yield return new SourceDrop("(O)386", 1 / 10d, new FindAmount(1, 11));
                break;
        }

        SourceCondition AfterFloor(int floor)
        {
            return new SourceCondition(I18n.Item_WhereToFind_Condition_MineFloorReached(floor: floor), IsMet: deepestMineLevel >= floor);
        }

        SourceCondition BeforeFloor(int floor)
        {
            bool isBefore = deepestMineLevel < floor;
            return new SourceCondition("", IsMet: isBefore, IsPossible: isBefore);
        }
    }
}
