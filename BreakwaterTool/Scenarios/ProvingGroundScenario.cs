using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using BreakwaterTool.Breakwaters;
using BreakwaterTool.Layout;
using BreakwaterTool.Scenarios.Ground;
using BreakwaterTool.Styles;
using BreakwaterTool.Systems;
using Colossal;
using Colossal.IO.AssetDatabase;
using Colossal.Serialization.Entities;
using Colossal.TestFramework;
using Game;
using Game.Assets;
using Game.Common;
using Game.Objects;
using Game.Prefabs;
using Game.SceneFlow;
using Game.Tools;
using Game.UI;
using Game.UI.Editor;
using Game.UI.Menu;
using JetBrains.Annotations;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace BreakwaterTool.Scenarios;

/// <summary>
/// Loads the proving ground under a new map in the editor and lays its sites through
/// <see cref="BreakwaterApi"/>, as another mod would.
/// The tests run in the order they are declared, on the one map, each from the city the one before
/// left: after each step, the city must hold exactly the stones each breakwater is expected to.
/// Anarchy's editor option starts off, its default, which makes the first lay the control showing
/// what the game does to plain props, then goes on; it changes in memory only, and is set back at
/// the end.
/// </summary>
[TestDescriptor($"{nameof(BreakwaterTool)}: Proving ground", ScenarioRegistry.ScenarioCategory)]
[UsedImplicitly]
internal sealed class ProvingGroundScenario : ProvingGroundTestScenario {
  /// <summary>
  /// The site laid with the option off, then on, under which the ground is raised.
  /// </summary>
  private const string ControlSite = "level";

  /// <summary>
  /// How far a fixture's number may be from the game's, in metres: the table holds millimetres, and
  /// a size or a centre comes from two of them.
  /// </summary>
  private const float TableRounding = 0.0015f;

  /// <summary>
  /// The name of the map and the city the scenario saves, which it deletes before and after.
  /// </summary>
  private const string SaveName = "BreakwaterTool proving ground";

  /// <summary>
  /// A vanilla prop the game neither hides nor re-seats.
  /// </summary>
  private const string InertProp = "ShipwayBuoy01";

  /// <summary>
  /// A vanilla prop the game re-seats, which Anarchy cannot protect, as it is not overridable.
  /// </summary>
  private const string UnprotectableProp = "BicycleStop03";

  /// <summary>
  /// The name of the prefab the save story removes between a save and its load.
  /// </summary>
  private const string GoneStone = "BreakwaterTool gone boulder";

  /// <summary>
  /// The name the API story's breakwater goes by among the laid sites.
  /// </summary>
  private const string ApiSite = "api";

  /// <summary>
  /// The name of the breakwater the API story leaves on its style among the laid sites.
  /// </summary>
  private const string StyledSite = "styled";

  /// <summary>
  /// A style's id no build knows, and a control it would declare, as a save from a later build
  /// holds them.
  /// </summary>
  private const string LaterStyle = "FromALaterBuild";

  private const string LaterControl = "Later";

  /// <summary>
  /// The toe the API story picks on <see cref="ApiOutline"/>: its first edge alone.
  /// </summary>
  private static readonly bool[] ApiToe = [true, false, false, false];

  // The stones each breakwater is expected to hold, by record, kept from step to step.
  private readonly Dictionary<Entity, Stone[]> expected = [];

  // Each laid site's breakwater, by the site's name.
  private readonly Dictionary<string, Entity> records = [];

  // The user's last save, the main menu's Continue, which the scenario's own saves take.
  private SaveGameMetadata? userLastSave;

  private static ProvingSite Control => ProvingSites.Named(ProvingGroundScenario.ControlSite);

  /// <summary>
  /// Where the option's control lays: the control site's outline moved inland, past every plot,
  /// onto plain ground, which leaves the site itself as its picture shows it.
  /// </summary>
  private static float2[] ControlOutline => ProvingGroundScenario.Inland(1200f);

  /// <summary>
  /// Where the save story lays the breakwater of the prefab it removes.
  /// </summary>
  private static float2[] GoneOutline => ProvingGroundScenario.Inland(1600f);

  /// <summary>
  /// Where the API story lays a breakwater by a style, then switches it to Custom.
  /// </summary>
  private static float2[] ApiOutline => ProvingGroundScenario.Inland(2000f);

  /// <summary>
  /// Where the API story lays the breakwater it leaves on its style.
  /// </summary>
  private static float2[] StyledOutline => ProvingGroundScenario.Inland(2400f);

  /// <summary>
  /// The default style off its defaults, an advanced control among them: what the API story lays
  /// by, and what the saves keep of the breakwater left on its style.
  /// </summary>
  private static BreakwaterLook StyledLook =>
    BreakwaterStyles.Default.Defaults
      .With(RockArmour.Roughness, 0.5f)
      .With(RockArmour.Variety, 0.8f)
      .With(RockArmour.Slope, 0.5f) with {
      Seed = 7
    };

  /// <summary>
  /// The Custom look the API story ends on, which the saves keep: the default style's stones, by
  /// the toe rule's parameters.
  /// </summary>
  private static BreakwaterLook ApiLook =>
    BreakwaterLook.Custom(
      BreakwaterSystem.DebugDefaultStones,
      BreakwaterParameters.Default with {
        Tumble = 0.2f,
        ToeShare = 0.6f,
        LevelHeight = 0.5f
      }
    );

  protected override async Task OnPrepare() {
    await base.OnPrepare();

    this.userLastSave = GameManager.instance.settings.userState.lastSaveGameMetadata;

    // Every editor-option test rests on setting the option: one that cannot be set fails here, by
    // the lookup to change, and not later on hidden stones.
    this.SetEditorOption(false);

    ProvingGroundScenario.DeleteSaves();
  }

