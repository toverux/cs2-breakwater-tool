using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BreakwaterTool.Layout;

/// <summary>
/// The distance to the outline's toe on a grid, inside the outline and out. The rows climb it: row
/// t is the contour at distance t, clipped to the outline.
/// </summary>
internal partial struct ToeField : IDisposable {
  /// <summary>
  /// The gradient's length under which the field folds: two sides of the breakwater face each other
  /// there, along its spine.
  /// </summary>
  private const float FoldGradient = 0.6f;

  private readonly FieldGrid grid;

  private readonly NativeArray<float> distances;

  // [PERF] Tables, in place of a search of the next cell's lines for the one that goes on.
  // Per mask of a cell's corners, then per side of the cell: the side by which the line that enters
  // there leaves, and the side by which the one that leaves there entered; -1 where none does.
  private readonly NativeArray<int> leaves;

  private readonly NativeArray<int> enters;

  // The arrays below are written by the struct's own methods, which readonly fields forbid.
  private NativeArray<CellState> states;

  // [PERF] The cells inside, by the least distance of their corners, in buckets of a cell's width,
  // in place of a scan of the grid at each level, which only crosses the few buckets below it.
  private NativeArray<int> cells;

  private NativeArray<int> buckets;

  // Per distance, in steps of a cell's width, whether the field folds there.
  private NativeArray<bool> folds;

  // [PERF] Per cell and line through it, the level that last took it, in place of a dictionary of
  // the segments' ends at each level. A cell holds two lines on a saddle, entering by the sides 0
  // and 2, or 1 and 3.
  private NativeArray<byte> takenBy;

  // The level being traced, which each call to Contours moves on.
  private byte stamp;

  // The pieces inside the outline of the line being traced, and where a segment crosses it.
  private RowLines pieces;

  private NativeList<float> cuts;

  /// <param name="distances">
  /// The grid's distances, which <see cref="ToeDistanceJob"/> wrote.
  /// </param>
  internal ToeField(
    Outline outline,
    FieldGrid grid,
    NativeArray<float> distances,
    Allocator allocator
  ) {
    this.Outline = outline;
    this.grid = grid;
    this.distances = distances;
    this.Highest = 0f;
    this.stamp = 0;
    this.leaves = ToeField.LeavesTable(allocator);
    this.enters = ToeField.EntersTable(this.leaves, allocator);
    this.pieces = new RowLines(allocator);
    this.cuts = new NativeList<float>(allocator);
    this.states = new NativeArray<CellState>(grid.NodeCount, allocator);
    this.takenBy = new NativeArray<byte>(2 * grid.NodeCount, allocator);

    // As far as the grid's corners are apart, in cells: no bucket is past it.
    this.folds = new NativeArray<bool>(grid.CountX + grid.CountZ, allocator);
    this.buckets = new NativeArray<int>(this.folds.Length + 1, allocator);
    this.cells = default;

    this.SortCells(allocator);
  }

  internal Outline Outline { get; }

  /// <summary>
  /// The greatest distance of the corners of the cells inside the outline.
  /// </summary>
  internal float Highest { get; private set; }

  /// <summary>
  /// The lowest level whose line is whole. Nodes on both sides of the toe can be as far from it as
  /// half a cell's diagonal, and a lower level's line breaks between them.
  /// </summary>
  internal readonly float LowestWhole => 0.75f * this.grid.Cell;

  /// <summary>
  /// Finds the point of the spine uphill of a point, false when none is within a reach, or the
  /// outline ends before it.
  /// </summary>
  internal readonly bool TryClimb(float2 from, float reach, out float2 spine) {
    // The way up a side is straight, as far as the fold.
    var up = this.Up(from);

    spine = from;

    // [PERF] A side that rises all the way to the reach is refused at once, in place of climbed:
    // most places are nowhere near the spine.
    if (this.Sample(from + (up * reach)) > this.Sample(from) + reach - (0.05f * this.grid.Cell)) {
      return false;
    }

    for (var climb = 0f; climb < reach; climb += 0.5f * this.grid.Cell) {
      var point = from + (up * climb);

      if (math.length(this.Slope(point, 2f * this.grid.Cell)) < ToeField.FoldGradient &&
        this.TryTop(point, up, out spine)) {
        return math.distance(from, spine) <= reach && this.Outline.Contains(spine);
      }
    }

    return false;
  }

