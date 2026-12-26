using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using StardewValley;
using StardewValley.Buffs;
using StardewValley.GameData.Locations;
using StardewValley.Internal;
using StardewValley.Locations;
using StardewValley.Menus;
using StardewValley.Monsters;
using StardewValley.Network;
using StardewValley.Objects;
using StardewValley.Tools;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Tests that the game code which was copied by hand hasn't changed.</summary>
/// <remarks>If one of these fails after a game update, compare the named code with the source in the mod, update the source if needed, and then update the fingerprint here.</remarks>
[TestFixture]
internal class CopiedCodeTests
{
    /*********
    ** Fields
    *********/
    /// <summary>Binding flags which match any member declared by a type.</summary>
    private const BindingFlags AnyDeclared = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    /// <summary>The IL instructions by their numeric value.</summary>
    private static readonly Dictionary<short, OpCode> OpCodes = typeof(OpCodes)
        .GetFields(BindingFlags.Static | BindingFlags.Public)
        .Select(field => (OpCode)field.GetValue(null)!)
        .ToDictionary(code => code.Value);


    /*********
    ** Unit tests
    *********/
    /// <summary>Get the copied game code for each source, with its fingerprint in Stardew Valley 1.6.15.</summary>
    public static IEnumerable<TestCaseData> GetSources()
    {
        // geodes
        yield return Case("geodes", "211364301ABE", Methods<Utility>(nameof(Utility.getTreasureFromGeode), nameof(Utility.IsGeode)));

        // monster drops
        yield return Case("drops for any monster", "F9B70CF6B743", [.. Methods<Monster>("parseMonsterInfo", nameof(Monster.InitializeForLocation)), .. Methods<GameLocation>(nameof(GameLocation.monsterDrop)), .. Methods<MineShaft>(nameof(MineShaft.monsterDrop))]);
        yield return Case("slime drops", "311A4E4CEF1A", [.. Constructors<GreenSlime>(), .. Methods<GreenSlime>(nameof(GreenSlime.getExtraDropItems), nameof(GreenSlime.makeTigerSlime), nameof(GreenSlime.makePrismatic)), .. Methods<MineShaft>(nameof(MineShaft.BuffMonsterIfNecessary))]);
        yield return Case("Big Slime drops", "6E54EA6C1015", [.. Constructors<BigSlime>(), .. Methods<BigSlime>(nameof(BigSlime.getExtraDropItems))]);
        yield return Case("golem drops", "0B7BA38F748B", [.. Constructors<RockGolem>(), .. Methods<RockGolem>(nameof(RockGolem.getExtraDropItems)), .. Methods<Utility>(nameof(Utility.getRaccoonSeedForCurrentTimeOfYear))]);
        yield return Case("bat and Haunted Skull drops", "8B6340903375", [.. Constructors<Bat>(), .. Methods<Bat>(nameof(Bat.getExtraDropItems))]);
        yield return Case("bug, grub, and crab drops", "0501AD32FD5E", [.. Constructors<Bug>(), .. Methods<Bug>(nameof(Bug.getExtraDropItems)), .. Constructors<Grub>(), .. Constructors<RockCrab>(), .. Methods<RockCrab>(nameof(RockCrab.makeStickBug))]);
        yield return Case("Skeleton, Ghost, and Mummy drops", "AF5E09D8234E", [.. Methods<Skeleton>(nameof(Skeleton.getExtraDropItems)), .. Methods<Ghost>(nameof(Ghost.getExtraDropItems)), .. Methods<Mummy>(nameof(Mummy.getExtraDropItems))]);
        yield return Case("Serpent, Pepper Rex, and Metal Head drops", "5BA891E500C4", [.. Methods<Serpent>(nameof(Serpent.getExtraDropItems)), .. Methods<DinoMonster>(nameof(DinoMonster.getExtraDropItems)), .. Methods<MetalHead>(nameof(MetalHead.getExtraDropItems))]);

        // monster places
        yield return Case("monsters in the mines", "7E48D77F743D", Methods<MineShaft>(nameof(MineShaft.getMonsterForThisLevel), nameof(MineShaft.spawnFlyingMonsterOffScreen), "adjustLevelChances", "populateLevel", nameof(MineShaft.isDarkArea), nameof(MineShaft.getMineArea)));
        yield return Case("monsters on the farm", "F0DBB8C2CB3C", Methods<Farm>(nameof(Farm.spawnGroundMonsterOffScreen), nameof(Farm.spawnFlyingMonstersOffScreen)));
        yield return Case("monsters in the Secret Woods", "75BBB34C3A22", Methods<Woods>("resetSharedState"));
        yield return Case("monsters in the Mutant Bug Lair", "ECC97A8D0716", Methods<BugLand>(nameof(BugLand.InitializeBugLand)));
        yield return Case("monsters on Ginger Island", "84349D8FF9D1", [.. Methods<IslandWest>("resetSharedState"), .. Methods<IslandSecret>("resetSharedState")]);
        yield return Case("monsters in the volcano", "D5D9C9C1B02D", Methods<VolcanoDungeon>(nameof(VolcanoDungeon.GenerateEntities), nameof(VolcanoDungeon.spawnFlyingMonsterOffScreen)));
        yield return Case("monsters from crates", "C0BF3CEAF5EF", Methods<BreakableContainer>(nameof(BreakableContainer.releaseContents)));
        yield return Case("Truffle Crabs", "1297E30739CD", Methods<FarmAnimal>(nameof(FarmAnimal.DigUpProduce)));

        yield return Case("monsters beside an Obelisk", "9E16FD7DA792", Methods<StardewValley.Object>(nameof(StardewValley.Object.farmerAdjacentAction)));

        // digging
        yield return Case("digging in the mines", "6D6FA6B1E7CC", Methods<MineShaft>(nameof(MineShaft.checkForBuriedItem), nameof(MineShaft.getOreIdForLevel)));

        // fishing
        yield return Case("fishing in the mines", "A279E6CD5A9F", Methods<MineShaft>(nameof(MineShaft.getFish)));
        yield return Case("fishing based on location data", "820177FBBC24", [.. Methods<GameLocation>(nameof(GameLocation.getFish), nameof(GameLocation.GetFishFromLocationData), "CheckGenericFishRequirements"), .. Methods<SpawnFishData>(nameof(SpawnFishData.GetChance))]);
        yield return Case("water depth and cast distance", "E109F634243E", [.. Methods<FishingRod>(nameof(FishingRod.distanceToLand), "getAddedDistance"), .. Methods<GameLocation>(nameof(GameLocation.isTileFishable), nameof(GameLocation.isWaterTile)), .. Methods<Railroad>(nameof(Railroad.isTileFishable))]);
        yield return Case("borrowed fish", "9959CD6E0DF8", Methods(typeof(ItemQueryResolver.DefaultResolvers), nameof(ItemQueryResolver.DefaultResolvers.LOCATION_FISH)));
        yield return Case("special catches on the farm, Ginger Island, and Railroad", "67DECBD6C8A8", [.. Methods<Farm>(nameof(Farm.getFish)), .. Methods<IslandLocation>(nameof(IslandLocation.getFish)), .. Methods<IslandSouthEast>(nameof(IslandSouthEast.getFish)), .. Methods<Railroad>(nameof(Railroad.getFish))]);
        yield return Case("Trout Derby tag", "29C0F13B07AB", Methods<FishingRod>(nameof(FishingRod.doneHoldingFish)));
        yield return Case("season and weather in a location", "BF6E4A9D7DE5", [.. Methods<GameLocation>(nameof(GameLocation.GetSeason), "LoadSeasonOverride", nameof(GameLocation.GetWeather)), .. Methods<LocationWeather>(nameof(LocationWeather.UpdateDailyWeather)), .. Methods<Game1>(nameof(Game1.getWeatherModificationsForDate))]);
        yield return Case("fish caught at once", "B42A077CBAFD", [.. typeof(BobberBar).GetConstructors(CopiedCodeTests.AnyDeclared).Where(p => !p.IsStatic), .. Methods<BobberBar>(nameof(BobberBar.update))]);
        yield return Case("player's levels and luck", "81CB0A0881A0", [.. Methods<Farmer>("get_FishingLevel", "get_LuckLevel", "get_DailyLuck"), .. Methods<Ring>(nameof(Ring.AddEquipmentEffects)), .. Methods<Tool>(nameof(Tool.AddEquipmentEffects))]);
        yield return Case("food and drink", "3C3C7404D2C3", [.. Methods<BuffManager>(nameof(BuffManager.Apply), nameof(BuffManager.GetValues)), .. Iterator<StardewValley.Object>(nameof(StardewValley.Object.GetFoodOrDrinkBuffs)), .. Iterator<StardewValley.Object>(nameof(StardewValley.Object.TryCreateBuffsFromData)), .. typeof(Buff).GetConstructors(CopiedCodeTests.AnyDeclared).Where(p => !p.IsStatic)]);
        yield return Case("rod attachments", "EEB97A5FFC1D", Methods<FishingRod>(nameof(FishingRod.CanUseBait), nameof(FishingRod.CanUseTackle), nameof(FishingRod.HasCuriosityLure), nameof(FishingRod.GetBait)));
        yield return Case("secret notes", "303C6F9B4B07", [.. Methods<GameLocation>(nameof(GameLocation.tryToCreateUnseenSecretNote), nameof(GameLocation.HasUnlockedAreaSecretNotes)), .. Methods(typeof(ItemQueryResolver.DefaultResolvers), nameof(ItemQueryResolver.DefaultResolvers.SECRET_NOTE_OR_ITEM))]);
    }