  protected override async Task OnCleanup() {
    var userState = GameManager.instance.settings.userState;

    userState.lastSaveGameMetadata = this.userLastSave;
    userState.ApplyAndSave();

    await base.OnCleanup();

    // The run's last scenario keeps its city open: deleting the save it loaded from is harmless, as
    // GameManager.Save does to the save it overwrites.
    ProvingGroundScenario.DeleteSaves();
  }

  [Test]
  [UsedImplicitly]
  private async Task Ground_LoadsAsBuilt() {
    await this.EnsureGround();

    this.Check(
      ProvingGroundLoader.IsLoaded(this.World),
      "The game's heights are the proving ground's, value for value."
    );

    this.Check(
      ProvingGroundLoader.IsMapped(this.World),
      "The game maps the world onto them as the off-engine fixtures do: same resolution, scale " +
      "and offset."
    );

    await this.Finish();
  }

  [Test]
  [UsedImplicitly]
  private async Task EditorToolbar_EntersTheTool() {
    await this.EnsureGround();

    var toolbar = this.World.GetExistingSystemManaged<EditorToolUISystem>();
    var panels = this.World.GetExistingSystemManaged<EditorPanelUISystem>();
    var tool = this.World.GetExistingSystemManaged<BreakwaterToolSystem>();
    var button = toolbar.tools
      .OfType<EditorTool>()
      .FirstOrDefault(static candidate => candidate.id == BreakwaterToolSystem.Id);

    this.Check(
      button is not null && button.tool == tool,
      $"The editor's toolbar lists the tool: {button?.id ?? "no button"}. If not: the game no " +
      $"longer reads {nameof(EditorToolUISystem)}.{nameof(EditorToolUISystem.tools)}, which " +
      "BreakwaterToolUISystem.AddEditorTool appends to."
    );

    if (button is not null) {
      toolbar.activeTool = button;

      await this.WaitFrames(5);

      this.Check(
        tool.IsActive && panels.activePanel is BreakwaterToolPanelSystem,
        $"Its button enters the tool and opens its panel: active {tool.IsActive}, panel " +
        $"{panels.activePanel?.GetType().Name ?? "none"}."
      );

      toolbar.activeTool = null;

      await this.WaitFrames(5);

      this.Check(!tool.IsActive, $"Leaving the button leaves the tool: active {tool.IsActive}.");

      // Entered and left by its key, the tool goes through the toolbar as its button does, or the
      // Object tool loses the prefab it stores from the tool system as it is disabled.
      var objectTool = toolbar.tools.OfType<EditorPrefabTool>().First();
      var toolSystem = this.World.GetExistingSystemManaged<ToolSystem>();
      var prefabs = this.World.GetExistingSystemManaged<PrefabSystem>();
      var boulder = prefabs.GetPrefab<StaticObjectPrefab>(
        BreakwaterSystem.DebugPrefabs("Boulder01")[0]
      );

      toolbar.activeTool = objectTool;

      await this.WaitFrames(5);

      // The Object tool keeps the boulder only until the next load clears its choice (decompile:
      // PrefabToolPanelSystem.OnGameLoaded), so the choice needs no putting back.
      toolSystem.ActivatePrefabTool(boulder);

      await this.WaitFrames(5);

      var chosen = toolSystem.activePrefab;

      tool.Toggle();

      await this.WaitFrames(5);

      var wasActive = tool.IsActive;

      tool.Toggle();

      await this.WaitFrames(5);

      toolbar.activeTool = objectTool;

      await this.WaitFrames(5);

      this.Check(
        chosen == boulder && wasActive && toolSystem.activePrefab == boulder,
        $"Entered and left by its key, the tool leaves the Object tool its prefab: chosen " +
        $"{chosen?.name ?? "none"}, tool active {wasActive}, kept " +
        $"{toolSystem.activePrefab?.name ?? "none"}. If not: " +
        $"{nameof(BreakwaterToolSystem)}.{nameof(BreakwaterToolSystem.Toggle)} no longer goes " +
        "through the editor's toolbar, or the toolbar no longer disables the outgoing tool " +
        "while it is still the tool system's active one; either way the tool system already " +
        "holds another tool when EditorPrefabTool.OnDisable stores the Object tool's prefab."
      );

      toolbar.activeTool = null;

      await this.WaitFrames(5);

      // EditorTool.OnDisable resets the tool system only where EditorTool.tool is set, which
      // EditorPrefabTool never sets (decompile), so the step resets it for the tests after.
      toolSystem.ActivatePrefabTool(null);

      await this.WaitFrames(5);
    }

    await this.Finish();
  }

  [Test]
  [UsedImplicitly]
  private async Task Stones_AreTheFixtures() {
    await this.EnsureGround();

    (string Choice, IReadOnlyList<StoneShape> Fixtures)[] choices = [
      (FixtureStones.Boulder, FixtureStones.Boulders), (FixtureStones.Crate, FixtureStones.Crates)
    ];

    foreach (var (choice, fixtures) in choices) {
      var stones = BreakwaterSystem.DebugShapes(choice)
        .OrderBy(static stone => stone.Name)
        .ToArray();

      this.Check(
        stones.Length == fixtures.Count,
        $"{choice} lays {stones.Length} stones, the fixtures stand for {fixtures.Count}."
      );

      foreach (var ((name, shape), fixture) in stones.Zip(fixtures, static (a, b) => (a, b))) {
        var game = ProvingGroundScenario.Describe(shape);
        var isAgreed = ProvingGroundScenario.Facts(shape)
          .Zip(ProvingGroundScenario.Facts(fixture), static (a, b) => math.abs(a - b))
          .All(static gap => gap <= ProvingGroundScenario.TableRounding);

        this.Check(
          isAgreed,
          isAgreed
            ? $"{name}: {game}."
            : $"{name}: {game}, its fixture {ProvingGroundScenario.Describe(fixture)}: " +
            "measure the stones again, then approve the pictures again."
        );
      }
    }

    await this.Finish();
  }

