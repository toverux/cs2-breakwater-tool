using Unity.Collections;
using Unity.Mathematics;

namespace BreakwaterTool.Layout;

/// <summary>
/// A breakwater's outline, and which of its edges are toe, as the layout's jobs read it.
/// </summary>
/// <param name="Points">The outline's points, not closed.</param>
/// <param name="Toe">Per edge, from point i to i + 1, whether it belongs to the toe.</param>
internal readonly record struct Outline(NativeArray<float2> Points, NativeArray<bool> Toe) {
  /// <summary>
  /// The cosine up to which a row crosses an edge off the toe square, at more than 60 degrees.
  /// </summary>
  internal const float SquareCosine = 0.5f;

  internal bool Contains(float2 point) {
    var inside = false;

    for (int i = 0, j = this.Points.Length - 1; i < this.Points.Length; j = i++) {
      if (GroundCheck.Crosses(this.Points[i], this.Points[j], point)) {
        inside = !inside;
      }
    }

    return inside;
  }

  /// <summary>
  /// How far a point is from the nearest of the edges off the toe, infinite when every edge is toe.
  /// </summary>
  internal float OffToeDistance(float2 point) => this.NearestOffToe(point).Distance;

  /// <summary>
  /// Whether a row's end crosses the nearest edge off the toe at more than 60 degrees.
  /// </summary>
  internal bool IsSquareEnd(RowPlace end) {
    var (distance, along) = this.NearestOffToe(end.Position);

    return distance < float.PositiveInfinity &&
      math.abs(math.dot(along, end.Along)) <= Outline.SquareCosine;
  }

  /// <summary>
  /// The nearest of the edges off the toe to a point: how far, infinite when every edge is toe, and
  /// its direction.
  /// </summary>
  private (float Distance, float2 Along) NearestOffToe(float2 point) {
    var nearest = (Distance: float.PositiveInfinity, Along: float2.zero);

    for (var i = 0; i < this.Points.Length; i++) {
      if (this.Toe[i]) {
        continue;
      }

      var a = this.Points[i];
      var ab = this.Points[(i + 1) % this.Points.Length] - a;
      var u = math.saturate(math.dot(point - a, ab) / math.max(math.lengthsq(ab), 1e-6f));
      var distance = math.distance(point, a + (u * ab));

      if (distance < nearest.Distance) {
        nearest = (distance, math.normalizesafe(ab));
      }
    }

    return nearest;
  }
}
