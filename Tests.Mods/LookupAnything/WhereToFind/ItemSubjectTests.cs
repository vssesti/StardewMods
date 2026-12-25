using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FluentAssertions;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything;
using Pathoschild.Stardew.LookupAnything.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.Data;
using Pathoschild.Stardew.LookupAnything.Framework.Fields;
using Pathoschild.Stardew.LookupAnything.Framework.Lookups.Items;
using Pathoschild.Stardew.LookupAnything.Framework.Models;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Tests that <see cref="ItemSubject"/> shows the row.</summary>
[TestFixture]
internal class ItemSubjectTests
{
    /*********
    ** Unit tests
    *********/
    [SetUp]
    public void SetUp()
    {
        GameSetup.Reset();
        Game1.currentLocation = new GameLocation();
        if (!Game1.locations.OfType<CommunityCenter>().Any())
            Game1.locations.Add(new CommunityCenter("CommunityCenter"));
    }

    /// <summary>Test that an item lookup shows the row, and uses the setting for uncaught fish.</summary>
    [TestCase("(O)111", true, true)]
    [TestCase("(O)162", true, true)]
    [TestCase("(O)162", false, false)] // Lava Eel, which only has a fishing line
    [TestCase("(O)24", true, false)] // Parsnip, which has no source yet
    public void ShowsRow(string itemId, bool showUncaughtFish, bool expected)
    {
        Metadata metadata = JsonConvert.DeserializeObject<Metadata>(File.ReadAllText(GameSetup.GetModFile("assets/data.json")), new StringEnumConverter())!;
        GameHelper gameHelper = new(metadata, new TestMonitor([]), Stub.Create<IModRegistry>(), Stub.Create<IReflectionHelper>());
        GameSetup.Set(typeof(GameHelper), gameHelper, "Recipes", new Lazy<RecipeModel[]>([])); // reading the recipes needs the game's menus

        ItemSubject subject = new(
            codex: Stub.Create<ISubjectRegistry>(),
            gameHelper: gameHelper,
            showUncaughtFishSpawnRules: showUncaughtFish,
            showUnknownGiftTastes: false,
            highlightUnrevealedGiftTastes: false,
            showGiftTastes: new ModGiftTasteConfig { Loved = false, Liked = false, Neutral = false, Disliked = false, Hated = false },
            showUnknownRecipes: false,
            showInvalidRecipes: false,
            collapseFieldsConfig: new ModCollapseLargeFieldsConfig(),
            item: ItemRegistry.Create(itemId),
            context: ObjectContext.Inventory,
            knownQuality: true,
            location: null,
            getCropSubject: (_, _, _) => throw new NotSupportedException()
        );

        ICustomField row = subject.GetData().First(field => field is WhereToFindField);
        row.Label.Should().Be("Where to find");
        row.HasValue.Should().Be(expected);
    }


    /*********
    ** Private types
    *********/
    /// <summary>An interface implementation where each method returns the default value.</summary>
    public class Stub : DispatchProxy
    {
        /// <summary>Create a stub.</summary>
        /// <typeparam name="T">The interface to implement.</typeparam>
        public static T Create<T>()
        {
            return DispatchProxy.Create<T, Stub>();
        }

        /// <inheritdoc />
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Type type = targetMethod!.ReturnType;
            return type.IsValueType && type != typeof(void)
                ? Activator.CreateInstance(type)
                : null;
        }
    }
}
