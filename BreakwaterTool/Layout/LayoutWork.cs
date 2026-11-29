using Unity.Collections;
using Unity.Mathematics;

namespace BreakwaterTool.Layout;

/// <summary>
/// The terrain's heights, as the layout's work reads them: the game's heightmap in a Burst job, a
/// test's function off-engine.
/// </summary>
internal interface IHeights {
  /// <summary>
  /// The terrain's height at a point, in game metres.
  /// </summary>
  float HeightAt(float2 xz);
}

/// <summary>
/// What the layout's work needs of a stone shape to lay it.
/// </summary>
/// <param name="Centre">Its footprint's centre, in the long axis frame.</param>
/// <param name="Angle">Its turn about the vertical to the long axis frame, in radians.</param>
internal readonly record struct ShapeData(float2 Centre, float Angle, float MinY, float MaxY) {
  internal float Height => this.MaxY - this.MinY;
}

/// <summary>
/// The parameters the layout's work lays by, resolved from the layout's parameters and its stones.
/// </summary>
internal readonly struct LayoutSettings {
  internal required float2 Spacings { get; init; }

  internal required float MeanHeight { get; init; }

  internal required uint Seed { get; init; }

  internal required int Layers { get; init; }

  internal required float Mixing { get; init; }

  internal required float Irregularity { get; init; }

  /// <summary>
  /// The irregularity the closing places allow for: the layout's, and the default's at most.
  /// </summary>
  internal required float ClosingIrregularity { get; init; }

  internal required float FollowSlope { get; init; }

  internal required float TurnJitter { get; init; }

  internal required bool IsLongAxisAcross { get; init; }

  internal required float Embed { get; init; }

  internal required float LevelTops { get; init; }

  internal required float UnderLayerDepth { get; init; }

  internal required float Tumble { get; init; }

  /// <summary>
  /// Whether rows end flush with the edges off the toe they meet square, where they stand far
  /// enough apart to.
  /// </summary>
  internal required bool IsFlush { get; init; }
}

/// <summary>
/// The layout's work once its field is filled: the rows, their closing places, the holes, and the
/// stones, laid on one thread. A Burst job runs it in the game, a test's host calls it.
/// </summary>
internal partial struct LayoutWork {
  [ReadOnly]
  public Outline outline;

  public FieldGrid grid;

  [ReadOnly]
  public NativeArray<float> distances;

  /// <summary>
  /// Every shape the layout was given, which <see cref="LaidStone.Shape"/> indexes.
  /// </summary>
  [ReadOnly]
  public NativeArray<ShapeData> shapes;

  /// <summary>
  /// The shapes the size tolerance keeps, by index.
  /// </summary>
  [ReadOnly]
  public NativeArray<int> kept;

  public LayoutSettings settings;

  /// <summary>
  /// The stones laid, which stop past <see cref="BreakwaterLayout.Guard"/>.
  /// </summary>
  public NativeList<LaidStone> stones;

  /// <summary>
  /// How many rows hold stones.
  /// </summary>
  [WriteOnly]
  public NativeReference<int> rows;

  internal void Run<THeights>(THeights heights) where THeights : struct, IHeights {
    var builder = new Builder<THeights>(this, heights);

    try {
      builder.Lay();
    }
    finally {
      builder.Dispose();
    }
  }
}
