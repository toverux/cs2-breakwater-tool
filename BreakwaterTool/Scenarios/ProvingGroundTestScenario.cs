using System;
using System.Threading.Tasks;
using BreakwaterTool.Breakwaters;
using BreakwaterTool.Reflection;
using BreakwaterTool.Scenarios.Ground;
using Colossal.Serialization.Entities;
using Game;
using Game.Rendering;
using Game.SceneFlow;
using Game.Simulation;
using Unity.Mathematics;

namespace BreakwaterTool.Scenarios;

/// <summary>
/// Base class of the scenarios that lay breakwaters on the proving ground, under a new map in the
/// editor.
/// </summary>
internal abstract class ProvingGroundTestScenario : ModTestScenario {
  /// <summary>
  /// The most frames the sea takes to spread in from the map's edges to the open sea at its level.
  /// </summary>
  private const int MostSeaFrames = 2520;

  /// <summary>
  /// Out at sea in the map's middle, the last place the sea reaches as it spreads in from the
  /// map's edges.
  /// </summary>
  private static readonly float2 OpenSea = new(0f, -1000f);

  // Set once the ground is loaded, for the tests after the first.
  private bool isGroundLoaded;

  // The time of day the game had before the ground was lit, set back at the end.
  private (bool IsOverridden, float Time)? userTime;

  // The user's Anarchy editor option, set back at the end; null until the scenario changes it.
  private bool? userEditorOption;

  // The camera's move smoothing the game had before the ground was lit, set back at the end.
  private float? userMoveSmoothing;

  private CameraController Camera =>
    this.World.GetExistingSystemManaged<CameraUpdateSystem>().gamePlayController;

  /// <summary>
  /// Sets back Anarchy's editor option, the time of day and the camera, then returns to the main
  /// menu.
  /// </summary>
  protected override Task OnCleanup() {
    if (this.userEditorOption is {} option) {
      BreakwaterSystem.DebugEditorOption = option;
    }

    if (this.userMoveSmoothing is {} smoothing) {
      this.Camera.MoveSmoothing = smoothing;
    }

    if (this.userTime is var (isOverridden, time)) {
      var planetary = this.World.GetExistingSystemManaged<PlanetarySystem>();

      planetary.overrideTime = isOverridden;
      planetary.time = time;
    }

    return base.OnCleanup();
  }

  /// <summary>
  /// Loads a new map in the editor with the proving ground under it, unless an earlier test did.
  /// </summary>
  protected async Task EnsureGround() {
    if (GameManager.instance.gameMode is GameMode.Editor && this.isGroundLoaded) {
      return;
    }

    // The load must start from the game's own loop.
    await this.WaitFrames(2);

    if (!await GameManager.instance.Load(GameMode.Editor, Purpose.NewMap)) {
      throw new TestScenarioException("The new map did not load.");
    }

    await this.EndLoad();

    // Apply writes the heights the game reads within its call (TerrainSystem.FinalizeTerrainData,
    // in the decompile), so no condition shows the systems took them: the settle covers the
    // cascades' render on the terrain's next update and the water's reaction on its next one.
    ProvingGroundLoader.Apply(this.World);

    await this.WaitFrames(ModTestScenario.SettleFrames);

    this.isGroundLoaded = true;
  }

  /// <summary>
  /// Sets Anarchy's editor option, in memory only, and throws when it does not take: without it on,
  /// the editor hides and re-seats the stones like any prop.
  /// </summary>
  protected void SetEditorOption(bool isOn) {
    this.userEditorOption ??= BreakwaterSystem.DebugEditorOption;
    BreakwaterSystem.DebugEditorOption = isOn;

    if (BreakwaterSystem.DebugEditorOption != isOn) {
      throw new TestScenarioException(
        $"Anarchy's editor option cannot be set {(isOn ? "on" : "off")}: check the lookup of " +
        "AnarchyMod.Instance.Settings.PreventOverrideInEditor in AnarchyBridgeLink."
      );
    }
  }

  /// <summary>
  /// Sets the sea at a level, applied as the editor's water panel applies it, under a morning sun
  /// whose shadows fall across the rows, and checks the sea stands there out at sea.
  /// The camera's pivot then holds the height it is aimed at: the game sets it each frame to the
  /// water's highest surface under it, which it computes again on a change of the terrain and not
  /// of the sea, so that a shot after the sea's change can aim at the old sea's height.
  /// </summary>
  /// <param name="seaLevel">
  /// The sea's height, <see cref="ProvingGround.SeaLevel"/> for the sites the sea washes, or under
  /// <see cref="ProvingGround.SeaFloor"/> for dry ground.
  /// </param>
  protected async Task LightTheGround(double seaLevel) {
    var water = this.World.GetExistingSystemManaged<WaterSystem>();
    var planetary = this.World.GetExistingSystemManaged<PlanetarySystem>();

    this.userTime ??= (planetary.overrideTime, planetary.time);
    this.userMoveSmoothing ??= this.Camera.MoveSmoothing;
    this.Camera.MoveSmoothing = 1f;
    water.SeaLevel = (float) seaLevel;
    water.ResetToSealevel();
    planetary.overrideTime = true;
    planetary.time = 10f;

    var depth = (float) Math.Max(seaLevel - ProvingGround.SeaFloor, 0);

    await this.WaitUntil(
      () => math.abs(this.OpenSeaDepth() - depth) <= 1f,
      ProvingGroundTestScenario.MostSeaFrames
    );

    // For the sun's shadows, and for a sea that stood at its level already and ended the wait.
    await this.WaitFrames(ModTestScenario.SettleFrames);

    this.Check(
      math.abs(this.OpenSeaDepth() - depth) <= 1f,
      $"The sea stands at its level: {this.OpenSeaDepth():F1} m deep out at sea in its middle, " +
      $"for {depth:F1} m."
    );
  }

  private float OpenSeaDepth() => Album.SeaDepth(this.World, ProvingGroundTestScenario.OpenSea);
}
