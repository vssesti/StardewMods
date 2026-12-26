using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.Monsters;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>Where each monster appears, and the drops which only exist in the game's code.</summary>
/// <remarks>This is copied by hand from the game, and <c>MonsterSourceTests</c> fails if the game no longer matches it.</remarks>
internal static class MonsterHabitats
{
    /*********
    ** Fields
    *********/
    /// <summary>The share of Green Slimes and Frost Jellies in the mines which only drop a special item. This is 1% on two thirds of the floors.</summary>
    private const double SpecialSlimeShare = 0.01 * 2 / 3;

    /// <summary>The share of slimes in the Quarry Mine which are brown. The others are gray.</summary>
    private const double BrownShareInQuarryMine = 0.365;

    /// <summary>The share of slimes on quarry floors in the mines which are brown. The others are gray.</summary>
    private const double BrownShareOnQuarryFloors = 0.355;

    /// <summary>The monsters in the data which never appear, or which can't be killed.</summary>
    public static readonly string[] Unavailable = ["Cat", "Crow", "Fireball", "Frog", "Skeleton Mage", "Skeleton Warrior", "Spiker"];


    /*********
    ** Public methods
    *********/
    /// <summary>Get everywhere that the game's monsters appear.</summary>
    /// <param name="combatLevel">The player's combat level.</param>
    /// <remarks>Derived from <see cref="StardewValley.Locations.MineShaft.getMonsterForThisLevel"/>, <see cref="Farm.spawnGroundMonsterOffScreen"/>, <see cref="Farm.spawnFlyingMonstersOffScreen"/>, and the other places which create monsters.</remarks>
    public static IEnumerable<MonsterHabitat> GetAll(int combatLevel)
    {
        NamedPlace farm = new(
            I18n.Item_WhereToFind_Place_FarmAtNight(),
            Needs: Game1.spawnMonstersAtNight ? null : I18n.Item_WhereToFind_Condition_NightMonsters()
        );
        NamedPlace quarryMine = new(I18n.Item_WhereToFind_Place_QuarryMine());
        NamedPlace bugLair = new(I18n.Location_BugLand());
        NamedPlace hiddenIslandArea = new(I18n.Item_WhereToFind_Place_IslandSlimeArea());
        NamedPlace volcano = new(I18n.Item_WhereToFind_Place_Volcano());
        NamedPlace obelisk = new(I18n.Item_WhereToFind_Place_Obelisk());

        // slimes
        yield return new("Green Slime", Mines(2, 29), () => SlimeDrops("680", hatchesEgg: true)) { SpecialItemShare = SpecialSlimeShare };
        yield return new("Green Slime", new NamedPlace(I18n.Item_WhereToFind_Place_WoodsGreenSlimes()), () => SlimeDrops("680", hatchesEgg: true));
        yield return new("Green Slime", farm, () => SlimeDrops("680", hatchesEgg: true)) { MaxCombatLevel = 3 };

        yield return new("Frost Jelly", NormalMines(41, 79), FrostJellyDrops) { SpecialItemShare = SpecialSlimeShare };
        yield return new("Frost Jelly", DangerousMines(41, 49), () => SlimeDrops("413", hatchesEgg: true)) { SpecialItemShare = SpecialSlimeShare };
        yield return new("Frost Jelly", new NamedPlace(I18n.Item_WhereToFind_Place_WoodsFrostJellies()), FrostJellyDrops);
        yield return new("Frost Jelly", farm, FrostJellyDrops) { MinCombatLevel = 4, MaxCombatLevel = 7 };

        yield return new("Sludge", NormalMines(81, 119), RedSludgeDrops);
        yield return new("Sludge", DangerousMines(81, 119), () => SlimeDrops("437"));
        yield return new("Sludge", NormalSkullCavern(), () => PurpleSludgeDrops(8 / 41d * (27 / 41d))); // red 151-158 of 118-158, green 23-49 of 23-63
        yield return new("Sludge", DangerousSkullCavern(), () => PurpleSludgeDrops(29 / 60d)); // red 151-179 of 120-179
        yield return new("Sludge", quarryMine, () => QuarrySludgeDrops(BrownShareInQuarryMine, isDangerous: false));
        yield return new("Sludge", QuarryFloors() with { Version = GetNormalVersion() }, () => QuarrySludgeDrops(BrownShareOnQuarryFloors, isDangerous: false));
        yield return new("Sludge", QuarryFloors() with { Version = MineVersion.Dangerous }, () => QuarrySludgeDrops(BrownShareOnQuarryFloors, isDangerous: true));
        yield return new("Sludge", farm, RedSludgeDrops) { MinCombatLevel = 8, MaxCombatLevel = 9 };
        yield return new("Sludge", farm, () => PurpleSludgeDrops(8 / 41d * (27 / 41d))) { MinCombatLevel = 10 };
        yield return new("Sludge", hiddenIslandArea, HiddenSludgeDrops) { ClearsDataDrops = true };

        yield return new("Tiger Slime", volcano, () => TigerSlimeDrops(hatchesEgg: true));
        yield return new("Tiger Slime", new NamedPlace(I18n.Location_IslandWest()), () => TigerSlimeDrops(hatchesEgg: true));
        yield return new("Tiger Slime", hiddenIslandArea, () => TigerSlimeDrops(hatchesEgg: false));

        yield return new("Big Slime", SlimeFloors(6, 29), () => BigSlimeDrops(hasCake: false, isDangerous: false));
        yield return new("Big Slime", SlimeFloors(46, 69), () => BigSlimeDrops(hasCake: true, isDangerous: false));
        yield return new("Big Slime", SlimeFloors(86, 109), () => BigSlimeDrops(hasCake: true, isDangerous: false));
        yield return new("Big Slime", NormalSkullCavern(), () => BigSlimeDrops(hasCake: true, isDangerous: false));
        yield return new("Big Slime", DangerousSkullCavern(), () => BigSlimeDrops(hasCake: true, isDangerous: true));

        yield return new("Prismatic Slime", new NamedPlace(I18n.Item_WhereToFind_Place_PrismaticSlimes()), () => [new("876", 1, MonsterRollTime.Killed, SpawnConditions.DuringSpecialOrder("Wizard2"))]) { DisplayName = I18n.Item_WhereToFind_Monster_PrismaticSlime(), ClearsDataDrops = true };

        // bugs and crabs
        yield return new("Bug", Mines(2, 39));
        yield return new("Bug", SkullCavern(), () => [new("874", 0.1, MonsterRollTime.Killed)]) { DisplayName = I18n.Item_WhereToFind_Monster_ArmoredBug() };
        yield return new("Rock Crab", Mines(2, 29));
        yield return new("Lava Crab", Mines(81, 119));
        yield return new("Iridium Crab", SkullCavern(26));
        yield return new("Truffle Crab", new NamedPlace(I18n.Item_WhereToFind_Place_PigTruffles())) { DisplayName = I18n.Item_WhereToFind_Monster_TruffleCrab() };
        yield return new("False Magma Cap", new NamedPlace(I18n.Item_WhereToFind_Place_VolcanoMushroomFloors()));
        yield return new("Stick Bug", DangerousMines(41, 69), StickBugDrops) { DisplayName = I18n.Item_WhereToFind_Monster_StickBug(), ClearsDataDrops = true };
        yield return new("Duggy", Mines(2, 29));
        yield return new("Magma Duggy", volcano);
        yield return new("Grub", NormalMines(15, 29));
        yield return new("Grub", DangerousMines(41, 49));
        yield return new("Grub", bugLair, () => [new("456", 0.1, MonsterRollTime.Created)]);
        yield return new("Fly", NormalMines(11, 29));
        yield return new("Fly", DangerousMines(41, 49));
        yield return new("Fly", bugLair);
        yield return new("Fly", new NamedPlace(I18n.Item_WhereToFind_Place_SkullCavernPrehistoric()));
        yield return new("Spider", DangerousMines(51, 69));

        // bats
        yield return new("Bat", Mines(31, 39));
        yield return new("Bat", farm);
        yield return new("Frost Bat", Mines(41, 79));
        yield return new("Frost Bat", farm) { MinCombatLevel = 5 };
        yield return new("Lava Bat", Mines(81, 119));
        yield return new("Lava Bat", new MineFloors(MineArea.SkullCavern, 20, 20));
        yield return new("Lava Bat", new MineFloors(MineArea.SkullCavern, 40, 40));
        yield return new("Lava Bat", farm) { MinCombatLevel = 8 };
        yield return new("Iridium Bat", SkullCavern(51));
        yield return new("Iridium Bat", farm) { MinCombatLevel = 10 };
        yield return new("Haunted Skull", DangerousMines(71, 79), HauntedSkullDrops) { DisplayName = I18n.Item_WhereToFind_Monster_HauntedSkull(), ClearsDataDrops = true };
        yield return new("Haunted Skull", quarryMine, HauntedSkullDrops) { DisplayName = I18n.Item_WhereToFind_Monster_HauntedSkull(), ClearsDataDrops = true };
        yield return new("Haunted Skull", QuarryFloors(), HauntedSkullDrops) { DisplayName = I18n.Item_WhereToFind_Monster_HauntedSkull(), ClearsDataDrops = true };
        yield return new("Magma Sprite", volcano);
        yield return new("Magma Sparker", new NamedPlace(I18n.Item_WhereToFind_Place_VolcanoFromFloor(floor: 6)));

        // golems
        yield return new("Stone Golem", Mines(31, 39));
        yield return new("Stone Golem", DangerousMines(15, 29));
        yield return new("Wilderness Golem", farm, () => WildernessGolemDrops(combatLevel));
        yield return new("Iridium Golem", farm with { Name = I18n.Item_WhereToFind_Place_WildernessFarmAtNight() }, () => IridiumGolemDrops(combatLevel)) { DisplayName = I18n.Item_WhereToFind_Monster_IridiumGolem(), MinCombatLevel = 9 };

        // ghosts and undead
        yield return new("Ghost", NormalMines(51, 79), GhostDrops);
        yield return new("Putrid Ghost", DangerousMines(51, 69), GhostDrops);
        yield return new("Carbon Ghost", DangerousMines(31, 39), GhostDrops);
        yield return new("Carbon Ghost", SkullCavern(), GhostDrops);
        yield return new("Skeleton", Mines(71, 79), SkeletonDrops);
        yield return new("Skeleton", quarryMine, SkeletonDrops);
        yield return new("Mummy", SkullCavern(), AncientFruitDrops);

        // shadow people
        yield return new("Shadow Brute", Mines(81, 119));
        yield return new("Shadow Brute", farm) { MinCombatLevel = 8 };
        yield return new("Shadow Shaman", Mines(81, 119));
        yield return new("Shadow Sniper", DangerousMines(81, 119));
        yield return new("Shadow Guy", obelisk);

        // others
        yield return new("Dust Spirit", Mines(41, 79));
        yield return new("Blue Squid", DangerousMines(11, 29));
        yield return new("Squid Kid", Mines(91, 119));
        yield return new("Squid Kid", DangerousSkullCavern());
        yield return new("Metal Head", Mines(81, 119), HardHatDrops);
        yield return new("Hot Head", volcano, HardHatDrops);
        yield return new("Lava Lurk", volcano);
        yield return new("Dwarvish Sentry", new NamedPlace(I18n.Item_WhereToFind_Place_VolcanoCrates()));
        yield return new("Serpent", NormalSkullCavern(), AncientFruitDrops);
        yield return new("Serpent", farm, AncientFruitDrops) { MinCombatLevel = 10 };
        yield return new("Royal Serpent", DangerousSkullCavern(), AncientFruitDrops);
        yield return new("Pepper Rex", SkullCavern(6), PepperRexDrops);
    }