  /// <summary>
  /// Whether the outline ends less than a distance uphill of a point.
  /// </summary>
  internal readonly bool EndsUphill(float2 point, float distance) =>
    !this.Outline.Contains(point + (this.Up(point) * distance));

  public void Dispose() {
    this.leaves.Dispose();
    this.enters.Dispose();
    this.pieces.Dispose();
    this.cuts.Dispose();
    this.states.Dispose();
    this.takenBy.Dispose();
    this.folds.Dispose();
    this.buckets.Dispose();
    this.cells.Dispose();
  }

  /// <summary>
  /// Finds the highest point ahead of a point, false when the field still rises two cells away.
  /// </summary>
  private readonly bool TryTop(float2 point, float2 up, out float2 top) {
    var step = up * (0.125f * this.grid.Cell);
    var steps = 16;

    top = point;

    while (this.Sample(point + step) > this.Sample(point)) {
      if (steps-- == 0) {
        return false;
      }

      point += step;
    }

    // The grid has the top on one of its nodes: it is where the slopes on its two sides meet.
    var side = up * (1.5f * this.grid.Cell);
    var past = 0.5f * (this.Sample(point + side) - this.Sample(point - side));

    top = point + (up * math.clamp(past, -0.5f * this.grid.Cell, 0.5f * this.grid.Cell));

    return true;
  }

  /// <summary>
  /// The distance to the toe at a point, by bilinear interpolation.
  /// </summary>
  private readonly float Sample(float2 point) {
    var x = math.clamp(
      (point.x - this.grid.Origin.x) / this.grid.Cell,
      0f,
      this.grid.CountX - 1.001f
    );

    var z = math.clamp(
      (point.y - this.grid.Origin.y) / this.grid.Cell,
      0f,
      this.grid.CountZ - 1.001f
    );

    var node = ((int) z * this.grid.CountX) + (int) x;
    var u = x - (int) x;
    var v = z - (int) z;
    var below = math.lerp(this.distances[node], this.distances[node + 1], u);

    var above = math.lerp(
      this.distances[node + this.grid.CountX],
      this.distances[node + this.grid.CountX + 1],
      u
    );

    return math.lerp(below, above, v);
  }

  /// <summary>
  /// The way uphill at a point, of unit length.
  /// </summary>
  private readonly float2 Up(float2 point) => math.normalizesafe(this.Slope(point, this.grid.Cell));

  /// <summary>
  /// The field's gradient at a point: unit length on a side of the breakwater, shorter where it
  /// folds.
  /// </summary>
  private readonly float2 Slope(float2 point, float step) {
    var x = new float2(step, 0f);
    var z = new float2(0f, step);

    return new float2(
        this.Sample(point + x) - this.Sample(point - x),
        this.Sample(point + z) - this.Sample(point - z)
      ) /
      (2f * step);
  }
}

/// <summary>
/// Writes one node of a <see cref="ToeField"/>: its distance to the toe edges.
/// </summary>
[BurstCompile]
internal struct ToeDistanceJob : IJobParallelFor {
  [ReadOnly]
  public Outline outline;

  public FieldGrid grid;

  [WriteOnly]
  public NativeArray<float> distances;

  public void Execute(int index) {
    var point = this.grid.Node(index);
    var nearest = float.MaxValue;

    for (var l = 0; l < this.outline.Points.Length; l++) {
      if (!this.outline.Toe[l]) {
        continue;
      }

      var a = this.outline.Points[l];
      var ab = this.outline.Points[(l + 1) % this.outline.Points.Length] - a;
      var u = math.saturate(math.dot(point - a, ab) / math.max(math.lengthsq(ab), 1e-6f));

      nearest = math.min(nearest, math.lengthsq(point - a - (u * ab)));
    }

    this.distances[index] = math.sqrt(nearest);
  }
}
