using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using BreakwaterTool.Breakwaters;
using BreakwaterTool.Reflection;
using Colossal;
using Colossal.Reflection;
using Colossal.Serialization.Entities;
using Colossal.TestFramework;
using Game;
using Game.City;
using Game.Rendering;
using Game.SceneFlow;
using Game.Simulation;
using JetBrains.Annotations;
using Unity.Mathematics;
using Camera = UnityEngine.Camera;
using Vector3 = UnityEngine.Vector3;

namespace BreakwaterTool.Scenarios;

/// <summary>
/// Base class of the mod's in-game test scenarios.
/// A scenario fails on any error logged while it runs, by any logger, as the game's runner rules.
/// The runner also aborts a scenario, before it runs a single test and while still reporting it a
/// success, when an error was logged since the previous one ended: at boot, any of the game's or
/// another mod's.
/// The runner constructs a scenario right before it runs it, so the constructor dismisses those
/// earlier errors, and logs how many it dismissed.
/// The cs2-dev <c>test</c> tool still fails the run on an error of the mod's, in its own log or in
/// another log that names it.
/// </summary>
internal abstract class ModTestScenario : TestScenario {
  /// <summary>
  /// The Archipelago map, which the base game ships.
  /// </summary>
  protected static readonly Hash128 Archipelago = Hash128.Parse("bf8036b291428535b986c757fda3e627");

  /// <summary>
  /// The frames a scenario waits once a load or a change of the ground took, for the systems that
  /// update every frame, the mod's among them, to update on it several times before a test reads
  /// what they made of it.
  /// </summary>
  protected const int SettleFrames = 10;

  /// <summary>
  /// The most frames <see cref="CameraOnAim"/> waits for the camera to look at its aim.
  /// </summary>
  private const int MostAimFrames = 600;

  /// <summary>
  /// The most frames <see cref="EndLoad"/> waits for a load to end after it returned.
  /// </summary>
  private const int MostLoadEndFrames = 60;

  /// <summary>
  /// The most frames <see cref="ReadWaterSurface"/> waits for the water to compute its new map's
  /// highest surface: the first water steps start some thirty frames after the terrain is ready.
  /// </summary>
  private const int MostNewMapFrames = 600;

  /// <summary>
  /// The most frames <see cref="ReadWaterSurface"/> waits for a readback of the highest surface to
  /// land.
  /// </summary>
  private const int MostReadbackFrames = 60;

  /// <summary>
  /// How far off the frame's vertical middle line an aimed point may show, as a share of the
  /// frame's width, and how much nearer than its zoom the camera may stand, as a share of the zoom.
  /// The game lifts the camera straight up off the ground or water, which moves the point down the
  /// frame and farther away, never sideways.
  /// </summary>
  private const float AimTolerance = 0.01f;

  /// <summary>
  /// How much farther than its zoom the lifted camera may stand from the aimed point, as a share of
  /// the zoom: a camera left where it stood is off by its whole move.
  /// </summary>
  private const float MostLift = 0.5f;

  // The tests in the order the runner runs them, for the progress overlay.
  private readonly string[] tests;

  // Shown from the first test on, not from the constructor, which may run without a run.
  private ProgressOverlay? overlay;

  // The player's look, put back at the end: a scenario starts from none.
  private string userLook = "";

  // The test running, from 1, moved on by ResetChecks.
  private int testIndex;

  protected ModTestScenario() {
    // The runner lists its tests the same way.
    this.tests = [
      .. this.GetType()
        .GetMethodsWithAttributeAndSignature<TestAttribute>(typeof(void), typeof(Task))
        .Select(static method => ModTestScenario.Words(method.Name))
    ];

    var dismissed = TestScenarioSystem.ConsumeErrorCount();

    if (dismissed > 0) {
      TestScenario.log.Warn(
        $"Dismissed {dismissed} errors logged before the scenario started, by the game or a " +
        "mod: see Player.log and the mods' logs."
      );
    }
  }

  /// <summary>
  /// How many checks the running test failed so far, counted by Check and reset before each test by
  /// ResetChecks.
  /// </summary>
  protected int FailedChecks { get; private set; }

  /// <summary>
  /// Sets the player's look aside, so that the tool takes the default style as it comes: a look
  /// kept from play, Custom with no stone for one, would change what a scenario lays.
  /// The look the tool loaded goes too, which a tool left active would save back as the scenario's
  /// first load stops it.
  /// </summary>
  protected override Task OnPrepare() {
    this.userLook = Mod.Settings.LastLook;
    Mod.Settings.LastLook = "";
    BreakwaterToolSystem.DebugForgetLook();

    return Task.CompletedTask;
  }