    /*********
    ** Private methods
    *********/
    /****
    ** Places
    ****/
    /// <summary>Get a range of mine floors, in both the normal and dangerous mines.</summary>
    private static MineFloors Mines(int from, int to)
    {
        return new(MineArea.Mines, from, to);
    }

    /// <summary>Get a range of mine floors, only in the normal mines.</summary>
    private static MineFloors NormalMines(int from, int to)
    {
        return new(MineArea.Mines, from, to, GetNormalVersion());
    }

    /// <summary>Get a range of dangerous mine floors.</summary>
    private static MineFloors DangerousMines(int from, int to)
    {
        return new(MineArea.Mines, from, to, MineVersion.Dangerous);
    }

    /// <summary>Get a range of slime floors in the normal mines.</summary>
    private static MineFloors SlimeFloors(int from, int to)
    {
        return new(MineArea.SlimeFloors, from, to, GetNormalVersion());
    }

    /// <summary>Get the quarry floors in the mines.</summary>
    private static MineFloors QuarryFloors()
    {
        return new(MineArea.QuarryFloors, 1, null);
    }

    /// <summary>Get a range of Skull Cavern floors, in both the normal and dangerous version.</summary>
    private static MineFloors SkullCavern(int from = 1)
    {
        return new(MineArea.SkullCavern, from, null);
    }