  [Test]
  [UsedImplicitly]
  private async Task EditorOptionOff_TheGameHidesAndMovesTheStones() {
    await this.EnsureGround();

    this.Check(
      BreakwaterSystem.DebugProtection()
        .EndsWith($"editor option {false}", StringComparison.Ordinal),
      $"The tool reads Anarchy's editor option as off: {BreakwaterSystem.DebugProtection()}."
    );

    var site = ProvingGroundScenario.Control;
    var outline = ProvingGroundScenario.ControlOutline;

    var record = await this.Lay("control", outline, ProvingGroundScenario.Look(site));

    // On the same outline, a prop the game neither hides nor re-seats, which needs no protection.
    var inert = await this.Lay(
      ProvingGroundScenario.InertProp,
      outline,
      BreakwaterLook.Custom(BreakwaterSystem.DebugPrefabs(ProvingGroundScenario.InertProp))
    );

    var laid = this.expected[record].Length;
    var hidden = CityStones.Hidden(this.World, record);

    this.Check(
      hidden > 0,
      $"The game hides {hidden} of the {laid} stones it finds overlapping. None: Anarchy now " +
      "protects in the editor by default, so drop the editor option warning, and find another " +
      "control."
    );

    this.Check(
      this.expected[inert].Length > 0 && CityStones.Hidden(this.World, inert) == 0,
      $"Beside it, the game hides none of the {this.expected[inert].Length} " +
      $"{ProvingGroundScenario.InertProp} stones."
    );

    var rise = await this.Raise(outline);
    var moved = this.City(record);
    var inertMoved = this.City(inert);

    this.Check(
      rise > 1f && moved.Missing.Count > 0,
      $"Raised {rise:F1} m, the ground moves {moved.Missing.Count} of the {laid} stones: {moved}."
    );

    this.Check(
      inertMoved.Holds,
      $"Raised, the ground moves none of the {ProvingGroundScenario.InertProp} stones: " +
      $"{inertMoved}."
    );

    this.Check(
      BreakwaterApi.Delete(record) is null && BreakwaterApi.Delete(inert) is null,
      "The control and its inert neighbour are deleted."
    );

    await this.WaitFrames(2);

    this.expected.Remove(record);
    this.expected.Remove(inert);
    this.records.Remove("control");
    this.records.Remove(ProvingGroundScenario.InertProp);
    this.CheckCity("Deleted, the control and its neighbour leave no stone");

    await this.Finish();
  }

  [Test]
  [UsedImplicitly]
  private async Task Sites_LayAsPlanned() {
    await this.EnsureGround();

    this.SetEditorOption(true);

    foreach (var (site, index) in ProvingSites.All.Select(static (site, i) => (site, i + 1))) {
      this.Step(site.Name, index, ProvingSites.All.Count);

      if (site.Verdict is LayoutVerdict.Laid) {
        await this.Lay(site);
        this.CheckCity(site.Name);

        continue;
      }

      var outcome = BreakwaterApi.Create(site.Outline, ProvingGroundScenario.Look(site));

      this.Check(
        outcome.Breakwater == Entity.Null && outcome.WhyNothing is not null,
        $"{site.Name} lays nothing: {outcome.WhyNothing}."
      );
    }

    await this.Finish();
  }

  [Test]
  [UsedImplicitly]
  private async Task Album_ShowsEachSite() {
    await this.EnsureGround();
    await this.LightTheGround(ProvingGround.SeaLevel);

    var album = new Album();
    var sites = ProvingSites.All.Where(static site => site.Verdict is LayoutVerdict.Laid).ToArray();

    foreach (var (site, index) in sites.Select(static (site, i) => (site, i + 1))) {
      this.Step(site.Name, index, sites.Length);
      Album.Aim(this.World, site);

      await this.CameraOnAim(site.Name);

      album.Shoot(site);
    }

    var page = album.Close();

    this.Check(
      sites.All(site => File.Exists(Path.Combine(album.Folder, $"{site.Name}.png"))),
      $"The album shows the {sites.Length} sites: {page}."
    );

    await this.Finish();
  }

  [Test]
  [UsedImplicitly]
  private async Task EditorOptionOn_TheStonesHoldThroughATerrainEdit() {
    await this.EnsureGround();

    var site = ProvingGroundScenario.Control;
    var record = this.records[site.Name];

    this.Check(!BreakwaterApi.IsOutdated(record), $"Before the edit, {site.Name} is not outdated.");

    var rise = await this.Raise(site.Outline);

    this.Check(rise > 1f, $"The ground under {site.Name} rises {rise:F1} m.");
    this.Check(BreakwaterApi.IsOutdated(record), $"Raised under it, {site.Name} is outdated.");
    this.CheckCity($"Raised under {site.Name}");

    await this.Finish();
  }

