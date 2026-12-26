using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Microsoft.Xna.Framework;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Monsters;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Tests that the monsters, soil, and water on real mine floors match the hand-written data.</summary>
[TestFixture]
internal class MineFloorTests
{
    /*********
    ** Fields
    *********/
    /// <summary>The number of groups to split the floors into, so they can be tested side by side.</summary>
    private const int Groups = 10;


    /*********
    ** Unit tests
    *********/
    /// <summary>Get the groups of floors.</summary>
    public static IEnumerable<TestCaseData> GetGroups()
    {
        return Enumerable.Range(0, MineFloorTests.Groups).Select(i => new TestCaseData(i).SetCategory($"Floors{i}"));
    }

    /// <summary>Test that every monster on real floors is listed for those floors, and appears on the first and last floor of its range.</summary>
    [TestCaseSource(nameof(GetGroups))]
    public void MatchesGame(int group)
    {
        GameSetup.Reset();
        Game1.random = new Random(group);
        Game1.player.mailReceived.Add("ccCraftsRoom");
        Game1.player.mailReceived.Add("VisitedQuarryMine");

        Game1.netWorldState.Value.MinesDifficulty = 1; // mark the monsters which only appear in the normal version
        Game1.netWorldState.Value.SkullCavesDifficulty = 1;
        MonsterHabitat[] habitats = MonsterHabitats.GetAll(Game1.player.CombatLevel).ToArray();

        // read real floors
        HashSet<(string Monster, MineArea Area, int Floor, bool IsDangerous)> found = [];
        HashSet<string> errors = [];
        int[] levels = Enumerable.Range(1, 180).Where(level => level % MineFloorTests.Groups == group).ToArray();
        foreach (bool isDangerous in new[] { false, true })
        {
            foreach (int level in levels)
            {
                bool hasSoil = false;
                bool hasWater = false;
                foreach (uint day in MineFloorTests.GetDays(level))
                {
                    // generate floor
                    Game1.stats.DaysPlayed = day;
                    MineShaft.lowestLevelReached = day % 2 == 0 ? 120 : 0;
                    MineShaft mine = MineFloor.Generate(level, isDangerous, (int)day);

                    // check monsters
                    Monster[] monsters = [.. mine.characters.OfType<Monster>(), .. MineFloor.GetRandomMonsters(mine, MineFloorTests.HasNoMonsters(level, isDangerous) ? 0 : 60), .. MineFloorTests.GetFlyingMonsters(mine, count: MineFloorTests.HasNoMonsters(level, isDangerous) ? 0 : 4)];
                    foreach (string name in monsters.Select(p => p.Name).Distinct())
                    {
                        (MineArea area, int floor) = MineFloorTests.GetPlace(mine, name);
                        found.Add((name, area, floor, isDangerous));
                        if (!MineFloorTests.IsKnownException(mine, name, isDangerous) && !habitats.Any(p => p.Monster == name && p.Place is MineFloors range && range.Covers(new MineFloors(area, floor, floor, isDangerous ? MineVersion.Dangerous : MineVersion.Normal))))
                            errors.Add($"{name} appears on {(isDangerous ? "dangerous " : "")}{area} floor {floor}, but the mod doesn't list it there.");
                    }

                    // check tiles
                    hasSoil |= MineFloorTests.HasSoil(mine);
                    hasWater |= MineFloor.GetTiles(mine).Any(p => mine.isWaterTile(p.X, p.Y));
                }

                // check soil
                bool isSkullCavern = level > MineFloor.SkullCavernOffset;
                if (!isSkullCavern && level != MineFloor.SkullCavernOffset)
                {
                    MineFloors[] soil = DiggingSource.GetFloorsWithSoil(isDangerous).Where(p => p.Area == MineArea.Mines).ToArray();
                    if (hasSoil && !soil.Any(p => level >= p.From && level <= p.To))
                        errors.Add($"Floor {level} (dangerous: {isDangerous}) has soil, but the mod doesn't list it.");
                    if (!hasSoil && soil.Any(p => level == p.From || level == p.To) && !MineFloorTests.HasSoilOnRareDays(level, isDangerous))
                        errors.Add($"Floor {level} (dangerous: {isDangerous}) has no soil, but the mod names it as the first or last floor.");
                }

                // check water
                if (hasWater != level is 20 or 60 or 100)
                    errors.Add($"Floor {level} (dangerous: {isDangerous}) has water: {hasWater}, which doesn't match the mod.");
            }
        }

        // check the first and last floor for each monster
        foreach (MonsterHabitat habitat in habitats)
        {
            if (habitat.Place is not MineFloors { Area: not MineArea.QuarryFloors } range || habitat.Monster == "Prismatic Slime")
                continue;

            int offset = range.Area == MineArea.SkullCavern ? MineFloor.SkullCavernOffset : 0;
            string monster = habitat.Monster == "Fly" && range.Version == MineVersion.Dangerous ? "Grub" : habitat.Monster; // grubs turn into flies

            // on the first and last floor
            bool isDangerous = range.Version == MineVersion.Dangerous; // a range for both versions is shown for the normal mines
            foreach (int floor in new[] { range.From, range.To ?? range.From })
            {
                if (
                    levels.Contains(floor + offset)
                    && !found.Contains((monster, range.Area, floor, isDangerous))
                    && !MineFloorTests.HasMonsterOnRareDays(floor + offset, isDangerous, monster)
                )
                    errors.Add($"{habitat.Monster} never appears on {range}, floor {floor}, but the mod lists it as the first or last floor.");
            }

            // in both versions
            bool hasTestedFloor = levels.Any(level => !MineFloorTests.HasNoMonsters(level, isDangerous: false) && level - offset >= range.From && level - offset <= (range.To ?? int.MaxValue));
            if (range.Version == MineVersion.Any && hasTestedFloor && !found.Any(p => p.Monster == monster && p.Area == range.Area && p.IsDangerous && p.Floor >= range.From && p.Floor <= (range.To ?? int.MaxValue)))
                errors.Add($"{habitat.Monster} never appears on dangerous {range}, but the mod lists it for both versions.");
        }

        found.Should().NotBeEmpty();
        if (errors.Count > 0)
            Assert.Fail(string.Join("\n", errors));
    }

