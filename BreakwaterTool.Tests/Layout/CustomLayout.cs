using System.Collections.Generic;
using System.Linq;
using BreakwaterTool.Layout;
using BreakwaterTool.Styles;
using Unity.Entities;
using Unity.Mathematics;

namespace BreakwaterTool.Tests.Layout;

/// <summary>
/// The layout entered as the tool enters it, by a style: a test's own shapes laid by the layout's
/// parameters through the Custom style, each shape a prefab of its own.
/// </summary>
internal static class CustomLayout {
  internal static LayoutResult Lay(
    IReadOnlyList<float2> polygon,
    IReadOnlyList<StoneShape> shapes,
    BreakwaterParameters parameters,
    ILayoutHost host,
    IReadOnlyList<bool>? toeEdges = null
  ) {
    var catalog = new Catalog(shapes);

    return BreakwaterStyles.Lay(
      polygon,
      BreakwaterLook.Custom(catalog.Prefabs, parameters),
      catalog,
      host,
      toeEdges
    );
  }

  /// <summary>
  /// The shapes as prefabs numbered from 1, none of them a random prefab.
  /// </summary>
  private sealed class Catalog(IReadOnlyList<StoneShape> shapes) : IStoneCatalog {
    internal Entity[] Prefabs => [
      .. Enumerable.Range(1, shapes.Count)
        .Select(static index => new Entity {
            Index = index,
            Version = 1
          }
        )
    ];

    public Entity[] Resolve(IEnumerable<string> names) => [];

    public List<Entity> Expand(IEnumerable<Entity> choice) => [.. choice];

    public StoneShape Shape(Entity stone) => shapes[stone.Index - 1];
  }
}