    /// <summary>Get all floors in the normal Skull Cavern.</summary>
    private static MineFloors NormalSkullCavern()
    {
        return new(MineArea.SkullCavern, 1, null, Game1.netWorldState.Value.SkullCavesDifficulty > 0 ? MineVersion.Normal : MineVersion.Any);
    }

    /// <summary>Get all dangerous Skull Cavern floors.</summary>
    private static MineFloors DangerousSkullCavern()
    {
        return new(MineArea.SkullCavern, 1, null, MineVersion.Dangerous);
    }

    /// <summary>Get the version for a source which only appears in the normal mines, which is only worth mentioning if the mines are dangerous now.</summary>
    private static MineVersion GetNormalVersion()
    {
        return Game1.netWorldState.Value.MinesDifficulty > 0
            ? MineVersion.Normal
            : MineVersion.Any;
    }

    /****
    ** Slime drops
    ****/
    /// <summary>Get the drops for most slimes.</summary>
    /// <param name="eggId">The slime egg which the slime can drop, if any.</param>
    /// <param name="hatchesEgg">Whether the game rolls for the egg a second time when the slime is killed.</param>
    /// <remarks>Derived from the <see cref="GreenSlime"/> constructor and <see cref="GreenSlime.getExtraDropItems"/>.</remarks>
    private static IEnumerable<MonsterRoll> SlimeDrops(string? eggId, bool hatchesEgg = false)
    {
        yield return new("GoldCoin", 0.001, MonsterRollTime.Created) { Amount = new(1, null) };

        if (eggId != null)
        {
            yield return new(eggId, 0.01, MonsterRollTime.Created, HasSlimeHutch());
            if (hatchesEgg)
                yield return new(eggId, 1, MonsterRollTime.Killed, HasSlimeHutch()) { MonsterShare = 0.01 };
        }
    }