  [Test]
  [UsedImplicitly]
  private async Task Operations_EachLeavesTheCityAsPlanned() {
    await this.EnsureGround();

    var listed = BreakwaterApi.List();

    this.Check(
      listed.Length == this.expected.Count && listed.All(this.expected.ContainsKey),
      $"List gives the {listed.Length} breakwaters laid, of {this.expected.Count}."
    );

    var jettySite = ProvingSites.Named("jetty");
    var jetty = this.records[jettySite.Name];
    var jettyLook = ProvingGroundScenario.Look(jettySite);
    var info = BreakwaterApi.Read(jetty);

    this.Check(
      info is not null &&
      info.Polygon.SequenceEqual(jettySite.Outline) &&
      info.Look == jettyLook &&
      info.Stones.Length == this.expected[jetty].Length,
      $"Read gives the jetty as laid: {info?.Polygon.Length} points, {info?.Stones.Length} stones."
    );

    // A stone moved by hand before the snapshot: only the snapshot's own stones hold it after the
    // revert, and no fresh lay of the jetty's look does.
    var manager = this.World.EntityManager;
    var nudgedStone = BreakwaterApi.Read(jetty)!.Stones[0];
    var nudged = manager.GetComponentData<Transform>(nudgedStone);

    nudged.m_Position.x += 1f;
    manager.SetComponentData(nudgedStone, nudged);

    var snapshotStones = CityStones.ByRecord(this.World)[jetty];

    this.Check(
      BreakwaterSystem.DebugSnapshot(jetty).StartsWith("snapshot", StringComparison.Ordinal),
      "A snapshot of the jetty is taken, a stone of it moved by hand."
    );

    this.Check(
      BreakwaterApi.Edit(
        jetty,
        look: jettyLook with {
          Seed = 2
        }
      ) is null,
      "The jetty is edited to another seed."
    );

    await this.WaitFrames(2);

    this.Expect(jetty);
    this.CheckCity("Edited to another seed, the jetty");
    this.Check(BreakwaterSystem.DebugRevert() is null, "The jetty is reverted to its snapshot.");

    await this.WaitFrames(2);

    this.expected[jetty] = snapshotStones;
    this.CheckCity("Reverted to its snapshot, the jetty has its stone moved by hand");

    this.Check(
      BreakwaterApi.Read(jetty)?.Look == jettyLook,
      "Reverted, the jetty reads its look as at the snapshot."
    );

    // A player's hand: a whole breakwater bulldozed stone by stone, as the bulldozer deletes, and
    // a stone moved a metre, as Move It moves one.
    var revetment = this.records["revetment"];
    var bulldozed = BreakwaterApi.Read(revetment)!.Stones;
    var stones = BreakwaterApi.Read(jetty)!.Stones;
    var moved = manager.GetComponentData<Transform>(stones[0]);

    moved.m_Position.x += 1f;
    manager.SetComponentData(stones[0], moved);

    foreach (var stone in bulldozed) {
      manager.AddComponent<Deleted>(stone);
    }

    await this.WaitFrames(2);

    var broken = this.City();

    this.Check(
      broken.Missing.Count == bulldozed.Length + 1 && broken.Extra.Count == 1,
      $"The revetment's {bulldozed.Length} stones deleted and a jetty stone moved by hand: " +
      $"{broken}."
    );

    this.Check(
      BreakwaterApi.FitToTerrain(revetment) is null && BreakwaterApi.FitToTerrain(jetty) is null,
      "The revetment and the jetty are fitted again."
    );

    await this.WaitFrames(2);

    this.Expect(jetty);
    this.CheckCity("Fitted, the revetment has every stone back and the jetty its moved one");

    // Choices the tool leaves out: a prop Anarchy cannot protect, beside the crates, alone, and a
    // prefab that is no stone at all.
    var cornerToeSite = ProvingSites.Named("corner-toe");
    var cornerToe = this.records[cornerToeSite.Name];
    var unprotectable = BreakwaterSystem.DebugPrefabs(ProvingGroundScenario.UnprotectableProp);
    var crates = ProvingGroundScenario.Look(cornerToeSite);

    var mixed = crates with {
      StonePrefabs = [.. crates.StonePrefabs, .. unprotectable]
    };

    this.Check(
      BreakwaterApi.Edit(cornerToe, look: mixed) is null &&
      BreakwaterSystem.DebugLastLayout()
        .Contains($"unprotectable [{ProvingGroundScenario.UnprotectableProp}]"),
      $"Choosing {ProvingGroundScenario.UnprotectableProp} beside the crates, the corner-toe " +
      $"site leaves it out: {BreakwaterSystem.DebugLastLayout()}."
    );

    await this.WaitFrames(2);

    this.Expect(cornerToe);
    this.CheckCity(
      $"Edited to choose {ProvingGroundScenario.UnprotectableProp} too, the corner-toe"
    );

    var alone = BreakwaterApi.Create(cornerToeSite.Outline, BreakwaterLook.Custom(unprotectable));

    var car = BreakwaterApi.Create(
      cornerToeSite.Outline,
      BreakwaterLook.Custom([ProvingGroundScenario.Car(this.World)])
    );

    this.Check(
      alone.Breakwater == Entity.Null && alone.WhyNothing is not null,
      $"Choosing {ProvingGroundScenario.UnprotectableProp} alone lays nothing: {alone.WhyNothing}."
    );

    this.Check(
      car.Breakwater == Entity.Null && car.WhyNothing is not null,
      $"Choosing a car lays nothing: {car.WhyNothing}."
    );

    var nearGuardSite = ProvingSites.Named("near-guard");

    this.Check(
      BreakwaterApi.Delete(this.records[nearGuardSite.Name]) is null,
      "The near-guard site is deleted."
    );

    await this.WaitFrames(2);

    this.expected.Remove(this.records[nearGuardSite.Name]);

    // Created in the frame's most fragile place, as another mod's system may call.
    var outcome = new BreakwaterOutcome(Entity.Null, "not called");

    await LateCallSystem.Call(() =>
      outcome = BreakwaterApi.Create(
        nearGuardSite.Outline,
        ProvingGroundScenario.Look(nearGuardSite)
      )
    );

    this.Check(
      outcome.WhyNothing is null,
      $"The near-guard site is created again from {nameof(SystemUpdatePhase.ModificationEnd)}: " +
      $"{outcome.WhyNothing ?? "laid"}."
    );

    await this.WaitFrames(2);

    this.Expect(outcome.Breakwater);
    this.records[nearGuardSite.Name] = outcome.Breakwater;
    this.CheckCity(
      $"Created from {nameof(SystemUpdatePhase.ModificationEnd)}, the near-guard site"
    );

    await this.Finish();
  }

