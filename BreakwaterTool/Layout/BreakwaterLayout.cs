using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Mathematics;

namespace BreakwaterTool.Layout;

/// <summary>
/// Lays the stones of a breakwater over a polygon, on the terrain: the terrain is the mound, the
/// stones dress it, and the polygon only says where.
/// The toe is the edges it is given, or else the run of the polygon's edges in the bottom share of
/// its points' heights, or every edge when they are level.
/// Each row is a contour of the distance to the whole toe, clipped to the polygon: the first is the
/// toe, the next one row spacing further up the slope, until the polygon holds none (a revetment's
/// crest) or the rows of two sides meet (a jetty's spine). Its stones are placed fresh along it, a
/// stone spacing apart and each between two stones of the row below, a brick bond; a toe line's end
/// turns its rows round it, as on a breakwater's head.
/// The layout resolves its inputs here, and its host runs the laying as jobs, on Burst in the game
/// (<see cref="LayoutWork"/>).
/// </summary>
internal static class BreakwaterLayout {
  /// <summary>
  /// The most stones one breakwater may hold: over it, the layout lays nothing.
  /// A re-lay of this many protected stones costs about 0.6 s of frames, and 128 000 small props
  /// crashed the game in the prototype.
  /// </summary>
  internal const int Guard = 20_000;

  /// <summary>
  /// The farthest from the middle of the map, each way, that a polygon's points may be, in metres:
  /// past any map's edge. Where a float's step swallows a cell of the field or a stone spacing, the
  /// layout would throw or never end.
  /// </summary>
  private const float Farthest = 32_768f;

  /// <param name="polygon">The breakwater's outline, in game metres, not closed.</param>
  /// <param name="shapes">The stones to lay; <see cref="LaidStone.Shape"/> indexes them.</param>
  /// <param name="toeEdges">
  /// Per edge, from point i to i + 1, whether it is toe; null, or a list of another length or
  /// without a toe edge, leaves the choice to <see cref="ToeEdges"/>.
  /// </param>
  /// <param name="props">
  /// Per shape, which of the chosen props lists its stone, as an index. Null takes the shapes as
  /// one prop.
  /// </param>
  internal static LayoutResult Lay(
    IReadOnlyList<float2> polygon,
    IReadOnlyList<StoneShape> shapes,
    BreakwaterParameters parameters,
    ILayoutHost host,
    IReadOnlyList<bool>? toeEdges = null,
    IReadOnlyList<int>? props = null
  ) {
    var area = BreakwaterLayout.Area(polygon);

    if (polygon.Count < 3 ||
      polygon.Any(static point => !math.all(math.abs(point) <= BreakwaterLayout.Farthest)) ||
      area <= 0f) {
      return new LayoutResult {
        Verdict = LayoutVerdict.NoArea
      };
    }

    if (shapes.Count == 0) {
      return new LayoutResult {
        Verdict = LayoutVerdict.NoStone
      };
    }

    var (kept, centres, spacings, estimate, overLimit) =
      BreakwaterLayout.Choose(area, shapes, parameters, props);

    var leftOut = Enumerable.Range(0, shapes.Count).Except(kept).Except(overLimit).ToArray();
    var (stoneSpacing, rowSpacing) = (spacings.x, spacings.y);

    // Stones that show no footprint leave nothing to space the rows by.
    if (!math.all(math.isfinite(spacings) & (spacings > 0f))) {
      return new LayoutResult {
        Verdict = LayoutVerdict.NoStone,
        LeftOut = leftOut,
        OverLimit = overLimit
      };
    }

    var toe = toeEdges is not null && toeEdges.Count == polygon.Count && toeEdges.Contains(true)
      ? toeEdges.ToArray()
      : BreakwaterLayout.ToeEdges(polygon, host, parameters);

    if (estimate > BreakwaterLayout.Guard) {
      return new LayoutResult {
        Verdict = LayoutVerdict.OverGuard,
        Estimate = (int) Math.Min(estimate, int.MaxValue),
        ToeEdges = toe,
        LeftOut = leftOut,
        OverLimit = overLimit,
        StoneSpacing = stoneSpacing,
        RowSpacing = rowSpacing
      };
    }

    var cell = BreakwaterLayout.Cell(math.min(stoneSpacing, rowSpacing));
    var grid = FieldGrid.Over(polygon, cell);
    var (stones, rows) = LayStones();

    // Rows close up on steep ground, so a slope can hold more stones than its area's estimate.
    if (stones.Length > BreakwaterLayout.Guard) {
      return new LayoutResult {
        Verdict = LayoutVerdict.OverGuard,
        Estimate = (int) estimate,
        ToeEdges = toe,
        LeftOut = leftOut,
        OverLimit = overLimit,
        Rows = rows,
        FieldCells = grid.NodeCount,
        StoneSpacing = stoneSpacing,
        RowSpacing = rowSpacing
      };
    }

    return new LayoutResult {
      Verdict = LayoutVerdict.Laid,
      Stones = stones,
      Estimate = (int) estimate,
      ToeEdges = toe,
      LeftOut = leftOut,
      OverLimit = overLimit,
      Rows = rows,
      FieldCells = grid.NodeCount,
      StoneSpacing = stoneSpacing,
      RowSpacing = rowSpacing
    };

    // The jobs' inputs and outputs live as long as the host runs them.
    (LaidStone[] Stones, int Rows) LayStones() {
      using var points = new NativeArray<float2>([.. polygon], Allocator.TempJob);
      using var isToe = new NativeArray<bool>(toe, Allocator.TempJob);

      using var distances = new NativeArray<float>(
        grid.NodeCount,
        Allocator.TempJob,
        NativeArrayOptions.UninitializedMemory
      );

      using var shapeData = new NativeArray<ShapeData>(
        [
          .. shapes.Select((shape, i) =>
            new ShapeData(centres[i], shape.Angle, shape.MinY, shape.MaxY)
          )
        ],
        Allocator.TempJob
      );

      using var keptShapes = new NativeArray<int>(kept, Allocator.TempJob);
      using var laid = new NativeList<LaidStone>(Allocator.TempJob);
      using var rowCount = new NativeReference<int>(Allocator.TempJob);
      var outline = new Outline(points, isToe);
      var meanHeight = kept.Average(i => shapes[i].Height);

      host.Run(
        new ToeDistanceJob {
          outline = outline,
          grid = grid,
          distances = distances
        },
        new LayoutWork {
          outline = outline,
          grid = grid,
          distances = distances,
          shapes = shapeData,
          kept = keptShapes,
          settings = BreakwaterLayout.Settings(parameters, spacings, meanHeight),
          stones = laid,
          rows = rowCount
        }
      );

      return (laid.AsArray().ToArray(), rowCount.Value);
    }
  }

