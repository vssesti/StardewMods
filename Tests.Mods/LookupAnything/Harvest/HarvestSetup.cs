using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pathoschild.Stardew.Tests.Mods.LookupAnything.WhereToFind;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything.Harvest;

/// <summary>Starts the game for the tests in this namespace, including what it needs to plant crops and to write dates.</summary>
[SetUpFixture]
internal class HarvestSetup : GameSetup
{
    /// <summary>Load the texture which the game reads when it plants a crop, and SMAPI's texts for dates.</summary>
    [OneTimeSetUp]
    public void SetUpCrops()
    {
        Game1.cropSpriteSheet = Game1.content.Load<Texture2D>("TileSheets\\crops");

        // SMAPI keeps its own texts internal
        FieldInfo field = typeof(SDate).GetField("Translations", BindingFlags.Static | BindingFlags.NonPublic)!;
        object translator = Activator.CreateInstance(field.FieldType, nonPublic: true)!;
        string path = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Game1.content.RootDirectory + "/"))!, "smapi-internal/i18n/default.json");
        Dictionary<string, string> texts = JObject.Parse(File.ReadAllText(path)).ToObject<Dictionary<string, string>>()!;
        field.FieldType.GetMethod("SetTranslations", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .Invoke(translator, [new Dictionary<string, IDictionary<string, string>> { ["default"] = texts.ToDictionary(p => p.Key, p => p.Value) }]);
        field.SetValue(null, translator);
    }
}
