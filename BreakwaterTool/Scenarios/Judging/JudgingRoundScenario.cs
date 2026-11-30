using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BreakwaterTool.Breakwaters;
using BreakwaterTool.Styles;
using Colossal.TestFramework;
using JetBrains.Annotations;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace BreakwaterTool.Scenarios.Judging;

/// <summary>
/// Shoots the pictures of every pending judging round, a folder under <see cref="Root"/> that holds
/// a <c>round.json</c> and no <c>shots.json</c> yet: per look and seed, it lays the judged sites
/// through <see cref="BreakwaterApi"/> by the look, and shoots each site from every judged view.
/// It measures how much each look changes the pictures of the first, the baseline.
/// The judging skill says what a round is and what comes next.
/// It tests nothing, and runs under a category of its own.
/// </summary>
[TestDescriptor($"{nameof(BreakwaterTool)}: Judging round", ScenarioRegistry.JudgingCategory)]
[UsedImplicitly]
internal sealed class JudgingRoundScenario : ProvingGroundTestScenario {
  /// <summary>
  /// The frames a shot waits once the camera looks at its aim, for the game to draw the stones in
  /// full there.
  /// </summary>
  private const int Settle = 45;

  private const int JpegQuality = 92;

  /// <summary>
  /// The name of the look the judging skill records by value, today's look.
  /// </summary>
  private const string Baseline = "baseline";

  /// <summary>
  /// How far apart two pixels' luminances are, out of 255, for the pixel to have changed: past the
  /// flicker of a scene shot twice, and short of the step between a stone and the grass.
  /// </summary>
  private const int ChangedBy = 32;

  /// <summary>
  /// The sea's level for a round, under the sea floor: the game draws the water in some shots and
  /// not in others, which the judges read as a difference between takes, and water hides the toe
  /// they judge.
  /// </summary>
  private const double DrySea = 0;

  private static readonly JsonSerializerSettings JsonSettings = new() {
    ContractResolver = new CamelCasePropertyNamesContractResolver(),
    Formatting = Formatting.Indented
  };

  // Each judged site's breakwater, laid by a round's first take and edited by the next ones.
  private readonly Dictionary<string, Entity> records = [];

  // The luminance of the baseline's pictures in the round being shot, which each other look's
  // pictures are compared to.
  private readonly Dictionary<(int Seed, string Site, string View), byte[]> baselineViews = [];

  private static string Root =>
    Path.Combine(Application.persistentDataPath, "ModsData", nameof(BreakwaterTool), "Judging");

  [Test]
  [UsedImplicitly]
  private async Task Rounds_AreShot() {
    var rounds = Directory.Exists(JudgingRoundScenario.Root)
      ? Directory.GetDirectories(JudgingRoundScenario.Root)
        .Where(static folder =>
          File.Exists(Path.Combine(folder, "round.json")) &&
          !File.Exists(Path.Combine(folder, "shots.json"))
        )
        .OrderBy(static folder => folder, StringComparer.Ordinal)
        .ToArray()
      : [];

    this.Check(rounds.Length > 0, $"{rounds.Length} rounds wait in {JudgingRoundScenario.Root}.");

    // A proving site moved leaves its cameras aimed at another. A spot may lie in a notch of its
    // outline, as inlet's does.
    var offSite = JudgedSites.All
      .Where(static site =>
        !math.all(site.Spot >= site.Site.Outline.Aggregate(math.min)) ||
        !math.all(site.Spot <= site.Site.Outline.Aggregate(math.max))
      )
      .Select(static site => site.Name)
      .ToArray();

    this.Check(
      offSite.Length == 0,
      $"No judged spot is off its site: {string.Join(", ", offSite)}."
    );

    if (rounds.Length > 0) {
      await this.EnsureGround();
      await this.LightTheGround(JudgingRoundScenario.DrySea);

      // Off, the editor hides the stones that overlap and re-seats the rest.
      this.SetEditorOption(true);

      foreach (var folder in rounds) {
        await this.Shoot(folder);
      }
    }

    await this.Finish();
  }