  /// <summary>
  /// The polygon's area, whichever way it turns, by the shoelace formula.
  /// </summary>
  internal static float Area(IReadOnlyList<float2> polygon) {
    var twice = 0f;

    for (var i = 0; i < polygon.Count; i++) {
      var a = polygon[i];
      var b = polygon[(i + 1) % polygon.Count];

      twice += (a.x * b.y) - (a.y * b.x);
    }

    return Math.Abs(twice) / 2f;
  }

  /// <summary>
  /// The shapes a layout lays over an area, and why it leaves out the others.
  /// The size tolerance keeps the shapes whose footprint area is within it of the median one.
  /// While their estimate passes <see cref="Guard"/>, the chosen prop whose median footprint is the
  /// smallest is left out, and the tolerance applied again to the rest: what the player would get
  /// by removing it. Where the last prop alone still passes, every prop stays, and none is laid.
  /// </summary>
  /// <param name="area">The outline's area; zero judges the sizes alone.</param>
  /// <param name="props">See <see cref="Lay"/>.</param>
  internal static StoneChoice Choose(
    float area,
    IReadOnlyList<StoneShape> shapes,
    BreakwaterParameters parameters,
    IReadOnlyList<int>? props = null
  ) {
    var sizes = new float2[shapes.Count];
    var centres = new float2[shapes.Count];

    for (var i = 0; i < shapes.Count; i++) {
      sizes[i] = shapes[i].Footprint(parameters.Embed, out centres[i]);

      if (parameters.IsLongAxisAcross) {
        sizes[i] = sizes[i].yx;
      }
    }

    // Stored as floats, so the median's own ratio is exactly 1 in the game's double arithmetic too.
    var areas = sizes.Select(static size => size.x * size.y).ToArray();

    var left = Enumerable.Range(0, shapes.Count).ToList();
    var all = Within();
    var choice = all;

    while (choice.Estimate > BreakwaterLayout.Guard) {
      var byProp = left.GroupBy(PropOf).ToArray();

      if (byProp.Length == 1) {
        return all;
      }

      var smallest = byProp
        .OrderBy(prop => BreakwaterLayout.Median(prop.Select(i => areas[i])))
        .First()
        .Key;

      left.RemoveAll(i => PropOf(i) == smallest);
      choice = Within();
    }

    return choice;

    int PropOf(int shape) => props?[shape] ?? 0;

    StoneChoice Within() {
      var centreArea = BreakwaterLayout.Median(left.Select(i => areas[i]));

      var kept = left
        .Where(i => Math.Abs((areas[i] / centreArea) - 1f) <= parameters.SizeTolerance)
        .ToArray();

      var meanSize = kept.Aggregate(float2.zero, (sum, i) => sum + sizes[i]) / kept.Length;
      var spacings = new float2(meanSize.x * parameters.Packing, meanSize.y * parameters.RowPacking);
      var isSpaced = math.all(math.isfinite(spacings) & (spacings > 0f));

      return new StoneChoice(
        kept,
        centres,
        spacings,
        isSpaced ? (double) area / (spacings.x * spacings.y) * parameters.Layers : 0,
        [.. Enumerable.Range(0, shapes.Count).Except(left)]
      );
    }
  }

