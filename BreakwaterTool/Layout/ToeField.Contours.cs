using Unity.Collections;
using Unity.Mathematics;

namespace BreakwaterTool.Layout;

internal partial struct ToeField {
  /// <summary>
  /// Puts into a list the lines at a distance from the toe, clipped to the outline.
  /// </summary>
  internal void Contours(float level, ref RowLines lines) {
    if (++this.stamp == 0) {
      for (var i = 0; i < this.takenBy.Length; i++) {
        this.takenBy[i] = 0;
      }

      this.stamp = 1;
    }

    lines.Clear();

    var last = math.min((int) (level / this.grid.Cell), this.folds.Length - 1);

    // A cell's corners are at most its diagonal apart in distance.
    var first = math.max(0, (int) ((level / this.grid.Cell) - 1.42f));

    for (var bucket = first; bucket <= last; bucket++) {
      for (var k = this.buckets[bucket]; k < this.buckets[bucket + 1]; k++) {
        this.AddLines(this.cells[k], level, ref lines);
      }
    }
  }

  /// <summary>
  /// Whether the field folds between two levels, where two sides of the breakwater meet.
  /// </summary>
  internal readonly bool HasFold(float from, float to) {
    var last = math.min((int) (to / this.grid.Cell), this.folds.Length - 1);

    for (var bucket = math.max(0, (int) (from / this.grid.Cell) - 1); bucket <= last; bucket++) {
      if (this.folds[bucket]) {
        return true;
      }
    }

    return false;
  }

  private static NativeArray<int> LeavesTable(Allocator allocator) {
    var leaves = new NativeArray<int>(64, allocator);

    for (var at = 0; at < leaves.Length; at++) {
      leaves[at] = ToeField.LeaveOf(at / 4, at % 4);
    }

    return leaves;
  }

  private static NativeArray<int> EntersTable(NativeArray<int> leaves, Allocator allocator) {
    var enters = new NativeArray<int>(64, allocator);

    for (var at = 0; at < enters.Length; at++) {
      var mask = at / 4 * 4;

      enters[at] = -1;

      for (var side = 0; side < 4 && enters[at] < 0; side++) {
        if (leaves[mask + side] == at % 4) {
          enters[at] = side;
        }
      }
    }

    return enters;
  }

  /// <summary>
  /// The side by which a level's line leaves a cell that it enters by a side, the uphill on its
  /// left, or -1 where no line enters there. The mask holds which corners are at the level or
  /// higher, and corner and side 0 are the ones of least x and z, the others counterclockwise: a
  /// line enters where the field falls from a corner to the next, and leaves where it next rises.
  /// A saddle's two lines cut off its low corners.
  /// </summary>
  private static int LeaveOf(int mask, int enter) {
    if (!IsHigh(enter) || IsHigh(enter + 1)) {
      return -1;
    }

    var leave = enter + 1;

    while (IsHigh(leave) || !IsHigh(leave + 1)) {
      leave++;
    }

    return leave % 4;

    bool IsHigh(int corner) => (mask & (1 << (corner % 4))) != 0;
  }

  /// <summary>
  /// Sorts the cells inside the outline into buckets by their least distance, and marks the
  /// distances at which the field folds.
  /// </summary>
  private void SortCells(Allocator allocator) {
    using var rows = this.MarkOutline();
    var most = 0;

    for (var j = 0; j < rows.Length; j++) {
      most += math.max(0, rows[j].y - rows[j].x + 1);
    }

    var inside = new NativeArray<int>(most, Allocator.Temp);
    var bucketOf = new NativeArray<int>(most, Allocator.Temp);
    var count = 0;

    for (var j = 0; j < rows.Length; j++) {
      var state = CellState.Outside;

      for (var i = rows[j].x; i <= rows[j].y; i++) {
        var node = (j * this.grid.CountX) + i;

        // [PERF] One test for all the cells between two that the outline crosses, all inside or all
        // outside, in place of one per cell.
        if (this.states[node] is not CellState.Crossed) {
          if (this.states[node - 1] is CellState.Crossed) {
            state = this.Outline.Contains(this.grid.Node(node) + (0.5f * this.grid.Cell))
              ? CellState.Inside
              : CellState.Outside;
          }

          this.states[node] = state;
        }

        if (this.states[node] is not CellState.Outside) {
          inside[count] = node;
          bucketOf[count] = this.Measure(node);
          count++;
        }
      }
    }

    // Each bucket's start among the sorted cells, from the cells counted one place further.
    for (var bucket = 1; bucket < this.buckets.Length; bucket++) {
      this.buckets[bucket] += this.buckets[bucket - 1];
    }

    this.cells = new NativeArray<int>(count, allocator);

    var next = new NativeArray<int>(this.buckets, Allocator.Temp);

    for (var k = 0; k < count; k++) {
      this.cells[next[bucketOf[k]]++] = inside[k];
    }

    inside.Dispose();
    bucketOf.Dispose();
    next.Dispose();
  }

