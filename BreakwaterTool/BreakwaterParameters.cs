using System;

namespace BreakwaterTool;

/// <summary>
/// How the stones of a breakwater are laid in rows: what a style's control values resolve to, and
/// the Custom style's control values themselves, the seed apart.
/// Lengths are not parameters: they come from the stones' meshes, which these scale.
/// Each takes the range the Custom style declares for it, which <see cref="BreakwaterApi.Styles"/>
/// lists, and a look brings a value out of it back in.
/// </summary>
public sealed record BreakwaterParameters {
  /// <summary>
  /// The defaults, which lay the default style's look as it comes.
  /// </summary>
  public static readonly BreakwaterParameters Default = new();

  /// <summary>
  /// How dense the stones are: their visible footprints' area over the area they are laid on.
  /// At 1 the footprints meet edge to edge; above, they overlap, which closes the gaps between
  /// rounded stones.
  /// </summary>
  public float Density { get; init; } = 1f / (0.75f * 0.7f);

  /// <summary>
  /// How deep the stones sit: the fraction of a stone's height under the ground, from 0 to 1.
  /// </summary>
  public float Embed { get; init; } = 0.5f;

  /// <summary>
  /// How irregular the rows are: each stone's random offset from its place, in stone spacings, up
  /// to 1.
  /// </summary>
  public float Irregularity { get; init; } = 0.03f;

  /// <summary>
  /// The draw of every random choice: the same inputs and seed lay the same stones, and another
  /// seed reshuffles them.
  /// </summary>
  public uint Seed { get; init; } = 1;

  /// <summary>
  /// The distance between rows over the distance between stones in a row, each measured in the
  /// stones' footprints across and along the row.
  /// </summary>
  public float RowRatio { get; init; } = 0.7f / 0.75f;

  /// <summary>
  /// 0 seats each stone by its bottom, 1 by its top, so that every top stands at the same height
  /// over the ground.
  /// </summary>
  public float LevelTops { get; init; } = 0.5f;

  /// <summary>
  /// Lays each stone with its long axis across its row instead of along it.
  /// </summary>
  public bool IsLongAxisAcross { get; init; }

  /// <summary>
  /// 0 keeps the stones upright, 1 tilts them to the terrain.
  /// </summary>
  public float FollowSlope { get; init; } = 1f;

  /// <summary>
  /// The largest random turn of a stone about the vertical, in degrees.
  /// </summary>
  public float TurnJitter { get; init; } = 6f;

  /// <summary>
  /// Lays only the stones whose footprint area is within this fraction of the median one: uniform
  /// sizes are what makes rows read. At 1 it keeps those up to twice the median area.
  /// </summary>
  public float SizeTolerance { get; init; } = 0.15f;

  /// <summary>
  /// 0 builds each row of one stone, 1 draws every stone at random.
  /// </summary>
  public float Mixing { get; init; } = 0.3f;

  /// <summary>
  /// 1 or 2: a second layer repeats the rows half a row and half a stone off, lower, to fill the
  /// gaps of the first.
  /// </summary>
  public int Layers { get; init; } = 1;

  /// <summary>
  /// How far the second layer drops, in the stones' mean height, up to 1.
  /// </summary>
  public float UnderLayerDepth { get; init; } = 0.4f;

  /// <summary>
  /// The random tumble of each stone about all three axes, 0 for stones laid in rows, up to 1 for
  /// stones dumped at every angle.
  /// </summary>
  public float Tumble { get; init; }

  /// <summary>
  /// How high up the outline's heights the toe reaches, from its lowest point, as a share of their
  /// range: an edge with both ends under it is toe, unless the toe edges are given.
  /// </summary>
  public float ToeShare { get; init; } = 0.4f;

  /// <summary>
  /// The height range under which the outline counts as level, in metres: every edge is then toe
  /// and the stones ring the outline, unless the toe edges are given.
  /// </summary>
  public float LevelHeight { get; init; } = 2f;

  /// <summary>
  /// The largest turn, in degrees, at which an edge off the toe chosen by height carries on a toe
  /// run it meets, and joins the toe; 0 joins none, and the rows then wrap round the toe's ends.
  /// </summary>
  public float ToeCarry { get; init; } = 30f;

  /// <summary>
  /// Whether each row that ends square on an edge off the toe ends on a stone flush with it, the
  /// bond eased to it over the stones nearest the end; the row above bonds to where those stones
  /// stood before the easing, so that it never compounds up the rows. Rows closer than half a stone
  /// spacing keep their bond to the end.
  /// </summary>
  public bool HasFlushEnds { get; init; } = true;

  /// <summary>
  /// The fraction of a footprint between two stones' centres along a row, from
  /// <see cref="Density"/> and <see cref="RowRatio"/>.
  /// </summary>
  internal float Packing => 1f / (float) Math.Sqrt(this.Density * this.RowRatio);

  /// <summary>
  /// The fraction of a footprint between two rows, from <see cref="Density"/> and
  /// <see cref="RowRatio"/>.
  /// </summary>
  internal float RowPacking => this.RowRatio * this.Packing;
}
