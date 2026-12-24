using System.Collections.Generic;
using System.Linq;

namespace Pathoschild.Stardew.LookupAnything.Framework.OwnedItems;

/// <summary>A location name with the info needed to tell it apart from locations with the same name.</summary>
/// <param name="Name">The location's display name.</param>
/// <param name="Position">The position of the building containing the location, if needed to tell it apart.</param>
/// <param name="Number">A number for the location, if the <paramref name="Position"/> doesn't tell it apart.</param>
internal record LocationHeading(string Name, PositionLabel? Position = null, int? Number = null)
{
    /// <summary>Get a distinct heading for each building interior.</summary>
    /// <typeparam name="TKey">The type which identifies an interior.</typeparam>
    /// <param name="interiors">The display name and building position for every interior in the world.</param>
    public static Dictionary<TKey, LocationHeading> ForInteriors<TKey>(IEnumerable<(TKey Key, string Name, PositionLabel? Position)> interiors)
        where TKey : notnull
    {
        Dictionary<TKey, LocationHeading> headings = [];

        foreach (var sameName in interiors.GroupBy(p => p.Name))
        {
            if (sameName.Count() == 1)
            {
                headings[sameName.First().Key] = new LocationHeading(sameName.Key);
                continue;
            }

            foreach (var samePosition in sameName.GroupBy(p => p.Position))
            {
                bool addNumber = samePosition.Count() > 1;
                int number = 0;
                foreach (var interior in samePosition)
                {
                    number++;
                    headings[interior.Key] = new LocationHeading(sameName.Key, samePosition.Key, addNumber ? number : null);
                }
            }
        }

        return headings;
    }
}