    /// <summary>Get the drops for a normal Frost Jelly.</summary>
    private static IEnumerable<MonsterRoll> FrostJellyDrops()
    {
        return [
            .. SlimeDrops("413", hatchesEgg: true),
            new("390", 1, MonsterRollTime.Killed) { MonsterShare = 0.01, Amount = new(2, 2) } // light gray
        ];
    }

    /// <summary>Get the drops for a normal Sludge in the mines.</summary>
    private static IEnumerable<MonsterRoll> RedSludgeDrops()
    {
        return [
            .. SlimeDrops("437"),
            new("384", 1, MonsterRollTime.Killed) { MonsterShare = 0.01 * (269 / 448d), Amount = new(2, 2) } // yellow: red is 200-255, green is 255 for 1%, and blue is red / 2-9
        ];
    }

    /// <summary>Get the drops for a Sludge in the Skull Cavern.</summary>
    /// <param name="purpleShare">The share of slimes which are purple enough to drop iridium ore.</param>
    private static IEnumerable<MonsterRoll> PurpleSludgeDrops(double purpleShare)
    {
        return [
            .. SlimeDrops("439"),
            new("386", 0.08, MonsterRollTime.Created) { Amount = new(1, null) },
            new("337", 0.009, MonsterRollTime.Created),
            new("386", 1, MonsterRollTime.Killed) { MonsterShare = purpleShare / 4, Amount = new(2, 2) },
            new("485", 0.005, MonsterRollTime.Killed) { MonsterShare = purpleShare / 4 }
        ];
    }