  /// <summary>
  /// Counts a cell in its bucket, which it returns, in the folds, and in the highest distance.
  /// </summary>
  private int Measure(int node) {
    var a = this.distances[node];
    var b = this.distances[node + 1];
    var c = this.distances[node + this.grid.CountX];
    var d = this.distances[node + this.grid.CountX + 1];
    var least = math.min(math.min(a, b), math.min(c, d));
    var most = math.max(math.max(a, b), math.max(c, d));
    var bucket = (int) (least / this.grid.Cell);

    if (most > this.Highest) {
      this.Highest = most;
    }

    // The gradient at the cell's first corner, two cells long: across a single cell, it is as steep
    // as anywhere when the fold runs along the cell's side.
    var slopeX = b - this.distances[node - 1];
    var slopeZ = c - this.distances[node - this.grid.CountX];
    var fold = 2f * this.grid.Cell * ToeField.FoldGradient;
    var level = (int) (a / this.grid.Cell);

    // Not the toe itself, in the first bucket: the distance rises on both its sides.
    if (level > 0 && (slopeX * slopeX) + (slopeZ * slopeZ) < fold * fold) {
      this.folds[level] = true;
    }

    this.buckets[bucket + 1]++;

    return bucket;
  }

  /// <summary>
  /// Marks the cells the outline crosses, and returns the first and last column of each row's, the
  /// first past the last in a row it misses.
  /// </summary>
  private NativeArray<int2> MarkOutline() {
    var rows = new NativeArray<int2>(this.grid.CountZ, Allocator.Temp);
    var points = this.Outline.Points;

    for (var j = 0; j < rows.Length; j++) {
      rows[j] = new int2(this.grid.CountX, -1);
    }

    for (var k = 0; k < points.Length; k++) {
      var a = (points[k] - this.grid.Origin) / this.grid.Cell;
      var b = (points[(k + 1) % points.Length] - this.grid.Origin) / this.grid.Cell;

      if (a.y > b.y) {
        (a, b) = (b, a);
      }

      for (var j = (int) a.y; j <= (int) b.y; j++) {
        // The part of the edge in this row of cells.
        var u = math.saturate((new float2(j, j + 1) - a.y) / math.max(b.y - a.y, 1e-6f));
        var x = math.lerp(a.x, b.x, u);
        var first = (int) math.cmin(x);
        var last = (int) math.cmax(x);

        for (var i = first; i <= last; i++) {
          this.states[(j * this.grid.CountX) + i] = CellState.Crossed;
        }

        rows[j] = new int2(math.min(rows[j].x, first), math.max(rows[j].y, last));
      }
    }

    return rows;
  }

  /// <summary>
  /// Which of a cell's corners are at a level or higher.
  /// </summary>
  private readonly int Mask(int node, float level) =>
    (this.distances[node] >= level ? 1 : 0) |
    (this.distances[node + 1] >= level ? 2 : 0) |
    (this.distances[node + this.grid.CountX + 1] >= level ? 4 : 0) |
    (this.distances[node + this.grid.CountX] >= level ? 8 : 0);

  /// <summary>
  /// Adds the lines of a level that cross a cell, each followed to both its ends.
  /// </summary>
  private void AddLines(int node, float level, ref RowLines lines) {
    var mask = this.Mask(node, level);

    if (mask is 0 or 15) {
      return;
    }

    for (var side = 0; side < 4; side++) {
      if (this.leaves[(4 * mask) + side] >= 0 && !this.IsTaken(node, side)) {
        this.Trace(node, side, level, ref lines);
      }
    }
  }

  /// <summary>
  /// Adds the parts inside the outline of the line that enters a cell by a side, taking its cells.
  /// </summary>
  private void Trace(int node, int side, float level, ref RowLines lines) {
    var start = node;
    var enter = side;
    var isLoop = false;

    // Back to where the line starts, or round a loop to the cell again. The side a line leaves a
    // cell by is the next cell's opposite one, 2 places round. The grid's margin keeps the cells
    // inside off its edge.
    while (!isLoop && this.states[this.Across(start, enter)] is not CellState.Outside) {
      start = this.Across(start, enter);
      enter = this.enters[(4 * this.Mask(start, level)) + (enter ^ 2)];
      isLoop = start == node && enter == side;
    }

    this.pieces.Clear();

    var from = this.Crossing(start, enter, level);

    while (this.states[start] is not CellState.Outside && !this.IsTaken(start, enter)) {
      this.Take(start, enter);

      var leave = this.leaves[(4 * this.Mask(start, level)) + enter];
      var to = this.Crossing(start, leave, level);

      if (this.states[start] is CellState.Inside) {
        this.AddSegment(from, to);
      }
      else {
        this.Clip(from, to);
      }

      from = to;
      start = this.Across(start, leave);
      enter = leave ^ 2;
    }

    var count = this.pieces.lines.Length;

    // A loop's last piece goes on into its first.
    var isJoined = isLoop &&
      count > 1 &&
      this.pieces.points[this.pieces.lines[^1].Last]
        .Equals(this.pieces.points[this.pieces.lines[0].Start]);

    for (var k = isJoined ? 1 : 0; k < count; k++) {
      var first = lines.points.Length;

      this.CopyPiece(k, 0, ref lines);

      if (isJoined && k == count - 1) {
        this.CopyPiece(0, 1, ref lines);
      }

      lines.EndLine(first);
    }
  }