  /// <summary>
  /// Puts the player's look back, then returns to the main menu after a scenario that loaded a city
  /// or a map, for the next scenario to start from; the run's last scenario leaves its scene, to
  /// look at once the run ends.
  /// </summary>
  protected override async Task OnCleanup() {
    this.overlay?.End();

    // Forgotten first, so that leaving the tool on the way out keeps none of the scenario's look.
    BreakwaterToolSystem.DebugForgetLook();
    Mod.Settings.LastLook = this.userLook;
    Mod.Settings.ApplyAndSave();

    if (GameManager.instance.gameMode.IsGameOrEditor() && this.IsFollowed()) {
      await GameManager.instance.MainMenu();
    }
  }

  /// <summary>
  /// Starts a new city on a map, with the options a new game takes from the new game screen, as the
  /// game's own scenarios set them, and returns once its load has ended.
  /// The city starts in <paramref name="startingYear"/>, the current year by default.
  /// </summary>
  protected async Task StartNewCity(Hash128 map, string cityName, int? startingYear = null) {
    // The load must start from the game's own loop: a load started from the caller of the scenario,
    // the unity eval for one, holds the main thread the load needs.
    await this.WaitFrames(2);

    // The new game screen sets the starting year, which a scenario's load does not: left at zero,
    // reading the city's date throws, for the game and every mod reading it.
    this.World.GetExistingSystemManaged<TimeSystem>().startingYear =
      startingYear ?? DateTime.Now.Year;

    var cityConfiguration = this.World.GetExistingSystemManaged<CityConfigurationSystem>();

    cityConfiguration.overrideLoadedOptions = true;
    cityConfiguration.overrideCityName = cityName;
    cityConfiguration.overrideThemeName = "European";
    cityConfiguration.overrideLeftHandTraffic = false;

    if (!await GameManager.instance.Load(GameMode.Game, Purpose.NewGame, map)) {
      throw new TestScenarioException($"The new city on map {map} did not load.");
    }

    await this.EndLoad();
  }

  /// <summary>
  /// Waits for a load that returned to end, then for the systems to update a few times on what it
  /// loaded, before a test reads it.
  /// The load ends a few frames after it returns: the overlay goes, and the simulation takes its
  /// speed from the player's paused-after-loading setting, over any speed set before.
  /// </summary>
  protected async Task EndLoad() {
    var simulation = this.World.GetExistingSystemManaged<SimulationSystem>();

    await this.WaitUntil(
      () => !GameManager.instance.isGameLoading && !simulation.IsLoading,
      ModTestScenario.MostLoadEndFrames
    );

    await this.ReadWaterSurface();
    await this.WaitFrames(ModTestScenario.SettleFrames);
  }

  /// <summary>
  /// Waits until a condition holds, as <see cref="WaitUntil"/>, and throws when it did not within
  /// the frames given, naming what it waited for.
  /// </summary>
  protected async Task WaitFor(Func<bool> condition, int mostFrames, string what) {
    await this.WaitUntil(condition, mostFrames);

    if (!condition()) {
      throw new TestScenarioException($"Waited {mostFrames} frames for {what}.");
    }
  }

  /// <summary>
  /// Waits until a condition holds, checked once a frame, for at most some frames: a wait that ends
  /// as soon as what it waits for shows, where a wait of fixed frames always takes its longest.
  /// Only a change awaited ends one early: a check that nothing happened keeps its whole wait.
  /// </summary>
  protected async Task WaitUntil(Func<bool> condition, int mostFrames) {
    for (var frames = 0; frames < mostFrames && !condition(); frames++) {
      await this.WaitFrames(1);
    }
  }

  /// <summary>
  /// Waits until the camera looks at the point its controller was just aimed at, and checks that it
  /// did, in a check named after <paramref name="aim"/>, where it took more than a frame.
  /// After its controller moves, the camera can stay where it stood, still, for a hundred frames
  /// and more: what it shows or projects meanwhile is of the old aim.
  /// </summary>
  protected async Task CameraOnAim(string aim) {
    var camera = this.World.GetExistingSystemManaged<CameraUpdateSystem>().activeCameraController;
    var pivot = camera.pivot;

    for (var frames = 1; frames <= ModTestScenario.MostAimFrames; frames++) {
      await this.WaitFrames(1);

      if (ModTestScenario.Sees(camera, pivot)) {
        if (frames > 1) {
          this.Check(true, $"The camera looked at {aim} after {frames} frames.");
        }

        return;
      }
    }

    this.Check(false, $"The camera looked at {aim} in {ModTestScenario.MostAimFrames} frames.");
  }