    /// <summary>Test that every monster in the game's data is either listed in a place, or known to be unavailable.</summary>
    [Test]
    public void AllMonstersKnown()
    {
        GameSetup.Reset();

        string[] listed = MonsterHabitats.GetAll(Game1.player.CombatLevel).Select(p => p.Monster).Except(["Haunted Skull", "Stick Bug", "Prismatic Slime"]).ToArray(); // not in the data

        DataLoader.Monsters(Game1.content).Keys.Should().BeEquivalentTo(listed.Concat(MonsterHabitats.Unavailable).Distinct());
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get days when a floor has each kind of layout which the game chooses at random.</summary>
    /// <param name="level">The mine level.</param>
    private static IEnumerable<uint> GetDays(int level)
    {
        // usual layouts, before and after reaching the bottom of the mines
        for (uint day = 1; day <= 10; day++)
            yield return day;

        // special layouts
        int infested = 0;
        int slime = 0;
        int quarry = 0;
        for (uint day = 11; day < 2000 && (infested < 3 || slime < 3 || quarry < 3); day++)
        {
            Game1.stats.DaysPlayed = day;
            Random random = Utility.CreateDaySaveRandom(level * 100);
            if (random.NextDouble() < 0.044)
            {
                if (random.NextDouble() < 0.5 ? infested++ < 3 : slime++ < 3)
                    yield return day;
            }
            else if (random.NextDouble() < 0.044 && quarry++ < 3)
                yield return day;
        }
    }

    /// <summary>Get whether the game never adds random monsters to a floor.</summary>
    /// <param name="level">The mine level.</param>
    /// <param name="isDangerous">Whether it's the dangerous version.</param>
    private static bool HasNoMonsters(int level, bool isDangerous)
    {
        return level <= MineFloor.SkullCavernOffset && (level % 10 == 0 || (level == 1 && !isDangerous));
    }

    /// <summary>Get whether a floor has soil on any of the next days. Some floors only have it on rare days after reaching the bottom of the mines.</summary>
    /// <param name="level">The mine level.</param>
    /// <param name="isDangerous">Whether it's the dangerous version.</param>
    private static bool HasSoilOnRareDays(int level, bool isDangerous)
    {
        MineShaft.lowestLevelReached = 120;
        for (uint day = 1; day < 300; day++)
        {
            Game1.stats.DaysPlayed = day;
            if (MineFloorTests.HasSoil(MineFloor.Generate(level, isDangerous, (int)day)))
                return true;
        }
        return false;
    }

    /// <summary>Get whether a monster appears on a floor on any of the next days. For example, a Duggy needs soil.</summary>
    /// <param name="level">The mine level.</param>
    /// <param name="isDangerous">Whether it's the dangerous version.</param>
    /// <param name="monster">The monster name.</param>
    private static bool HasMonsterOnRareDays(int level, bool isDangerous, string monster)
    {
        MineShaft.lowestLevelReached = 120;
        for (uint day = 1; day < 300; day++)
        {
            Game1.stats.DaysPlayed = day;
            MineShaft mine = MineFloor.Generate(level, isDangerous, (int)day);
            if (!mine.isQuarryArea && MineFloor.GetRandomMonsters(mine, 100).Any(p => p.Name == monster))
                return true;
        }
        return false;
    }

    /// <summary>Get whether a generated floor has any soil.</summary>
    /// <param name="mine">The mine floor.</param>
    private static bool HasSoil(MineShaft mine)
    {
        return !mine.isQuarryArea && MineFloor.GetTiles(mine).Any(p => mine.doesTileHaveProperty(p.X, p.Y, "Diggable", "Back") != null);
    }

    /// <summary>Get monsters which fly in from outside the screen.</summary>
    /// <param name="mine">The mine floor.</param>
    /// <param name="count">The number of monsters to get.</param>
    private static IEnumerable<Monster> GetFlyingMonsters(MineShaft mine, int count)
    {
        for (int i = 0; i < count; i++)
        {
            int previousCount = mine.characters.Count;
            mine.spawnFlyingMonsterOffScreen();
            foreach (Monster monster in mine.characters.Skip(previousCount).OfType<Monster>())
                yield return monster;
        }
    }

    /// <summary>Get the place on which a monster was found.</summary>
    /// <param name="mine">The mine floor.</param>
    /// <param name="monster">The monster name.</param>
    private static (MineArea Area, int Floor) GetPlace(MineShaft mine, string monster)
    {
        if (mine.mineLevel > MineFloor.SkullCavernOffset)
            return (MineArea.SkullCavern, mine.mineLevel - MineFloor.SkullCavernOffset);
        if (mine.isQuarryArea)
            return (MineArea.QuarryFloors, mine.mineLevel);
        return (monster == "Big Slime" ? MineArea.SlimeFloors : MineArea.Mines, mine.mineLevel);
    }

    /// <summary>Get whether a monster is left out on purpose.</summary>
    /// <param name="mine">The mine floor.</param>
    /// <param name="monster">The monster name.</param>
    /// <param name="isDangerous">Whether it's the dangerous version.</param>
    private static bool IsKnownException(MineShaft mine, string monster, bool isDangerous)
    {
        return
            (monster == "Bat" && mine.mustKillAllMonstersToAdvance()) // the game adds one if an infested floor is nearly empty
            || (mine.isDinoArea && (monster is "Fly" or "Iridium Bat")) // Fly is listed for prehistoric floors by name
            || (mine.isSlimeArea && mine.loadedMapNumber > 40) // a special layout can have slimes on any floor, but that's on about 0.1% of days after reaching the bottom of the mines
            || (mine.mineLevel == 1 && isDangerous); // the first floor only has monsters in the dangerous mines, with the same drops as floor 2
    }
}