  /// <summary>
  /// A breakwater laid and edited by a style's id and its control values, switched to Custom with
  /// every stone where it was, then edited by Custom's parameters and a picked toe; and another
  /// left on its style, off its defaults, for the saves to keep.
  /// </summary>
  [Test]
  [UsedImplicitly]
  private async Task Api_LaysByAStyleThenSwitchesItToCustom() {
    await this.EnsureGround();

    var listed = BreakwaterApi.Styles;

    this.Check(
      listed.Select(static style => style.Id)
        .SequenceEqual(BreakwaterStyles.All.Select(static style => style.Id)) &&
      listed.All(static style => style.Controls.Count > 0),
      "The API lists the styles, each with its controls: " +
      $"{string.Join(", ", listed.Select(static style => $"{style.Id} ({style.Controls.Count})"))}."
    );

    var styled = ProvingGroundScenario.StyledLook;

    await this.Lay(ProvingGroundScenario.StyledSite, ProvingGroundScenario.StyledOutline, styled);

    var record = await this.Lay(
      ProvingGroundScenario.ApiSite,
      ProvingGroundScenario.ApiOutline,
      styled
    );

    this.CheckApiRead(record, styled, null, "Created by a style and its control values");
    this.CheckCity("Created through the API by a style and its control values");

    var spaced = styled.With(StyleDefinition.Density, 0.5f);

    await this.EditApi(record, [], spaced, "Given another value of a control");
    this.CheckApiRead(record, spaced, null, "Given another value of a control");

    // Custom takes what the style resolves to and lays nothing: the same entities stand, and they
    // are what Custom's look would lay.
    var stones = BreakwaterApi.Read(record)?.Stones ?? [];
    var why = BreakwaterApi.SwitchToCustom(record);

    await this.WaitFrames(2);

    var custom = BreakwaterApi.Read(record);

    this.Check(
      why is null &&
      stones.Length > 0 &&
      custom is { Look.Style: CustomStyle.Id, Look.StonePrefabs.Count: > 0 } &&
      custom.Stones.SequenceEqual(stones),
      $"Switched to Custom, the breakwater keeps its {stones.Length} stones as they are: " +
      $"{why ?? "switched"}, style {custom?.Look.Style}, {custom?.Stones.Length} stones."
    );

    this.Expect(record);
    this.CheckCity("Switched to Custom, whose look lays the stones that stand");

    var toe = ProvingGroundScenario.ApiToe;
    var tuned = ProvingGroundScenario.ApiLook;

    await this.EditApi(record, toe, null, "Given a toe through the API");

    // The layout chooses the toe again, by the toe rule's parameters.
    await this.EditApi(record, [], tuned, "Given the toe rule's parameters and no toe");
    this.CheckApiRead(record, tuned, null, "Given the toe rule's parameters and no toe");

    // The saves keep it so.
    await this.EditApi(record, toe, null, "Given the toe again");
    this.CheckApiRead(record, tuned, toe, "Given the toe again");

    await this.Finish();
  }

  [Test]
  [UsedImplicitly]
  private async Task Saves_KeepEveryStone() {
    await this.EnsureGround();

    this.CheckCity("Before saving");
    this.CheckRecords("Before saving");

    var capture = this.expected.Values.SelectMany(static stones => stones).ToArray();
    var map = await this.SaveMap();

    await this.Load(GameMode.Editor, Purpose.LoadMap, map);
    this.CheckSaved("The saved map, loaded in the editor", capture);
    this.CheckRecords("The saved map, loaded in the editor");

    await this.StartNewCity(map.id, ProvingGroundScenario.SaveName);
    this.CheckSaved("A city started from the map", capture);
    this.CheckRecords("A city started from the map");

    // A breakwater of a prefab the next load will not find, as when its asset or its mod is gone: a
    // boulder's copy under a name of its own, laid inland, saved, then removed with its stones.
    var prefabs = this.World.GetExistingSystemManaged<PrefabSystem>();

    var goneStone = prefabs.DuplicatePrefab(
      prefabs.GetPrefab<StaticObjectPrefab>(BreakwaterSystem.DebugPrefabs("Boulder01")[0]),
      ProvingGroundScenario.GoneStone
    );

    // The game sets a new prefab's data up over its next updates.
    await this.WaitFrames(10);

    var goneOutline = ProvingGroundScenario.GoneOutline;

    var gone = await this.Lay(
      ProvingGroundScenario.GoneStone,
      goneOutline,
      BreakwaterLook.Custom([prefabs.GetEntity(goneStone)])
    );

    // A breakwater of a style the next load will not know, as a save from a later build holds one:
    // the one left on its style, read first as the saves kept it.
    var unknown = ProvingGroundScenario.At(ProvingGroundScenario.StyledOutline);

    this.CheckApiRead(
      unknown,
      ProvingGroundScenario.StyledLook,
      null,
      "A city started from the saved map keeps a breakwater's style and its control values:"
    );

    var manager = this.World.EntityManager;
    var later = manager.GetComponentData<BreakwaterRecord>(unknown);

    later.style = BreakwaterRecord.Text(ProvingGroundScenario.LaterStyle);
    manager.SetComponentData(unknown, later);

    manager.GetBuffer<BreakwaterControlValue>(unknown)
      .Add(new BreakwaterControlValue(ProvingGroundScenario.LaterControl, 3f));

    var city = await this.SaveCity();
    var goneLaid = this.expected[gone].Length;

    this.Check(
      BreakwaterApi.Delete(gone) is null,
      "The stand-in breakwater is saved, then deleted."
    );

    await this.WaitFrames(2);

    this.expected.Remove(gone);
    this.records.Remove(ProvingGroundScenario.GoneStone);
    prefabs.RemovePrefab(goneStone);

    await this.WaitFrames(2);
    await this.Load(GameMode.Game, Purpose.LoadGame, city);

    gone = ProvingGroundScenario.At(goneOutline);

    this.CheckSaved("The saved city, loaded", capture, gone);
    this.CheckRecords("The saved city, loaded", gone);
    this.CheckGone(gone, goneLaid);

    this.CheckApiRead(
      ProvingGroundScenario.At(ProvingGroundScenario.ApiOutline),
      ProvingGroundScenario.ApiLook,
      ProvingGroundScenario.ApiToe,
      "The saved city, loaded, holds the API's breakwater:"
    );

    await this.CheckUnknownStyle(capture, gone);

    var why = BreakwaterApi.FitToTerrain(gone);

    await this.WaitFrames(2);

    this.Check(
      why is not null || CityStones.ByRecord(this.World).ContainsKey(gone),
      $"Fitted, the breakwater of the removed prefab answers: {why ?? "laid"}."
    );

    await this.SaveCity();

    this.Check(
      BreakwaterApi.Delete(gone) is null,
      "The city saves again, and the breakwater of the removed prefab is deleted."
    );

    await this.WaitFrames(2);

    // The one fit: the control site, raised and left as laid since the editor, which no load laid
    // again, as the checks above prove.
    this.expected.Clear();

    foreach (var (record, stones) in CityStones.ByRecord(this.World)) {
      this.expected[record] = stones;
    }

    var level = this.expected.Keys.First(static record =>
      BreakwaterApi.Read(record)
        ?.Polygon.SequenceEqual(ProvingGroundScenario.Control.Outline) is true
    );

    var before = this.expected[level];

    this.Check(
      BreakwaterApi.IsOutdated(level),
      "Raised in the editor and saved, the control site loads outdated."
    );

    this.Check(BreakwaterApi.FitToTerrain(level) is null, "The control site is fitted.");

    await this.WaitFrames(2);

    this.Check(!BreakwaterApi.IsOutdated(level), "Fitted, the control site is no longer outdated.");
    this.Expect(level);

    var reseated = CityStones.Compare(before, this.expected[level]);

    this.Check(
      reseated.Missing.Count == before.Length,
      $"Fitted, the control site's stones all move to the raised ground: {reseated}."
    );

    this.CheckCity("Fitted in the city, the control site");

    await this.Finish();
  }