  /// <summary>
  /// The upper median, one of the areas itself.
  /// </summary>
  private static float Median(IEnumerable<float> areas) {
    var sorted = areas.OrderBy(static area => area).ToArray();

    return sorted[sorted.Length / 2];
  }

  /// <summary>
  /// Per edge, from point i to i + 1, whether it is in the bottom share of the boundary's heights,
  /// both its ends; every edge when the boundary is level.
  /// Where no edge is, the low part is a corner, on a slope falling across the outline: the toe is
  /// then the two edges that meet there.
  /// The toe so chosen then takes the edges that carry on it, as <see cref="CarryToe"/> says.
  /// </summary>
  internal static bool[] ToeEdges(
    IReadOnlyList<float2> polygon,
    ILayoutHost host,
    BreakwaterParameters parameters
  ) {
    var heights = polygon.Select(host.HeightAt).ToArray();
    var low = heights.Min();
    var high = heights.Max();
    var toe = new bool[polygon.Count];

    for (var i = 0; i < polygon.Count; i++) {
      toe[i] = high - low < parameters.LevelHeight ||
        math.max(heights[i], heights[(i + 1) % polygon.Count]) <=
        low + (parameters.ToeShare * (high - low));
    }

    if (!toe.Contains(true)) {
      var lowest = Array.IndexOf(heights, low);

      toe[lowest] = true;
      toe[(lowest + polygon.Count - 1) % polygon.Count] = true;
    }

    if (parameters.ToeCarry > 0f) {
      BreakwaterLayout.CarryToe(polygon, toe, math.cos(math.radians(parameters.ToeCarry)));
    }

    return toe;
  }

  /// <summary>
  /// Joins to the toe each edge off it that carries on a toe run, turning from it by a cosine of at
  /// least the least given, edge after edge.
  /// </summary>
  private static void CarryToe(IReadOnlyList<float2> polygon, bool[] toe, float least) {
    var count = polygon.Count;

    // Nothing bounds the turns it adds up, so an outline whose every turn is within the carry takes
    // the toe all round, an accepted limit.
    for (var isCarried = true; isCarried;) {
      isCarried = false;

      for (var i = 0; i < count; i++) {
        var before = (i + count - 1) % count;
        var after = (i + 1) % count;

        if (!toe[i] &&
          ((toe[before] && math.dot(Direction(before), Direction(i)) >= least) ||
            (toe[after] && math.dot(Direction(i), Direction(after)) >= least))) {
          toe[i] = true;
          isCarried = true;
        }
      }
    }

    float2 Direction(int edge) => math.normalizesafe(polygon[(edge + 1) % count] - polygon[edge]);
  }

  /// <summary>
  /// Whether rows stand far enough apart to end flush: a flush stacks the joints of every row
  /// nearest the end, and the barest spot between stacked joints, half the diagonal of a stone
  /// spacing and a row spacing from its stones, stays within the room of an even bond's barest one
  /// only while rows are at least half a stone spacing apart.
  /// </summary>
  internal static bool CanFlush(float2 spacings) => spacings.y >= 0.5f * spacings.x;

  /// <summary>
  /// The field's step for the smaller of the spacings, in metres: a quarter of it draws a seam
  /// well.
  /// </summary>
  // [PERF] Half a metre or half of it for small stones, which take the most cells, in place of a
  // quarter for all.
  private static float Cell(float spacing) => math.min(math.max(0.5f, spacing / 4f), spacing / 2f);

  /// <summary>
  /// The parameters the layout's work lays by.
  /// </summary>
  private static LayoutSettings Settings(
    BreakwaterParameters parameters,
    float2 spacings,
    float meanHeight
  ) =>
    new() {
      Spacings = spacings,
      MeanHeight = meanHeight,
      Seed = parameters.Seed,
      Layers = parameters.Layers,
      Mixing = parameters.Mixing,
      Irregularity = parameters.Irregularity,
      ClosingIrregularity =
        math.min(parameters.Irregularity, BreakwaterParameters.Default.Irregularity),
      FollowSlope = parameters.FollowSlope,
      TurnJitter = parameters.TurnJitter,
      IsLongAxisAcross = parameters.IsLongAxisAcross,
      Embed = parameters.Embed,
      LevelTops = parameters.LevelTops,
      UnderLayerDepth = parameters.UnderLayerDepth,
      Tumble = parameters.Tumble,
      IsFlush = parameters.HasFlushEnds && BreakwaterLayout.CanFlush(spacings)
    };
}