    /// <summary>Get the drops for a Sludge on a quarry floor.</summary>
    /// <param name="brownShare">The share of slimes which are brown.</param>
    /// <param name="isDangerous">Whether the game changes the slime's color, which it does after choosing its ore.</param>
    private static IEnumerable<MonsterRoll> QuarrySludgeDrops(double brownShare, bool isDangerous)
    {
        double grayShare = 1 - brownShare;
        return [
            .. SlimeDrops(null),
            new("378", brownShare * 0.33, MonsterRollTime.Created) { Amount = new(1, null) },
            new("380", grayShare * 0.33, MonsterRollTime.Created) { Amount = new(1, null) },
            new("390", 1, MonsterRollTime.Killed) { MonsterShare = isDangerous ? 0 : grayShare * (49 / 80d), Amount = new(2, 2) } // gray is 120-199, and drops stone from 151
        ];
    }

    /// <summary>Get the drops for a Sludge in the hidden slime area on Ginger Island.</summary>
    private static IEnumerable<MonsterRoll> HiddenSludgeDrops()
    {
        return [
            new("394", 0.02, MonsterRollTime.Created),
            new("60", 0.02, MonsterRollTime.Created),
            new("62", 0.02, MonsterRollTime.Created),
            new("797", 0.01, MonsterRollTime.Created),
            new("413", 0.03, MonsterRollTime.Created, HasSlimeHutch()),
            new("766", 0.5, MonsterRollTime.Created) { Amount = new(1, null) }
        ];
    }

    /// <summary>Get the drops for a Tiger Slime.</summary>
    /// <param name="hatchesEgg">Whether the slime can drop an egg.</param>
    private static IEnumerable<MonsterRoll> TigerSlimeDrops(bool hatchesEgg)
    {
        yield return new("(H)91", 0.001, MonsterRollTime.Killed);
        yield return new("831", 0.1, MonsterRollTime.Killed) { Amount = new(1, null) };
        yield return new("829", 0.9 * 0.1, MonsterRollTime.Killed);
        yield return new("833", 0.9 * 0.9 * 0.02, MonsterRollTime.Killed) { Amount = new(1, null) };
        yield return new("835", 0.9 * 0.9 * 0.98 * 0.006, MonsterRollTime.Killed);
        if (hatchesEgg)
            yield return new("857", 1, MonsterRollTime.Killed, HasSlimeHutch()) { MonsterShare = 0.01 };
    }

    /// <summary>Get the drops for a Big Slime.</summary>
    /// <param name="hasCake">Whether the slime can hold a Pink Cake.</param>
    /// <param name="isDangerous">Whether the slime is in the dangerous version.</param>
    /// <remarks>Derived from the <see cref="BigSlime"/> constructor. A slime holds at most one item, and later ones replace the earlier ones.</remarks>
    private static IEnumerable<MonsterRoll> BigSlimeDrops(bool hasCake, bool isDangerous)
    {
        SourceCondition foodBanned = SpawnConditions.DuringSpecialOrderWithRule("SC_NO_FOOD");
        double kept = foodBanned.IsMet ? 0.5 : 1;

        yield return new("930", 1, MonsterRollTime.Killed, foodBanned) { MonsterShare = 0.5 };
        if (isDangerous)
        {
            yield return new("858", 1, MonsterRollTime.Killed) { MonsterShare = 0.1 * kept };
            yield return new("896", 1, MonsterRollTime.Killed) { MonsterShare = 0.9 * 0.005 * kept };
            kept *= 0.9 * 0.995;
        }
        if (hasCake)
            yield return new("221", 1, MonsterRollTime.Killed) { MonsterShare = 0.01 * kept };
    }