  /// <summary>
  /// A shape as the layout sees it, in its long axis frame, to the millimetre the fixture table
  /// holds: its whole footprint, which sets that frame, the footprint above the default embed line,
  /// and its height.
  /// </summary>
  private static string Describe(StoneShape shape) {
    var whole = shape.Footprint(0f, out var wholeCentre);
    var shown = shape.Footprint(BreakwaterParameters.Default.Embed, out var shownCentre);

    return string.Join(
      ", ",
      FormattableString.Invariant(
        $"whole {whole.x:F3} × {whole.y:F3} at ({wholeCentre.x:F3}, {wholeCentre.y:F3})"
      ),
      FormattableString.Invariant(
        $"shown {shown.x:F3} × {shown.y:F3} at ({shownCentre.x:F3}, {shownCentre.y:F3})"
      ),
      FormattableString.Invariant($"{shape.MinY:F3} to {shape.MaxY:F3}")
    );
  }

  /// <summary>
  /// The numbers <see cref="Describe"/> shows.
  /// </summary>
  private static float[] Facts(StoneShape shape) {
    var whole = shape.Footprint(0f, out var wholeCentre);
    var shown = shape.Footprint(BreakwaterParameters.Default.Embed, out var shownCentre);

    return [
      whole.x,
      whole.y,
      wholeCentre.x,
      wholeCentre.y,
      shown.x,
      shown.y,
      shownCentre.x,
      shownCentre.y,
      shape.MinY,
      shape.MaxY
    ];
  }

  /// <summary>
  /// A site's own look, its stones the game's.
  /// </summary>
  private static BreakwaterLook Look(ProvingSite site) => site.Look(BreakwaterSystem.DebugCatalog);

  /// <summary>
  /// The breakwater of an outline, which a load gives another entity; none when the city holds none
  /// there.
  /// </summary>
  private static Entity At(float2[] outline) =>
    BreakwaterApi.List()
      .FirstOrDefault(record => BreakwaterApi.Read(record)?.Polygon.SequenceEqual(outline) is true);

  private static float2[] Inland(float metres) => [
    .. ProvingGroundScenario.Control.Outline.Select(point => point + new float2(0f, metres))
  ];

  /// <summary>
  /// A car's prefab, which has a geometry and is no stone.
  /// </summary>
  private static Entity Car(World world) {
    using var query = world.EntityManager.CreateEntityQuery(
      ComponentType.ReadOnly<CarData>(),
      ComponentType.ReadOnly<PrefabData>()
    );

    using var cars = query.ToEntityArray(Allocator.Temp);

    return cars[0];
  }

  /// <summary>
  /// Lays a site through the API, and expects the game's own plan for it from then on.
  /// </summary>
  private Task<Entity> Lay(ProvingSite site) =>
    this.Lay(site.Name, site.Outline, ProvingGroundScenario.Look(site));

  /// <summary>
  /// Lays a breakwater through the API, and expects the game's own plan for it from then on.
  /// </summary>
  private async Task<Entity> Lay(string name, float2[] outline, BreakwaterLook look) {
    var outcome = BreakwaterApi.Create(outline, look);

    if (outcome.Breakwater == Entity.Null) {
      this.Check(false, $"{name} lays nothing: {outcome.WhyNothing}.");
    }

    // The system lays at its next update.
    await this.WaitFrames(2);

    this.Expect(outcome.Breakwater);
    this.records[name] = outcome.Breakwater;

    return outcome.Breakwater;
  }