  /// <summary>
  /// Adds a piece's points to the lines', but for a number of its first.
  /// </summary>
  private readonly void CopyPiece(int piece, int skipped, ref RowLines lines) {
    var line = this.pieces.lines[piece];

    for (var i = line.Start + skipped; i <= line.Last; i++) {
      lines.points.Add(this.pieces.points[i]);
    }
  }

  private readonly bool IsTaken(int node, int enter) =>
    this.takenBy[(2 * node) + (enter >> 1)] == this.stamp;

  private void Take(int node, int enter) => this.takenBy[(2 * node) + (enter >> 1)] = this.stamp;

  /// <summary>
  /// The cell across a side of a cell.
  /// </summary>
  private readonly int Across(int node, int side) =>
    node +
    side switch {
      0 => -this.grid.CountX,
      1 => 1,
      2 => this.grid.CountX,
      _ => -1
    };

  /// <summary>
  /// Where a level crosses a side of a cell.
  /// </summary>
  private readonly float2 Crossing(int node, int side, float level) {
    var from = side switch {
      1 => node + 1,
      2 => node + this.grid.CountX,
      _ => node
    };

    var alongX = side % 2 == 0;
    var a = this.distances[from];
    var b = this.distances[alongX ? from + 1 : from + this.grid.CountX];
    var offset = math.saturate((level - a) / (b - a)) * this.grid.Cell;

    return this.grid.Node(from) + (alongX ? new float2(offset, 0f) : new float2(0f, offset));
  }

  /// <summary>
  /// Adds the parts of a segment inside the outline to the line's pieces.
  /// </summary>
  private void Clip(float2 from, float2 to) {
    var along = to - from;
    var points = this.Outline.Points;
    var cornerX = points[^1].x - from.x;
    var cornerZ = points[^1].y - from.y;

    this.cuts.Clear();

    foreach (var point in points) {
      var nextX = point.x - from.x;
      var nextZ = point.y - from.y;
      var edgeX = nextX - cornerX;
      var edgeZ = nextZ - cornerZ;
      var cross = (along.x * edgeZ) - (along.y * edgeX);
      var cutCross = (cornerX * edgeZ) - (cornerZ * edgeX);
      var edgeCross = (cornerX * along.y) - (cornerZ * along.x);
      var cut = cutCross / cross;
      var onEdge = edgeCross / cross;

      // None where they are parallel, both infinite or not numbers.
      if (cut is > 0f and < 1f && onEdge is >= 0f and <= 1f) {
        this.cuts.Add(cut);
      }

      cornerX = nextX;
      cornerZ = nextZ;
    }

    this.cuts.Sort();

    var start = from;

    for (var k = 0; k <= this.cuts.Length; k++) {
      var end = k < this.cuts.Length ? from + (this.cuts[k] * along) : to;

      if (this.Outline.Contains((start + end) * 0.5f)) {
        this.AddSegment(start, end);
      }

      start = end;
    }
  }

  /// <summary>
  /// Adds a segment to the line's last piece where it goes on from it, or to a new one.
  /// </summary>
  private void AddSegment(float2 from, float2 to) {
    if (from.Equals(to)) {
      return;
    }

    if (this.pieces.lines.Length > 0 && this.pieces.points[^1].Equals(from)) {
      this.pieces.points.Add(to);
      this.pieces.lines[^1] = this.pieces.lines[^1] with {
        Count = this.pieces.lines[^1].Count + 1
      };

      return;
    }

    this.pieces.lines.Add(new RowLine(this.pieces.points.Length, 2, false));
    this.pieces.points.Add(from);
    this.pieces.points.Add(to);
  }

  /// <summary>
  /// What the outline holds of a cell: nothing, a part, or all.
  /// </summary>
  private enum CellState : byte {
    Outside,

    Crossed,

    Inside
  }
}
