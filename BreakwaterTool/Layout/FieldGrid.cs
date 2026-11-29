using System.Collections.Generic;
using Unity.Mathematics;

namespace BreakwaterTool.Layout;

/// <summary>
/// The grid of nodes a <see cref="ToeField"/> holds its distances on, over an outline's bounds.
/// </summary>
internal readonly record struct FieldGrid(float2 Origin, float Cell, int CountX, int CountZ) {
  /// <summary>
  /// The most cells the field holds: an outline drawn long on the diagonal spans a vast bounding
  /// box, which a field at the requested step would fill with hundreds of megabytes.
  /// </summary>
  internal const int Cap = 4_000_000;

  /// <summary>
  /// How far the grid reaches past the outline's bounds, in cells: enough that a cell inside the
  /// outline has others on every side, which the contours read unchecked.
  /// A read of the field farther out takes the grid's edge.
  /// </summary>
  private const int Margin = 3;

  internal int NodeCount => this.CountX * this.CountZ;

  /// <param name="cell">
  /// The grid's step, in metres, made coarser where the outline's bounds would hold more than
  /// <see cref="Cap"/> cells.
  /// </param>
  internal static FieldGrid Over(IReadOnlyList<float2> polygon, float cell) {
    var min = polygon[0];
    var max = polygon[0];

    foreach (var point in polygon) {
      min = math.min(min, point);
      max = math.max(max, point);
    }

    var span = max - min;

    cell = math.max(cell, math.sqrt(span.x * span.y / FieldGrid.Cap));

    // The cells past the bounds' edges can still put the count over the cap.
    while ((long) FieldGrid.Count(span.x, cell) * FieldGrid.Count(span.y, cell) > FieldGrid.Cap) {
      cell *= 1.05f;
    }

    return new FieldGrid(
      min - (FieldGrid.Margin * cell),
      cell,
      FieldGrid.Count(span.x, cell),
      FieldGrid.Count(span.y, cell)
    );
  }

  /// <summary>
  /// The point of a node, and of a cell's corner of least x and z.
  /// </summary>
  internal float2 Node(int node) {
    var z = node / this.CountX;

    return this.Origin + (new float2(node - (z * this.CountX), z) * this.Cell);
  }

  private static int Count(float span, float cell) =>
    (int) math.ceil(span / cell) + 1 + (2 * FieldGrid.Margin);
}