  /// <summary>
  /// What a look's control text holds that the look, fitted to its style, does not, or null: a pair
  /// that gives no control a number, a name that is no control of the style, or a value its control
  /// does not take as it is, which fitting drops or moves.
  /// </summary>
  private static string? Misread(string text, BreakwaterLook fitted) {
    var written = LookText.ReadControls(text);

    if (written.Count != text.Split([';'], StringSplitOptions.RemoveEmptyEntries).Length) {
      return "a pair that gives no control a number, or a control given twice";
    }

    return written
      .Where(pair => !fitted.Controls.TryGetValue(pair.Key, out var held) || held != pair.Value)
      .Select(static pair => $"{pair.Key}={pair.Value.ToString(CultureInfo.InvariantCulture)}")
      .FirstOrDefault();
  }

  private async Task Shoot(string folder) {
    var failed = this.FailedChecks;
    var name = Path.GetFileName(folder);
    var round = JsonConvert.DeserializeObject<RoundFile>(
      File.ReadAllText(Path.Combine(folder, "round.json")),
      JudgingRoundScenario.JsonSettings
    );

    if (round is not { Looks.Length: > 0, Seeds.Length: > 0 }) {
      this.Check(false, $"{name}'s round.json names seeds and looks.");

      return;
    }

    var lays = new List<LayFile>();

    this.baselineViews.Clear();

    foreach (var (look, index) in round.Looks.Select(static (look, i) => (look, i + 1))) {
      this.Step($"{name}: {look.Name}", index, round.Looks.Length);

      if (BreakwaterStyles.Find(look.Style) is not {} style) {
        this.Check(false, $"{name}: {look.Name} names a style, not \"{look.Style}\".");

        continue;
      }

      // A style that names its own stones takes none from the round.
      var prefabs = style.Stones is null ? BreakwaterSystem.DebugPrefabs(look.Stones) : [];

      if (prefabs.Contains(Entity.Null)) {
        this.Check(false, $"{name}: the game holds every stone of {look.Name}, {look.Stones}.");

        continue;
      }

      var written = LookText.ReadControls(look.Controls);

      var fitted = style.Fit(
        new BreakwaterLook {
          Style = style.Id,
          Controls = written,
          StonePrefabs = prefabs
        }
      );

      if (JudgingRoundScenario.Misread(look.Controls, fitted) is {} misread) {
        this.Check(
          false,
          $"{name}: {style.Id} takes every control of {look.Name} as written, not {misread}."
        );

        continue;
      }

      // The baseline is recorded by value, so that a later default leaves it as it was.
      if (look.Name == JudgingRoundScenario.Baseline &&
        style.Controls.FirstOrDefault(control => !written.ContainsKey(control.Id))
          is {} unlisted) {
        this.Check(false, $"{name}: the baseline lists {unlisted.Id} by value.");

        continue;
      }

      foreach (var seed in round.Seeds) {
        var laid = this.Lay(
          fitted with {
            Seed = (uint) seed
          }
        );

        // The system lays at its next update, and the game's systems take the stones in over the
        // next two.
        await this.WaitFrames(4);

        foreach (var (site, why) in laid) {
          if (why is not null) {
            this.Check(false, $"{name}: {look.Name} on seed {seed} lays {site.Name}: {why}.");

            continue;
          }

          var stones = BreakwaterApi.Read(this.records[site.Name])?.Stones.Length ?? 0;

          this.Check(true, $"{name}: {look.Name} on seed {seed} lays {site.Name}: {stones}.");

          var changed = await this.ShootSite(
            Path.Combine(folder, "shots", look.Name, $"{seed}"),
            site,
            seed,
            index == 1
          );

          lays.Add(new LayFile(look.Name, seed, site.Name, stones, changed));
        }
      }
    }

    // A round whose shoot failed a check stays pending, to shoot again once its round.json or the
    // cause is fixed: judging reads every look on every site and seed, each shot at its aim.
    if (this.FailedChecks != failed) {
      return;
    }

    var shots = new ShotsFile(
      [.. JudgedSites.All.Select(static site => site.Name)],
      [.. JudgedSites.Views.Select(static view => view.Name)],
      [.. round.Looks.Select(static look => look.Name)],
      round.Seeds,
      [.. lays]
    );

    File.WriteAllText(
      Path.Combine(folder, "shots.json"),
      JsonConvert.SerializeObject(shots, JudgingRoundScenario.JsonSettings)
    );
  }