    /****
    ** Other drops
    ****/
    /// <summary>Get the drops for a Skeleton.</summary>
    private static IEnumerable<MonsterRoll> SkeletonDrops()
    {
        yield return new("(W)5", 0.04, MonsterRollTime.Killed);
    }

    /// <summary>Get the drops for any ghost.</summary>
    private static IEnumerable<MonsterRoll> GhostDrops()
    {
        bool isFound = Game1.MasterPlayer.hasOrWillReceiveMail("ectoplasmDrop");
        SourceCondition order = SpawnConditions.DuringSpecialOrder("Wizard");
        yield return new("875", 0.095, MonsterRollTime.Killed, order with { IsMet = order.IsMet && !isFound, IsPossible = !isFound });
    }

    /// <summary>Get the drops for a Mummy or serpent.</summary>
    private static IEnumerable<MonsterRoll> AncientFruitDrops()
    {
        yield return new("485", 0.002, MonsterRollTime.Killed);
    }

    /// <summary>Get the drops for a Metal Head or Hot Head.</summary>
    /// <remarks>This depends on the number of kills, so these are the average odds.</remarks>
    private static IEnumerable<MonsterRoll> HardHatDrops()
    {
        yield return new("(H)51", 1, MonsterRollTime.Killed) { MonsterShare = 0.01 };
    }

    /// <summary>Get the drops for a Pepper Rex.</summary>
    private static IEnumerable<MonsterRoll> PepperRexDrops()
    {
        yield return new("107", 0.1, MonsterRollTime.Killed);
        yield return new("580", 0.3, MonsterRollTime.Killed);
        yield return new("583", 0.3, MonsterRollTime.Killed);
        yield return new("584", 0.3, MonsterRollTime.Killed);
    }

    /// <summary>Get the drops for a Stick Bug.</summary>
    /// <remarks>Derived from <see cref="RockCrab.makeStickBug"/>.</remarks>
    private static IEnumerable<MonsterRoll> StickBugDrops()
    {
        yield return new("858", 1, MonsterRollTime.Created) { Amount = new(1, null) };
        yield return new("829", 1, MonsterRollTime.Created);
    }

    /// <summary>Get the drops for a Haunted Skull.</summary>
    /// <remarks>Derived from <see cref="Bat.getExtraDropItems"/>.</remarks>
    private static IEnumerable<MonsterRoll> HauntedSkullDrops()
    {
        const double common = 0.1429;
        const double each = common / 11;
        const double rest = 1 - common;

        // common drops, which exclude the others
        foreach (string id in new[] { "(P)10", "(S)1004", "(S)1014", "(S)1263", "(S)1262", "(P)12" })
            yield return new(id, each / 6, MonsterRollTime.Killed);
        foreach (string id in new[] { "(W)2", "288", "534", "531", "581", "582", "725", "86" })
            yield return new(id, each, MonsterRollTime.Killed);
        yield return new("768", each, MonsterRollTime.Killed) { Amount = new(1, null) };
        yield return new("769", each, MonsterRollTime.Killed) { Amount = new(1, null) };

        bool hasBus = Utility.doesMasterPlayerHaveMailReceivedButNotMailForTomorrow("ccVault");
        yield return new("275", each, MonsterRollTime.Killed, new SourceCondition(I18n.Item_WhereToFind_Condition_BusRepaired(), IsMet: hasBus));
        yield return new("749", each, MonsterRollTime.Killed, new SourceCondition("", IsMet: !hasBus, IsPossible: !hasBus));

        // other drops
        yield return new("273", rest * 0.25, MonsterRollTime.Killed, InSeason(Season.Winter)) { Amount = new(1, null) };
        yield return new("(M)CursedMannequinMale", rest * 0.01 / 2, MonsterRollTime.Killed);
        yield return new("(M)CursedMannequinFemale", rest * 0.01 / 2, MonsterRollTime.Killed);
        yield return new("279", rest * 0.001502, MonsterRollTime.Killed);
    }

