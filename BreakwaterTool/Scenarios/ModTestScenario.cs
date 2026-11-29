using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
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
  /// Returns to the main menu after a scenario that loaded a city or a map, for the next scenario
  /// to start from; the run's last scenario leaves its scene, to look at once the run ends.
  /// </summary>
  protected override async Task OnCleanup() {
    this.overlay?.End();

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

    await this.WaitFrames(ModTestScenario.SettleFrames);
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
