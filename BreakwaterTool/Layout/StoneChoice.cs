using System.Collections.Generic;
using Unity.Mathematics;

namespace BreakwaterTool.Layout;

/// <summary>
/// The shapes a layout lays, as <see cref="BreakwaterLayout.Choose"/> picks them.
/// </summary>
/// <param name="Kept">The indices of the shapes laid.</param>
/// <param name="Centres">Per shape, its footprint centre.</param>
/// <param name="Spacings">The spacing of the stones along a row and of the rows.</param>
/// <param name="Estimate">About how many stones the area holds; zero without an area.</param>
/// <param name="OverLimit">
/// The indices of the shapes left out with their prop to keep under
/// <see cref="BreakwaterLayout.Guard"/>.
/// </param>
internal sealed record StoneChoice(
  int[] Kept,
  float2[] Centres,
  float2 Spacings,
  double Estimate,
  IReadOnlyList<int> OverLimit
);
