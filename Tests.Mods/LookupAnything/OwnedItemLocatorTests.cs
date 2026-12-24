using FluentAssertions;
using NUnit.Framework;
using Pathoschild.Stardew.LookupAnything.Framework.OwnedItems;

namespace Pathoschild.Stardew.Tests.Mods.LookupAnything;

/// <summary>Unit tests for <see cref="OwnedItemLocator"/>.</summary>
[TestFixture]
internal class OwnedItemLocatorTests
{
    /*********
    ** Unit tests
    *********/
    /// <summary>Test that only real flavors are recognized.</summary>
    [TestCase("(O)812", "698", "698", TestName = "GetFlavorId_SturgeonRoe")]
    [TestCase("(O)812", null, null, TestName = "GetFlavorId_PlainRoe")]
    [TestCase("(O)340", "376", "376", TestName = "GetFlavorId_PoppyHoney")]
    [TestCase("(O)340", null, "-1", TestName = "GetFlavorId_WildHoney")]
    [TestCase("(O)Example.Mod_Jam", "258", "258", TestName = "GetFlavorId_ModItem")]
    [TestCase("(O)464", "300", null, TestName = "GetFlavorId_FluteBlockPitch")]
    [TestCase("(O)463", "3", null, TestName = "GetFlavorId_DrumBlockPitch")]
    [TestCase("(BC)126", "40", null, TestName = "GetFlavorId_RarecrowHat")]
    public void GetFlavorId(string itemId, string? preservedId, string? expected)
    {
        OwnedItemLocator.GetFlavorId(itemId, preservedId).Should().Be(expected);
    }
}
