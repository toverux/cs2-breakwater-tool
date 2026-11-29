using System;
using BreakwaterTool.Layout;
using Unity.Mathematics;

namespace BreakwaterTool.Tests.Layout;

/// <summary>
/// A terrain given as a function, and the layout's jobs run by their bodies in turn.
/// </summary>
internal sealed class FixtureHost(Func<float2, float> height) : ILayoutHost {
  public float HeightAt(float2 xz) => height(xz);

  public void Run(ToeDistanceJob fill, LayoutWork work) {
    for (var i = 0; i < fill.distances.Length; i++) {
      fill.Execute(i);
    }

    work.Run(new FixtureHeights(height));
  }

  /// <summary>
  /// The terrain as the work reads it: a function, which only managed code can call.
  /// </summary>
  private readonly struct FixtureHeights(Func<float2, float> height) : IHeights {
    public float HeightAt(float2 xz) => height(xz);
  }
}