  /// <summary>
  /// Edits a breakwater's toe and eventually its look through the API, then checks the city holds
  /// the game's own plan for it.
  /// </summary>
  private async Task EditApi(Entity record, bool[] toe, BreakwaterLook? look, string step) {
    this.Check(
      BreakwaterApi.Edit(record, look: look, toeEdges: toe) is null,
      $"{step}: the edit lays."
    );

    await this.WaitFrames(2);

    this.Expect(record);
    this.CheckCity(step);
  }

  /// <summary>
  /// Checks that the API reads a breakwater's look and toe as given, a null toe being the layout's
  /// choice.
  /// </summary>
  private void CheckApiRead(Entity record, BreakwaterLook look, bool[]? toe, string step) {
    var info = BreakwaterApi.Read(record);
    var isToe = toe is null ? info?.ToeEdges is null : info?.ToeEdges?.SequenceEqual(toe) is true;

    var read = info?.ToeEdges is {} edges
      ? string.Concat(edges.Select(static edge => edge ? '1' : '0'))
      : "the layout's";

    this.Check(
      info?.Look == look && isToe,
      $"{step}, the API reads its look ({info?.Look == look}) and its toe ({read})."
    );
  }

  /// <summary>
  /// Expects the game's own plan for a breakwater from then on.
  /// </summary>
  private void Expect(Entity record) =>
    this.expected[record] = BreakwaterSystem.DebugPlan(record) is {} plan
      ? CityStones.Named(this.World, plan)
      : [];

  /// <summary>
  /// Raises the ground under an outline's middle by some metres with the terrain tool's brush, and
  /// gives the rise once the game's systems had the frames to follow it.
  /// </summary>
  private async Task<float> Raise(float2[] outline) {
    const float metres = 4f;

    var middle = outline.Aggregate(float2.zero, static (sum, point) => sum + point) /
      outline.Length;

    var before = Terraform.Height(this.World, middle);

    for (var stroke = 0; stroke < 200; stroke++) {
      if (Terraform.Height(this.World, middle) - before >= metres) {
        break;
      }

      Terraform.Stroke(this.World, middle);

      await this.WaitFrames(2);
    }

    await this.WaitFrames(60);

    return Terraform.Height(this.World, middle) - before;
  }

  private StoneCheck City(Entity record) =>
    CityStones.Compare(
      this.expected[record],
      CityStones.ByRecord(this.World).TryGetValue(record, out var stones) ? stones : []
    );

  private StoneCheck City() =>
    CityStones.Compare(
      this.expected.Values.SelectMany(static stones => stones),
      CityStones.ByRecord(this.World).Values.SelectMany(static stones => stones)
    );

  /// <summary>
  /// Checks that the city holds exactly the stones expected, all of them visible.
  /// </summary>
  private void CheckCity(string step) {
    var city = this.City();
    var hidden = CityStones.Hidden(this.World);

    this.Check(city.Holds && hidden == 0, $"{step}: {city}, {hidden} hidden.");
  }

  /// <summary>
  /// Checks that a loaded map or city holds exactly the stones captured before it was saved, all of
  /// them visible, but for one breakwater's when the step names it.
  /// </summary>
  private void CheckSaved(string step, IEnumerable<Stone> capture, Entity except = default) {
    var city = CityStones.Compare(
      capture,
      CityStones.ByRecord(this.World)
        .Where(pair => pair.Key != except)
        .SelectMany(static pair => pair.Value)
    );

    var hidden = CityStones.Hidden(this.World);

    this.Check(city.Holds && hidden == 0, $"{step}: {city}, {hidden} hidden.");
  }

  /// <summary>
  /// Checks that the breakwaters the API lists are those the stones link to, each choosing prefabs
  /// the game has, but for one breakwater when the step names it.
  /// </summary>
  private void CheckRecords(string step, Entity except = default) {
    var manager = this.World.EntityManager;
    var prefabs = this.World.GetExistingSystemManaged<PrefabSystem>();
    var listed = BreakwaterApi.List().Where(record => record != except).ToArray();
    var linked = CityStones.ByRecord(this.World).Keys.Where(record => record != except).ToArray();

    var choices = listed
      .SelectMany(static record => BreakwaterApi.Read(record)?.Look.StonePrefabs ?? [])
      .Distinct()
      .Select(prefab => manager.Exists(prefab) && manager.HasComponent<PrefabData>(prefab)
        ? prefabs.GetPrefabName(prefab)
        : $"{prefab}, gone"
      )
      .ToArray();

    this.Check(
      listed.Length == linked.Length &&
      listed.All(linked.Contains) &&
      !choices.Any(static choice => choice.EndsWith(", gone", StringComparison.Ordinal)),
      $"{step}: {listed.Length} breakwaters listed, {linked.Length} linked to, choosing " +
      $"{string.Join(", ", choices)}."
    );
  }

