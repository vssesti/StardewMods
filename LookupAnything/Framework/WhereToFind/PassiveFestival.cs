using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.GameData;
using StardewValley.TokenizableStrings;

namespace Pathoschild.Stardew.LookupAnything.Framework.WhereToFind;

/// <summary>A passive festival, like the Night Market.</summary>
/// <param name="Id">The festival's ID.</param>
/// <param name="Data">The festival's data.</param>
internal record PassiveFestival(string Id, PassiveFestivalData Data)
{
    /*********
    ** Public methods
    *********/
    /// <summary>Get a festival, if it exists.</summary>
    /// <param name="id">The festival's ID.</param>
    public static PassiveFestival? Get(string id)
    {
        return Utility.TryGetPassiveFestivalData(id, out PassiveFestivalData data)
            ? new PassiveFestival(id, data)
            : null;
    }

    /// <summary>Get every festival.</summary>
    public static IEnumerable<PassiveFestival> GetAll()
    {
        return DataLoader.PassiveFestivals(Game1.content).Select(p => new PassiveFestival(p.Key, p.Value));
    }

    /// <summary>Get the locations which the festival replaces with another one.</summary>
    /// <returns>Returns the name of each replaced location, and the location which replaces it.</returns>
    public IEnumerable<KeyValuePair<string, string>> GetReplacedLocations()
    {
        return this.Data.MapReplacements ?? Enumerable.Empty<KeyValuePair<string, string>>();
    }

    /// <summary>Get whether the festival is today.</summary>
    public bool IsToday()
    {
        return Utility.IsPassiveFestivalDay(this.Id);
    }

    /// <summary>Get the display text for a condition which needs this festival, like "during the Night Market (Winter 15 to 17)".</summary>
    public string GetText()
    {
        string season = Utility.getSeasonNameFromNumber((int)this.Data.Season);
        string dates = this.Data.StartDay == this.Data.EndDay
            ? I18n.Item_WhereToFind_FestivalDate(season: season, day: this.Data.StartDay)
            : I18n.Item_WhereToFind_FestivalDate(season: season, day: I18n.Generic_Range(min: this.Data.StartDay, max: this.Data.EndDay));

        return this.Id == "SquidFest"
            ? I18n.Item_WhereToFind_Condition_SquidFest(name: this.GetName(), dates: dates)
            : I18n.Item_WhereToFind_Condition_Festival(name: this.GetName(), dates: dates);
    }


    /*********
    ** Private methods
    *********/
    /// <summary>Get the festival's display name.</summary>
    private string GetName()
    {
        string name = TokenParser.ParseText(this.Data.DisplayName);
        if (!string.IsNullOrWhiteSpace(name))
            return name;

        return this.Id is "SquidFest" or "TroutDerby" // their names are only in the code for the calendar
            ? Game1.content.LoadString($"Strings\\1_6_Strings:{this.Id}")
            : this.Id;
    }
}
