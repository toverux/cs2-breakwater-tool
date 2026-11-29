using Unity.Mathematics;

namespace BreakwaterTool.Layout;

/// <summary>
/// What the layout needs from where it runs: the terrain's heights, and a way to run its jobs. The
/// game's host samples the terrain and runs the jobs on Burst; a test's samples a function and runs
/// the jobs' bodies.
/// </summary>
internal interface ILayoutHost {
  /// <summary>
  /// The terrain's height at a point, in game metres.
  /// </summary>
  float HeightAt(float2 xz);

  /// <summary>
  /// Fills every cell of the field, then lays on it with the host's heights, and returns when the
  /// work is done.
  /// </summary>
  void Run(ToeDistanceJob fill, LayoutWork work);
}
