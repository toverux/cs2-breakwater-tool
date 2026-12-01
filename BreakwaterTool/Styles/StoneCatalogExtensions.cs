using System.Collections.Generic;
using Unity.Entities;

namespace BreakwaterTool.Styles;

internal static class StoneCatalogExtensions {
  extension(IStoneCatalog catalog) {
    /// <summary>
    /// The stones a choice lays, as <see cref="IStoneCatalog.Expand"/> gives them, each with the
    /// index in the choice of the first prefab that lists it.
    /// </summary>
    internal List<(Entity Stone, int Prop)> ExpandByProp(IReadOnlyList<Entity> choice) {
      var seen = new HashSet<Entity>();
      var stones = new List<(Entity Stone, int Prop)>();

      for (var prop = 0; prop < choice.Count; prop++) {
        foreach (var stone in catalog.Expand([choice[prop]])) {
          if (seen.Add(stone)) {
            stones.Add((stone, prop));
          }
        }
      }

      return stones;
    }
  }
}
