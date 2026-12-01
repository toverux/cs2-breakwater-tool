using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using BreakwaterTool.Layout;
using BreakwaterTool.Scenarios.Ground;
using BreakwaterTool.Styles;
using BreakwaterTool.Tests.Layout;
using Game.Simulation;
using Unity.Collections;
using Unity.Mathematics;

namespace BreakwaterTool.Tests.Scenarios.Ground;

/// <summary>
/// The proving ground's heights, built once per test run, and each site's layout on them.
/// </summary>
internal static class GroundFixture {
  private static readonly Lazy<NativeArray<ushort>> LazyHeights = new(static () =>
    new NativeArray<ushort>(ProvingGround.Heights(), Allocator.Persistent)
  );

  private static readonly ConcurrentDictionary<string, LayoutResult> Layouts = new();

  internal static NativeArray<ushort> Heights => GroundFixture.LazyHeights.Value;

  /// <summary>
  /// The layout's host over the ground, sampled as the game samples its terrain.
  /// </summary>
  internal static FixtureHost Host {
    get {
      var heights = ProvingGround.HeightData(GroundFixture.Heights);

      return new FixtureHost(xz =>
        TerrainUtils.SampleHeight(ref heights, new float3(xz.x, 0f, xz.y))
      );
    }
  }

  /// <summary>
  /// The site's layout by its own look, laid once and shared by the tests that read it.
  /// </summary>
  internal static LayoutResult Layout(ProvingSite site) =>
    GroundFixture.Layouts.GetOrAdd(site.Name, _ => GroundFixture.Lay(site));

  /// <summary>
  /// The site's layout by its own look, laid anew.
  /// </summary>
  internal static LayoutResult Lay(ProvingSite site) =>
    GroundFixture.Lay(site, site.Look(FixtureStones.Catalog));

  /// <summary>
  /// The site's layout by the look of a style under test, its stones the fixture's.
  /// </summary>
  internal static LayoutResult Lay(ProvingSite site, BreakwaterLook look) =>
    BreakwaterStyles.Lay(site.Outline, look, FixtureStones.Catalog, GroundFixture.Host);

  /// <summary>
  /// What a look resolves to on the fixture, as the checks of a layout take it: the shapes it lays,
  /// in the order the layout indexes them, and the layout's parameters.
  /// </summary>
  internal static (IReadOnlyList<StoneShape> Shapes, BreakwaterParameters Parameters) Resolve(
    BreakwaterLook look
  ) {
    var style = BreakwaterStyles.Find(look.Style)!;

    return (
      [
        .. style.StonesOf(look, FixtureStones.Catalog)
          .Select(static stone => FixtureStones.Catalog.Shape(stone.Stone))
      ],
      style.Parameters(look)
    );
  }
}