  /// <summary>
  /// Checks that a breakwater of a style this build does not know loaded with its look as saved and
  /// its stones as laid, refuses every lay and changes nothing by it, then lays once it is given a
  /// style this build lists.
  /// </summary>
  /// <param name="capture">The stones the city held before it was saved.</param>
  /// <param name="gone">The breakwater whose stones the capture lacks.</param>
  private async Task CheckUnknownStyle(IEnumerable<Stone> capture, Entity gone) {
    var unknown = ProvingGroundScenario.At(ProvingGroundScenario.StyledOutline);
    var info = BreakwaterApi.Read(unknown);
    var styled = ProvingGroundScenario.StyledLook;

    // Read as saved: the controls the style declared then, and the one no build knows.
    this.Check(
      info is { Look.Style: ProvingGroundScenario.LaterStyle, Stones.Length: > 0 } &&
      info.Look.Controls.TryGetValue(ProvingGroundScenario.LaterControl, out var later) &&
      later is 3f &&
      styled.Controls.All(pair =>
        info.Look.Controls.TryGetValue(pair.Key, out var value) && value == pair.Value
      ),
      "A breakwater of a style this build does not know loads with its look as saved and its " +
      $"stones: style {info?.Look.Style}, {info?.Look.Controls.Count} control values, " +
      $"{info?.Stones.Length} stones."
    );

    var fit = BreakwaterApi.FitToTerrain(unknown);
    var reshaped = BreakwaterApi.Edit(unknown, ProvingGroundScenario.Inland(2800f));

    await this.WaitFrames(2);

    this.Check(
      fit is not null &&
      reshaped is not null &&
      BreakwaterSystem.DebugLastLayout()
        .StartsWith(nameof(LayoutVerdict.UnknownStyle), StringComparison.Ordinal) &&
      BreakwaterApi.Read(unknown)?.Look == info?.Look,
      $"It refuses a fit ({fit}) and an edit of its outline ({reshaped}), its look kept: " +
      $"{BreakwaterSystem.DebugLastLayout()}."
    );

    this.CheckSaved("Refused, the breakwater of an unknown style keeps its stones", capture, gone);

    this.Check(
      BreakwaterApi.Edit(unknown, look: styled) is null,
      "Given a style this build lists, it lays."
    );

    await this.WaitFrames(2);

    this.CheckApiRead(unknown, styled, null, "Given a style this build lists");
  }

  /// <summary>
  /// Checks that the breakwater of a removed prefab loads with its choice read as gone, and every
  /// stone it laid, which the game keeps on its placeholder of the prefab.
  /// </summary>
  private void CheckGone(Entity gone, int laid) {
    var manager = this.World.EntityManager;
    var choice = gone == Entity.Null ? [] : BreakwaterApi.Read(gone)!.Look.StonePrefabs;
    var stones = CityStones.ByRecord(this.World).TryGetValue(gone, out var linked) ? linked : [];

    var isGone = choice.Count > 0 &&
      choice.All(prefab =>
        !manager.Exists(prefab) ||
        !manager.HasComponent<PrefabData>(prefab) ||
        !manager.IsComponentEnabled<PrefabData>(prefab)
      );

    this.Check(
      gone != Entity.Null && isGone && stones.Length == laid,
      $"The breakwater of the removed prefab loads, choosing {string.Join(", ", choice)}, read " +
      $"as gone: {isGone}; {stones.Length} of its {laid} stones loaded, as " +
      $"{string.Join(", ", stones.Select(static stone => stone.Prefab).Distinct())}."
    );
  }

  /// <summary>
  /// Saves the editor's map as its map panel saves a new one.
  /// </summary>
  private async Task<MapMetadata> SaveMap() {
    var saved = new TaskCompletionSource<MapMetadata>();

    typeof(MapPanelSystem)
      .GetMethod("OnSaveMap", BindingFlags.NonPublic | BindingFlags.Instance)!
      .Invoke(
        this.World.GetExistingSystemManaged<MapPanelSystem>(),
        [ProvingGroundScenario.SaveName, null, new Action<MapMetadata>(saved.SetResult)]
      );

    return await this.Within(saved.Task, "The map is not saved.");
  }

  /// <summary>
  /// Saves the city as the game's exit backup does, with no preview.
  /// </summary>
  private async Task<SaveGameMetadata> SaveCity() {
    var saved = new TaskCompletionSource<bool>();
    var info = this.World.GetExistingSystemManaged<MenuUISystem>().GetSaveInfo(false);

    // Awaited through the completion source, which the save's own task sets.
    _ = TaskManager.instance.EnqueueTask(
      "SaveLoadGame",
      async () => saved.SetResult(
        await GameManager.instance.Save(
          ProvingGroundScenario.SaveName,
          info,
          AssetDatabase.user,
          (ScreenCaptureHelper.AsyncRequest?) null
        )
      ),
      1
    );

    await this.Within(saved.Task, "The city is not saved.");

    return AssetDatabase.user.GetAssets(default(SearchFilter<SaveGameMetadata>))
        .FirstOrDefault(static save => save.name == ProvingGroundScenario.SaveName) ??
      throw new TestScenarioException("The saved city is not found.");
  }

  /// <summary>
  /// Deletes the map and the city the scenario saves, as the game deletes a save it overwrites.
  /// </summary>
  private static void DeleteSaves() {
    foreach (var path in (AssetDataPath[]) [
        SaveHelpers.GetAssetDataPath<MapMetadata>(
          AssetDatabase.user,
          ProvingGroundScenario.SaveName
        ),
        SaveHelpers.GetAssetDataPath<SaveGameMetadata>(
          AssetDatabase.user,
          ProvingGroundScenario.SaveName
        )
      ]) {
      if (AssetDatabase.user.Exists<PackageAsset>(path, out var package)) {
        AssetDatabase.user.DeleteAsset(package);
      }
    }
  }

  private async Task Load(GameMode mode, Purpose purpose, IAssetData asset) {
    // The load must start from the game's own loop.
    await this.WaitFrames(2);

    if (!await GameManager.instance.Load(mode, purpose, asset)) {
      throw new TestScenarioException($"{asset} did not load.");
    }

    await this.EndLoad();
  }

  /// <summary>
  /// A task's result, or the test's end when it takes over a minute of the capped frame rate.
  /// </summary>
  private async Task<T> Within<T>(Task<T> task, string failure) =>
    await Task.WhenAny(task, this.WaitFrames(600)) == task
      ? await task
      : throw new TestScenarioException(failure);
}
