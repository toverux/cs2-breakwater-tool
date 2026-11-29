using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using BreakwaterTool.Breakwaters;
using BreakwaterTool.Layout;
using BreakwaterTool.Scenarios.Ground;
using Colossal.TestFramework;
using Game.Simulation;
using JetBrains.Annotations;
using UnityEngine.Scripting;

namespace BreakwaterTool.Scenarios;

/// <summary>
/// Times the layout in the game, over the proving ground's terrain and through the game's host, on
/// the largest sites: per site, lays to warm up, then rounds of timed lays, each after a full
/// collection, logged as the median of the rounds' medians with the managed memory a lay allocates.
/// It checks only that each site lays, and runs under a category of its own.
/// </summary>
[TestDescriptor($"{nameof(BreakwaterTool)}: Layout cost", ScenarioRegistry.CostCategory)]
[UsedImplicitly]
internal sealed class LayoutCostScenario : ProvingGroundTestScenario {
  private const int WarmUps = 2;

  private const int Rounds = 5;

  private const int Lays = 10;

  private static readonly string[] Sites = ["near-guard", "long-diagonal"];

  [Test]
  [UsedImplicitly]
  private async Task Layout_IsTimedOnTheLargestSites() {
    await this.EnsureGround();

    var terrain = this.World.GetExistingSystemManaged<TerrainSystem>();
    var host = new GameLayoutHost(terrain.GetHeightData(waitForPending: true));

    foreach (var name in LayoutCostScenario.Sites) {
      var site = ProvingSites.Named(name);

      var shapes = BreakwaterSystem.DebugShapes(
          site.Stones is SiteStones.Boulders ? "BoulderRandom01" : "CratePile01"
        )
        .Select(static stone => stone.Shape)
        .ToArray();

      LayoutResult Lay() => BreakwaterLayout.Lay(site.Outline, shapes, site.Parameters, host);

      for (var i = 0; i < LayoutCostScenario.WarmUps; i++) {
        Lay();
      }

      var rounds = new double[LayoutCostScenario.Rounds];
      var result = Lay();

      for (var round = 0; round < rounds.Length; round++) {
        var times = new double[LayoutCostScenario.Lays];

        for (var i = 0; i < times.Length; i++) {
          GC.Collect();
          GC.WaitForPendingFinalizers();

          var watch = Stopwatch.StartNew();

          result = Lay();
          times[i] = watch.Elapsed.TotalMilliseconds;
        }

        rounds[round] = LayoutCostScenario.Median(times);
      }

      // The game's collector counts no thread's allocations: one lay more, with the collector
      // paused, grows the managed heap by what a lay allocates.
      GC.Collect();
      GarbageCollector.GCMode = GarbageCollector.Mode.Disabled;

      var before = GC.GetTotalMemory(false);

      Lay();

      var allocated = GC.GetTotalMemory(false) - before;

      GarbageCollector.GCMode = GarbageCollector.Mode.Enabled;

      this.Check(
        result.Verdict is LayoutVerdict.Laid,
        $"{name}: {LayoutCostScenario.Median(rounds):F1} ms a lay (rounds {rounds.Min():F1} to " +
        $"{rounds.Max():F1}), {allocated / 1024.0 / 1024.0:F2} MiB allocated, " +
        $"{result.Stones.Count} stones, {result.FieldCells} cells."
      );
    }

    await this.Finish();
  }

  private static double Median(double[] values) {
    var sorted = values.OrderBy(static value => value).ToArray();

    return sorted.Length % 2 == 1
      ? sorted[sorted.Length / 2]
      : (sorted[(sorted.Length / 2) - 1] + sorted[sorted.Length / 2]) / 2;
  }
}
