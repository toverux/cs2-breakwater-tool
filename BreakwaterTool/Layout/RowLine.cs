using System;
using Unity.Collections;
using Unity.Mathematics;

namespace BreakwaterTool.Layout;

/// <summary>
/// A line a row of stones follows, the toe or a contour of the distance to it, as a run of the
/// points of the <see cref="RowLines"/> that holds it.
/// </summary>
/// <param name="Start">The index of its first point.</param>
/// <param name="Count">How many points it has; a closed one does not repeat its first.</param>
/// <param name="IsClosed">Whether the line joins its own end.</param>
internal readonly record struct RowLine(int Start, int Count, bool IsClosed) {
  internal int Last => this.Start + this.Count - 1;
}

/// <summary>
/// Lines, their points in one list.
/// </summary>
internal struct RowLines : IDisposable {
  internal NativeList<float2> points;

  internal NativeList<RowLine> lines;

  internal RowLines(Allocator allocator) {
    this.points = new NativeList<float2>(allocator);
    this.lines = new NativeList<RowLine>(allocator);
  }

  /// <summary>
  /// A line's length from its first point to its last.
  /// </summary>
  internal readonly float Length(RowLine line) {
    var length = 0f;

    for (var i = line.Start + 1; i <= line.Last; i++) {
      length += math.distance(this.points[i - 1], this.points[i]);
    }

    return length;
  }

  /// <summary>
  /// Ends a line at the points added since a start, closed where it comes back to its first point,
  /// which it then does not repeat.
  /// </summary>
  internal void EndLine(int start) {
    var isClosed = this.points[^1].Equals(this.points[start]);

    if (isClosed) {
      this.points.RemoveAt(this.points.Length - 1);
    }

    this.lines.Add(new RowLine(start, this.points.Length - start, isClosed));
  }

  internal void Clear() {
    this.points.Clear();
    this.lines.Clear();
  }

  public void Dispose() {
    this.points.Dispose();
    this.lines.Dispose();
  }
}

/// <summary>
/// A stone's place on its row: where it goes, and the direction of the row there.
/// </summary>
internal readonly record struct RowPlace(float2 Position, float2 Along);

/// <summary>
/// A row's place, and where the row above bonds to it: its position, but for a stone eased flush
/// with an end, whose position before the easing.
/// </summary>
internal readonly record struct BondedPlace(RowPlace Place, float2 Bond);