  /// <summary>
  /// Lays every judged site with a look, a site laid before by an edit; a site that lays nothing
  /// loses its breakwater, so that no shot shows the take before.
  /// </summary>
  private List<(JudgedSite Site, string? Why)> Lay(BreakwaterLook look) {
    var laid = new List<(JudgedSite, string?)>();

    foreach (var site in JudgedSites.All) {
      string? why;

      if (this.records.TryGetValue(site.Name, out var record)) {
        why = BreakwaterApi.Edit(record, look: look);
      }
      else {
        var outcome = BreakwaterApi.Create(site.Site.Outline, look);

        why = outcome.WhyNothing;
        record = outcome.Breakwater;
      }

      if (why is null) {
        this.records[site.Name] = record;
      }
      else if (this.records.Remove(site.Name)) {
        BreakwaterApi.Delete(record);
      }

      laid.Add((site, why));
    }

    return laid;
  }

  /// <summary>
  /// Shoots a site from every judged view, and returns the largest share of a view's pixels that
  /// changed from the baseline's, 0 when the site is shot for the baseline.
  /// </summary>
  private async Task<float> ShootSite(string folder, JudgedSite site, int seed, bool isBaseline) {
    var changed = 0f;

    Directory.CreateDirectory(folder);

    foreach (var view in JudgedSites.Views) {
      if (view.Near is var (zoom, pitch)) {
        Album.AimAt(this.World, site.Spot, zoom, pitch);
      }
      else {
        Album.Aim(this.World, site.Site);
      }

      await this.CameraOnAim($"{site.Name}'s {view.Name} aim");
      await this.WaitFrames(JudgingRoundScenario.Settle);

      var (jpeg, luminance) = Album.Capture(static image => (
          image.EncodeToJPG(JudgingRoundScenario.JpegQuality),
          JudgingRoundScenario.Luminance(image)
        )
      );

      File.WriteAllBytes(Path.Combine(folder, $"{site.Name}-{view.Name}.jpg"), jpeg);

      var at = (seed, site.Name, view.Name);

      if (isBaseline) {
        this.baselineViews[at] = luminance;
      }
      else if (this.baselineViews.TryGetValue(at, out var baseline)) {
        changed = math.max(changed, JudgingRoundScenario.Changed(baseline, luminance));
      }
    }

    return changed;
  }

  private static byte[] Luminance(Texture2D image) {
    var pixels = image.GetPixels32();
    var luminance = new byte[pixels.Length];

    for (var i = 0; i < pixels.Length; i++) {
      luminance[i] = (byte) (((pixels[i].r * 77) + (pixels[i].g * 150) + (pixels[i].b * 29)) >> 8);
    }

    return luminance;
  }

  /// <summary>
  /// The share of pixels that changed between two pictures of one view.
  /// </summary>
  private static float Changed(byte[] before, byte[] after) {
    var count = 0;

    for (var i = 0; i < before.Length; i++) {
      count += Math.Abs(before[i] - after[i]) > JudgingRoundScenario.ChangedBy ? 1 : 0;
    }

    return (float) count / before.Length;
  }

  /// <summary>
  /// A round's <c>round.json</c>.
  /// </summary>
  private sealed record RoundFile(LookFile[]? Looks, int[]? Seeds);

  // The game's Json.NET passes null for a constructor parameter whose key the file leaves out,
  // whatever its default, as a file read through it showed: a key that may be left out is a
  // property, which keeps its default.
  /// <param name="Style">The style's id.</param>
  private sealed record LookFile(string Name, string Style) {
    /// <summary>
    /// The style's control values as <see cref="LookText.WriteControls"/> writes them, a control
    /// left out at its default.
    /// </summary>
    public string Controls { get; init; } = "";

    /// <summary>
    /// The prefabs' names, as <see cref="BreakwaterSystem.DebugPrefabs"/> takes them, for a style
    /// that takes a choice of stones.
    /// </summary>
    public string Stones { get; init; } = "";
  }

  /// <summary>
  /// A round's <c>shots.json</c>, which the judging script reads: what was shot, and each lay.
  /// </summary>
  private sealed record ShotsFile(
    string[] Sites,
    string[] Views,
    string[] Looks,
    int[] Seeds,
    LayFile[] Lays
  );

  /// <param name="Changed">
  /// The largest share of a view's pixels that changed from the baseline's, 0 for the baseline.
  /// </param>
  private sealed record LayFile(string Look, int Seed, string Site, int Stones, float Changed);
}
