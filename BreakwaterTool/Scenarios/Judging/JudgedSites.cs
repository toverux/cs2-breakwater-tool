using System.Collections.Generic;
using BreakwaterTool.Scenarios.Ground;
using Unity.Mathematics;

namespace BreakwaterTool.Scenarios.Judging;

/// <summary>
/// The proving ground's sites the style judges score, and the cameras every round shoots them
/// from, so that the scores of two rounds compare.
/// </summary>
internal static class JudgedSites {
  internal static IReadOnlyList<JudgedSite> All { get; } = [
    new("jetty", new float2(-2639.25f, -11f)),
    new("lympia", new float2(3396.45f, 98.1f)),
    new("level", new float2(-3297f, 20f)),
    new("inlet", new float2(-1323f, -4f)),
    new("noise", new float2(651f, -8f)),
    new("user-hook", new float2(3915f, 182f)),
    new("bend", new float2(-1982.6f, -23.1f))
  ];

  /// <summary>
  /// The views of a site, in the order a judge sees them: the whole site, then its spot close up.
  /// </summary>
  internal static IReadOnlyList<JudgedView> Views { get; } = [
    new("whole", Near: null), new("close", Near: (Zoom: 35f, Pitch: 75f))
  ];
}

/// <param name="Name">The proving site's name.</param>
/// <param name="Spot">
/// What the near views aim at, in game metres: where the site's look is decided, as a crest, a
/// head or a seam.
/// </param>
internal sealed record JudgedSite(string Name, float2 Spot) {
  internal ProvingSite Site => ProvingSites.Named(this.Name);
}

/// <param name="Near">
/// The camera's distance to the spot and its angle under the horizon, in degrees; null for the
/// album's view of the whole site.
/// </param>
internal sealed record JudgedView(string Name, (float Zoom, float Pitch)? Near);