    /// <summary>Get the drops for a Wilderness Golem.</summary>
    /// <param name="combatLevel">The player's combat level.</param>
    private static IEnumerable<MonsterRoll> WildernessGolemDrops(int combatLevel)
    {
        return [
            .. AnyGolemDrops(combatLevel),
            new("(H)40", 0.0001, MonsterRollTime.Killed),
            new("273", 0.9999 * 0.0825, MonsterRollTime.Killed, InSeason(Season.Spring)) { Amount = new(2, 5) }
        ];
    }

    /// <summary>Get the drops for an Iridium Golem.</summary>
    /// <param name="combatLevel">The player's combat level.</param>
    private static IEnumerable<MonsterRoll> IridiumGolemDrops(int combatLevel)
    {
        foreach (MonsterRoll roll in AnyGolemDrops(combatLevel))
            yield return roll;

        yield return new("337", 0.03, MonsterRollTime.Created);
        yield return new("337", 0.03, MonsterRollTime.Created);
        yield return new("386", 0.2, MonsterRollTime.Killed) { Amount = new(1, null) };
        yield return new("527", 0.001, MonsterRollTime.Killed);
        yield return new("(H)40", 0.0002, MonsterRollTime.Killed);
        foreach (int number in Enumerable.Range(0, 5))
            yield return new($"SkillBook_{number}", 0.01 / 5, MonsterRollTime.Killed);

        // seeds for the next few weeks, derived from Utility.getRaccoonSeedForCurrentTimeOfYear
        Season current = Game1.season;
        if (Game1.dayOfMonth > (current == Season.Spring ? 23 : 20))
            current = (Season)(((int)current + 1) % 4);
        foreach ((Season season, string id) in new[] { (Season.Spring, "CarrotSeeds"), (Season.Summer, "SummerSquashSeeds"), (Season.Fall, "BroccoliSeeds"), (Season.Winter, "PowdermelonSeeds") })
        {
            SourceCondition condition = new(
                I18n.Item_WhereToFind_Condition_SeasonOrLatePrevious(
                    season: Utility.getSeasonNameFromNumber((int)season),
                    previousSeason: Utility.getSeasonNameFromNumber(((int)season + 3) % 4)
                ),
                IsMet: season == current,
                ShowAlways: true
            );
            yield return new(id, 0.5, MonsterRollTime.Killed, condition) { Amount = new(1, null) };
        }
    }

    /// <summary>Get the drops for either golem on the farm.</summary>
    /// <param name="combatLevel">The player's combat level.</param>
    /// <remarks>Derived from the <see cref="RockGolem"/> constructor.</remarks>
    private static IEnumerable<MonsterRoll> AnyGolemDrops(int combatLevel)
    {
        yield return new("749", 0.05, MonsterRollTime.Created, HasCombatLevel(5, combatLevel));
        yield return new("770", 0.2, MonsterRollTime.Created, HasCombatLevel(5, combatLevel));
        yield return new("386", 0.01, MonsterRollTime.Created, HasCombatLevel(10, combatLevel));
        yield return new("386", 0.01, MonsterRollTime.Created, HasCombatLevel(10, combatLevel));
        yield return new("74", 0.001, MonsterRollTime.Created, HasCombatLevel(10, combatLevel));
    }

    /****
    ** Conditions
    ****/
    /// <summary>Get a condition which is met if a Slime Hutch was ever built.</summary>
    private static SourceCondition HasSlimeHutch()
    {
        return new(I18n.Item_WhereToFind_Condition_SlimeHutchBuilt(), IsMet: Game1.MasterPlayer.mailReceived.Contains("slimeHutchBuilt"));
    }

    /// <summary>Get a condition which is met at a combat level.</summary>
    /// <param name="level">The minimum combat level.</param>
    /// <param name="combatLevel">The player's combat level.</param>
    private static SourceCondition HasCombatLevel(int level, int combatLevel)
    {
        return new(I18n.Item_WhereToFind_Condition_CombatLevel(level: level), IsMet: combatLevel >= level);
    }

    /// <summary>Get a condition which is met in one season.</summary>
    /// <param name="season">The season.</param>
    private static SourceCondition InSeason(Season season)
    {
        return new(SpawnConditions.GetSeasonText([season]), IsMet: Game1.season == season, ShowAlways: true);
    }
}
