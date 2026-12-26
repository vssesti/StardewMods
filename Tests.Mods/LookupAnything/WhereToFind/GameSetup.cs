using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Runtime.Serialization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Netcode;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;
using StardewValley.Network;
using xTile.Dimensions;
using xTile.Display;
using xTile.Tiles;
using Rectangle = xTile.Dimensions.Rectangle;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;

/// <summary>Starts just enough of the installed game to run its own code without graphics.</summary>
[SetUpFixture]
internal class GameSetup
{
    /*********
    ** Fields
    *********/
    /// <summary>Binding flags which match any member.</summary>
    private const BindingFlags AnyMember = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>The path to the installed game.</summary>
    private static readonly string GamePath = typeof(GameSetup).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .First(p => p.Key == "GamePath").Value!;


    /*********
    ** Public methods
    *********/
    /// <summary>Load the libraries which the game and SMAPI need from the game folder.</summary>
    [ModuleInitializer]
    internal static void ResolveGameLibraries()
    {
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            string? path = new[] { GameSetup.GamePath, Path.Combine(GameSetup.GamePath, "smapi-internal") }
                .Select(folder => Path.Combine(folder, name.Name + ".dll"))
                .FirstOrDefault(File.Exists);
            return path != null ? context.LoadFromAssemblyPath(path) : null;
        };
    }

    /// <summary>Load the game data and the mod's texts.</summary>
    [OneTimeSetUp]
    public void SetUpGame()
    {
        I18n.Init(new DefaultTranslations());

        TestContent content = new(new GameServiceContainer(), Path.Combine(GameSetup.GamePath, "Content"));
        Game1.content = content;
        Game1.game1 = (Game1)FormatterServices.GetUninitializedObject(typeof(Game1));
        GameSetup.Set(typeof(Game1), Game1.game1, "_locations", new List<GameLocation>());
        GameSetup.Set(typeof(Game1), Game1.game1, "xTileContent", content);
        GameSetup.Set(typeof(Game1), null, "_temporaryContent", content);
        GameSetup.Set(typeof(Game1), null, "multiplayer", new Multiplayer());
        Game1.mapDisplayDevice = new NullDisplayDevice();
        Game1.soundBank = new DummySoundBank();
        Game1.uniqueIDForThisGame = 12345;
        Game1.smallFont = Game1.dialogueFont = GameSetup.CreateFont();

        GameSetup.LoadData();
        typeof(ItemRegistry).GetMethod("RegisterItemTypes", GameSetup.AnyMember)!.Invoke(null, null);
        GameSetup.Reset();
    }

    /// <summary>Get the full path to a file in the mod's source code.</summary>
    /// <param name="relativePath">The file path relative to the mod folder.</param>
    /// <param name="sourcePath">The path to this file, which is set automatically.</param>
    public static string GetModFile(string relativePath, [CallerFilePath] string sourcePath = "")
    {
        return Path.Combine(Path.GetDirectoryName(sourcePath)!, "../../../LookupAnything", relativePath);
    }

    /// <summary>Load the unmodified game data.</summary>
    public static void LoadData()
    {
        TestContent content = (TestContent)Game1.content;
        content.ClearCache();

        Game1.objectData = DataLoader.Objects(content);
        Game1.bigCraftableData = DataLoader.BigCraftables(content);
        Game1.toolData = DataLoader.Tools(content);
        Game1.weaponData = DataLoader.Weapons(content);
        Game1.pantsData = DataLoader.Pants(content);
        Game1.shirtData = DataLoader.Shirts(content);
        Game1.locationContextData = DataLoader.LocationContexts(content);
        Game1.locationData = DataLoader.Locations(content);
        Game1.floorPathData = DataLoader.FloorsAndPaths(content);
        Game1.characterData = DataLoader.Characters(content);
        Game1.cropData = DataLoader.Crops(content);
        Game1.farmAnimalData = DataLoader.FarmAnimals(content);
        Game1.fruitTreeData = DataLoader.FruitTrees(content);
        Game1.buildingData = DataLoader.Buildings(content);
        CraftingRecipe.craftingRecipes = DataLoader.CraftingRecipes(content);
        CraftingRecipe.cookingRecipes = DataLoader.CookingRecipes(content);
        ItemRegistry.ResetCache();
    }

    /// <summary>Start again with a new player and world.</summary>
    public static void Reset()
    {
        Game1.netWorldState = new NetRoot<NetWorldState>(new NetWorldState());
        Game1.otherFarmers = new NetRootDictionary<long, Farmer>();
        Game1.random = new Random(1);
        Game1.season = Season.Summer;
        Game1.dayOfMonth = 10;
        Game1.timeOfDay = 1200;
        Game1.whichFarm = 0;
        Game1.whichModFarm = null;
        MineShaft.activeMines.Clear();
        GameWorld.Unload();

        Farmer player = new() { UniqueMultiplayerID = 1 };
        Game1.serverHost = new NetFarmerRoot(player);
        GameSetup.Set(typeof(Farmer), player, "teamRoot", new NetRoot<FarmerTeam>(new FarmerTeam()));
        GameSetup.Set(typeof(Game1), null, "_player", player);
        Game1.buffsDisplay = (BuffsDisplay)FormatterServices.GetUninitializedObject(typeof(BuffsDisplay));
        GameSetup.Set(typeof(BuffsDisplay), Game1.buffsDisplay, "updatedIDs", new HashSet<string>());
        Game1.spawnMonstersAtNight = true;

        player.fishCaught.Add("(O)145", new[] { 1, 1 }); // else the next catch is the tutorial one
    }

    /// <summary>Set the value of any field or property.</summary>
    /// <param name="type">The type which has the member.</param>
    /// <param name="instance">The instance to change, or <c>null</c> for a static member.</param>
    /// <param name="name">The member name.</param>
    /// <param name="value">The value to set.</param>
    public static void Set(Type type, object? instance, string name, object? value)
    {
        if (type.GetField(name, GameSetup.AnyMember) is { } field)
            field.SetValue(instance, value);
        else
            type.GetProperty(name, GameSetup.AnyMember)!.SetValue(instance, value);
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Create a font where every character has the same size.</summary>
    private static SpriteFont CreateFont()
    {
        List<char> characters = Enumerable.Range(' ', '~' - ' ' + 1).Select(p => (char)p).ToList();
        List<Microsoft.Xna.Framework.Rectangle> bounds = characters.Select(_ => new Microsoft.Xna.Framework.Rectangle(0, 0, 10, 20)).ToList();
        return new SpriteFont(TestContent.EmptyTexture, bounds, bounds, characters, lineSpacing: 20, spacing: 0, kerning: characters.Select(_ => new Vector3(0, 10, 0)).ToList(), defaultCharacter: '?');
    }


    /*********
    ** Private types
    *********/
    /// <summary>Loads the game's content without graphics, so textures are empty objects.</summary>
    private class TestContent : LocalizedContentManager
    {
        /// <summary>The empty texture to use for every texture.</summary>
        public static readonly Texture2D EmptyTexture = TestContent.CreateTexture();

        /// <summary>The loaded assets.</summary>
        private readonly Dictionary<string, object> Cache = [];

        public TestContent(IServiceProvider services, string rootDirectory)
            : base(services, rootDirectory) { }

        public void ClearCache()
        {
            this.Cache.Clear();
        }

        public override T Load<T>(string assetName, LanguageCode language)
        {
            if (typeof(T) == typeof(Texture2D))
                return (T)(object)TestContent.EmptyTexture;
            if (assetName.StartsWith("Maps", StringComparison.OrdinalIgnoreCase))
                return base.ReadAsset<T>(assetName, null);

            string key = $"{typeof(T).FullName}:{assetName}";
            if (!this.Cache.TryGetValue(key, out object? asset))
                this.Cache[key] = asset = base.ReadAsset<T>(assetName, null)!;
            return (T)asset;
        }

        public override T Load<T>(string assetName)
        {
            return this.Load<T>(assetName, LanguageCode.en);
        }

        public override LocalizedContentManager CreateTemporary()
        {
            return new TestContent(this.ServiceProvider, this.RootDirectory);
        }

        public override void Unload() { }

        protected override Stream OpenStream(string assetName)
        {
            return base.OpenStream(assetName.Replace('\\', '/'));
        }

        protected override void Dispose(bool disposing) { }

        private static Texture2D CreateTexture()
        {
            Texture2D texture = (Texture2D)FormatterServices.GetUninitializedObject(typeof(Texture2D));
            foreach (FieldInfo field in typeof(Texture2D).GetFields(GameSetup.AnyMember))
            {
                if (field.FieldType == typeof(int) && (field.Name.Contains("width", StringComparison.OrdinalIgnoreCase) || field.Name.Contains("height", StringComparison.OrdinalIgnoreCase)))
                    field.SetValue(texture, 512);
            }
            return texture;
        }
    }

    /// <summary>A display device which draws nothing.</summary>
    private class NullDisplayDevice : IDisplayDevice
    {
        public void LoadTileSheet(TileSheet tileSheet) { }
        public void DisposeTileSheet(TileSheet tileSheet) { }
        public void BeginScene(SpriteBatch b) { }
        public void SetClippingRegion(Rectangle clippingRegion) { }
        public void DrawTile(Tile? tile, Location location, float layerDepth) { }
        public void EndScene() { }
    }

    /// <summary>Provides the mod's English texts.</summary>
    private class DefaultTranslations : ITranslationHelper
    {
        /// <summary>The raw texts by key.</summary>
        private readonly Dictionary<string, string> Texts;

        public DefaultTranslations()
        {
            this.Texts = JObject.Parse(File.ReadAllText(GameSetup.GetModFile("i18n/default.json"))).ToObject<Dictionary<string, string>>()!.ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);
        }

        public string ModID => "Pathoschild.LookupAnything";
        public string Locale => "";
        public LocalizedContentManager.LanguageCode LocaleEnum => LocalizedContentManager.LanguageCode.en;

        public Translation Get(string key)
        {
            return (Translation)Activator.CreateInstance(typeof(Translation), GameSetup.AnyMember & ~BindingFlags.Static, null, new object?[] { "en", key, this.Texts.GetValueOrDefault(key) }, null)!;
        }

        public Translation Get(string key, object? tokens)
        {
            return this.Get(key).Tokens(tokens);
        }

        public IEnumerable<Translation> GetTranslations()
        {
            return this.Texts.Keys.Select(key => this.Get(key));
        }

        public IDictionary<string, Translation> GetInAllLocales(string key, bool withFallback = false)
        {
            throw new NotSupportedException();
        }

        public bool ContainsKey(string key) => this.Texts.ContainsKey(key);
        public IEnumerable<string> GetKeys() => this.Texts.Keys;
    }
}
