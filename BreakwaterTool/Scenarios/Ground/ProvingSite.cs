using System;
using BreakwaterTool.Layout;
using BreakwaterTool.Styles;
using Unity.Mathematics;

namespace BreakwaterTool.Scenarios.Ground;

/// <summary>
/// A breakwater of the proving ground: its plot of relief, its outline on it, and the verdict the
/// layout must reach there with the site's own look. A test of a style lays the same sites with
/// that style's look. Off-engine tests and in-game scenarios lay the same sites.
/// </summary>
internal sealed class ProvingSite {
  internal required string Name { get; init; }

  /// <summary>
  /// What the site puts to the test, in a few words.
  /// </summary>
  internal required string Shows { get; init; }

  /// <summary>
  /// The plot's first post along x and z.
  /// </summary>
  internal required int2 FirstPost { get; init; }

  /// <summary>
  /// The plot's size, in posts.
  /// </summary>
  internal required int2 Posts { get; init; }

  /// <summary>
  /// The ground's height at a post of the plot, as the heightmap stores it.
  /// </summary>
  internal required Func<int2, ushort> Height { get; init; }

  /// <summary>
  /// The breakwater's outline, in game metres.
  /// </summary>
  internal required float2[] Outline { get; init; }

  /// <summary>
  /// The prefab the site lays through the Custom style, at its defaults, where it takes stones
  /// smaller than any curated style's to reach its scale or its verdict; null for a site laid in
  /// the default style as it comes.
  /// </summary>
  internal string? CustomStone { get; init; }

  internal LayoutVerdict Verdict { get; init; } = LayoutVerdict.Laid;

  /// <summary>
  /// The site's own look, its stone found in a catalog: the game's, or the fixture's off-engine.
  /// </summary>
  internal BreakwaterLook Look(IStoneCatalog catalog) =>
    this.CustomStone is {} stone
      ? BreakwaterLook.Custom(catalog.Resolve([stone]))
      : BreakwaterStyles.Default.Defaults;

  public override string ToString() => this.Name;
}