    /// <summary>Test that the copied game code hasn't changed.</summary>
    [TestCaseSource(nameof(GetSources))]
    public void Unchanged(string source, string expected, MethodBase[] methods)
    {
        string actual = CopiedCodeTests.GetFingerprint(methods);

        Assert.That(actual, Is.EqualTo(expected), $"The game's code for {source} changed since it was copied into the mod. Check that the mod still matches {string.Join(", ", methods.Select(p => $"{p.DeclaringType!.Name}.{p.Name}").Distinct())}.");
    }


    /// <summary>Test that the best daily luck is still 0.1.</summary>
    [Test]
    public void Unchanged_DailyLuck()
    {
        // The game sets this in a very long method which changes often, so only check that part.
        List<string> code = Iterator<Game1>("_newDayAfterFade").SelectMany(CopiedCodeTests.GetInstructions).ToList();
        int index = code.FindIndex(p => p.Contains("sharedDailyLuck"));
        string part = string.Join("\n", code.Skip(index).Take(12));
        Assert.That(CopiedCodeTests.GetFingerprint(part), Is.EqualTo("7DA8891C6859"), $"The game's code for the daily luck changed since it was copied into the mod:\n{part}");
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get a test case for a source.</summary>
    private static TestCaseData Case(string source, string fingerprint, MethodBase[] methods)
    {
        return new TestCaseData(source, fingerprint, methods).SetArgDisplayNames(source);
    }

    /// <summary>Get methods by name.</summary>
    private static MethodBase[] Methods<T>(params string[] names)
    {
        return CopiedCodeTests.Methods(typeof(T), names);
    }

    /// <summary>Get methods by name.</summary>
    private static MethodBase[] Methods(Type type, params string[] names)
    {
        return names
            .SelectMany(name =>
            {
                MethodBase[] methods = type.GetMethods(CopiedCodeTests.AnyDeclared).Where(p => p.Name == name).OrderBy(p => p.ToString(), StringComparer.Ordinal).ToArray<MethodBase>();
                return methods.Length > 0
                    ? methods
                    : throw new InvalidOperationException($"The game no longer has a {type.Name}.{name} method.");
            })
            .ToArray();
    }

    /// <summary>Get the code of a method which returns its values one by one. The compiler moves it into a class of its own.</summary>
    private static MethodBase[] Iterator<T>(string name)
    {
        return CopiedCodeTests
            .Methods<T>(name)
            .Select(method => method.GetCustomAttribute<StateMachineAttribute>()!.StateMachineType.GetMethod("MoveNext", CopiedCodeTests.AnyDeclared)!)
            .ToArray<MethodBase>();
    }

    /// <summary>Get the constructors for a monster.</summary>
    private static MethodBase[] Constructors<T>()
    {
        return typeof(T).GetConstructors(CopiedCodeTests.AnyDeclared).Where(p => !p.IsStatic).OrderBy(p => p.ToString(), StringComparer.Ordinal).ToArray<MethodBase>();
    }

    /// <summary>Get a value which changes if the code for any of the given methods changes.</summary>
    /// <param name="methods">The methods to check.</param>
    private static string GetFingerprint(MethodBase[] methods)
    {
        StringBuilder text = new();
        foreach (MethodBase method in methods)
        {
            text.Append(method).AppendLine();
            foreach (string instruction in CopiedCodeTests.GetInstructions(method))
                text.AppendLine(instruction);
        }

        return CopiedCodeTests.GetFingerprint(text.ToString());
    }

    /// <summary>Get a value which changes if a text changes.</summary>
    /// <param name="text">The text to check.</param>
    private static string GetFingerprint(string text)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..12];
    }

    /// <summary>Get the instructions in a method, with names instead of references which change each time the game is compiled.</summary>
    /// <param name="method">The method to read.</param>
    private static IEnumerable<string> GetInstructions(MethodBase method)
    {
        byte[] code = method.GetMethodBody()!.GetILAsByteArray()!;
        Type[] typeArguments = method.DeclaringType!.GetGenericArguments();
        for (int i = 0; i < code.Length;)
        {
            short value = code[i++];
            if (value == 0xFE)
                value = unchecked((short)(0xFE00 | code[i++]));
            OpCode opCode = CopiedCodeTests.OpCodes[value];

            string operand;
            int size;
            switch (opCode.OperandType)
            {
                case OperandType.InlineNone:
                    (operand, size) = ("", 0);
                    break;

                case OperandType.InlineString:
                    (operand, size) = (method.Module.ResolveString(BitConverter.ToInt32(code, i)), 4);
                    break;

                case OperandType.InlineField:
                case OperandType.InlineMethod:
                case OperandType.InlineType:
                case OperandType.InlineTok:
                    {
                        MemberInfo member = method.Module.ResolveMember(BitConverter.ToInt32(code, i), typeArguments, null)!;
                        (operand, size) = ($"{member.DeclaringType} {member}", 4);
                    }
                    break;

                case OperandType.InlineSwitch:
                    size = 4 + BitConverter.ToInt32(code, i) * 4;
                    operand = Convert.ToHexString(code, i, size);
                    break;

                default:
                    size = opCode.OperandType switch
                    {
                        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                        OperandType.InlineVar => 2,
                        OperandType.InlineI8 or OperandType.InlineR => 8,
                        _ => 4
                    };
                    operand = Convert.ToHexString(code, i, size);
                    break;
            }

            yield return $"{opCode.Name} {Regex.Replace(operand, @"(?<=>d__)\d+", "")}"; // the compiler numbers these classes by their place in the file
            i += size;
        }
    }
}