  /// <summary>
  /// Runs before each test, so that each test counts its own failed checks.
  /// The runner takes one <see cref="TestPrepareAttribute"/> method per scenario, and fails a
  /// scenario that declares a second: what a test needs first goes at the start of the test.
  /// </summary>
  [TestPrepare]
  [UsedImplicitly]
  protected void ResetChecks() {
    this.FailedChecks = 0;
    this.testIndex++;

    if (this.overlay is null) {
      var description = this.ToString();

      this.overlay = ProgressOverlay.Start(
        description[..description.LastIndexOf(" (", StringComparison.Ordinal)],
        this.tests.Length
      );
    }

    this.overlay.StartTest(this.testIndex, this.tests.ElementAtOrDefault(this.testIndex - 1) ?? "");
  }

  /// <summary>
  /// Shows a step of the current test on the progress overlay, such as one site of several.
  /// </summary>
  protected void Step(string name, int index, int count) => this.overlay?.Step(name, index, count);

  /// <summary>
  /// Logs a check as passed or failed, so that a test reports every check and not only the first
  /// failed one.
  /// </summary>
  protected void Check(bool passed, string text) {
    TestScenario.log.Info($"  [{(passed ? "PASSED" : "FAILED")}] {text}");
    this.overlay?.Report(passed, text);

    this.FailedChecks += passed ? 0 : 1;
  }

  /// <summary>
  /// Fails the test when one of its checks failed: a test ends on it.
  /// The runner awaits a test returning a task, and reports the exception the task holds.
  /// </summary>
  protected Task Finish() =>
    this.FailedChecks is 0
      ? Task.CompletedTask
      : Task.FromException(
        new TestScenarioException($"{this.FailedChecks} checks failed, see the lines above.")
      );

  /// <summary>
  /// Reads the whole of the loaded map's highest water surface, which the camera's height follows:
  /// the game reads it one tile at a time, and skips its full readbacks of a new map while another
  /// is on its way, so that after a load the camera can follow the last city's surface for seconds,
  /// then rise or sink by metres in a frame, mid-test.
  /// </summary>
  private async Task ReadWaterSurface() {
    var water = this.World.GetExistingSystemManaged<WaterSystem>();

    // The game requests the new map's readbacks in the frame it records the steps that compute the
    // surface, and runs those steps after: a readback forced before the last one copies a surface
    // the game is about to compute again.
    await this.WaitFor(
      () => !water.IsNewMap,
      ModTestScenario.MostNewMapFrames,
      "the water to compute the new map's surface"
    );

    await this.WaitFrames(1);

    await this.WaitFor(
      () => !water.IsReadingMaxHeights,
      ModTestScenario.MostReadbackFrames,
      "the game's readback of the water's surface to land"
    );

    water.ReadAllMaxHeights();

    await this.WaitFor(
      () => !water.IsReadingMaxHeights,
      ModTestScenario.MostReadbackFrames,
      "the readback of the whole water surface to land"
    );
  }

  /// <summary>
  /// Whether the run goes on to another scenario after this one: the runner runs, in the order of
  /// its list, each scenario but the Debug ones whose category its filter holds, and none without a
  /// filter.
  /// </summary>
  private bool IsFollowed() {
    var filter = AutomationClientSystemAccessor.CategoryFilter;
    var type = this.GetType();

    return filter is not Category.None &&
      TestScenarioSystem.instance.scenarios.Values
        .SkipWhile(scenario => scenario.test != type)
        .Skip(1)
        .Any(scenario =>
          scenario.category is not Category.Debug &&
          (scenario.category & filter) == scenario.category
        );
  }

  /// <summary>
  /// Whether the camera looks at a point from its controller's distance, as the game lifts it.
  /// </summary>
  private static bool Sees(IGameCameraController camera, Vector3 point) {
    var seen = Camera.main.WorldToViewportPoint(point);

    return math.abs(seen.x - 0.5f) <= ModTestScenario.AimTolerance &&
      seen.y is >= 0f and <= 0.5f + ModTestScenario.AimTolerance &&
      seen.z / camera.zoom is >= 1f - ModTestScenario.AimTolerance and
        <= 1f + ModTestScenario.MostLift;
  }

  /// <summary>
  /// A test's name in words: <c>Sites_LayAsTheirLayout</c> reads "Sites: lay as their layout".
  /// </summary>
  private static string Words(string name) {
    var parts = name.Split('_');
    var spaced = parts.Select(static part => Regex.Replace(part, "(?<=[a-z0-9])(?=[A-Z])", " "));

    return string.Join(": ", spaced.Select((part, i) => i == 0 ? part : part.ToLowerInvariant()));
  }
}
