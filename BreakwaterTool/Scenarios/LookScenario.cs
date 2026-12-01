using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BreakwaterTool.Breakwaters;
using BreakwaterTool.Styles;
using Colossal.Entities;
using Colossal.TestFramework;
using Colossal.UI.Binding;
using Game.Common;
using Game.Objects;
using Game.Prefabs;
using Game.Rendering;
using Game.SceneFlow;
using Game.Tools;
using Game.UI;
using JetBrains.Annotations;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;
using Transform = Game.Objects.Transform;

namespace BreakwaterTool.Scenarios;

/// <summary>
/// The look in a new city: what the asset menu does on a curated style and how it picks Custom's
/// stones, the look kept for the next session, the plants a breakwater clears and Revert puts back,
/// a slider on a slow breakwater, a switch of style, and a look past the stone limit.
/// The tests run in the order they are declared, each from the tool as the one before left it.
/// </summary>
[TestDescriptor($"{nameof(BreakwaterTool)}: Look", ScenarioRegistry.ScenarioCategory)]
[UsedImplicitly]
internal sealed class LookScenario : ModTestScenario {
  private const string ShownCategory = "toolbar.selectedAssetCategory";

  // Half the side of the square laid round a plant, in metres.
  private const float HalfSide = 10f;

  /// <summary>
  /// The game's toolbar bindings the Stones row reads and calls, and the clicks this scenario sends
  /// call.
  /// </summary>
  private static readonly string[] ToolbarBindings = [
    LookScenario.ShownCategory, "toolbar.selectAssetCategory", "toolbar.selectAsset"
  ];

  private BreakwaterToolSystem Tool => this.World.GetExistingSystemManaged<BreakwaterToolSystem>();

  private BreakwaterSystem Breakwaters => this.World.GetExistingSystemManaged<BreakwaterSystem>();

  protected override Task OnCleanup() {
    BreakwaterToolSystem.DebugHoldPointer(null);

    return base.OnCleanup();
  }

  [Test]
  [UsedImplicitly]
  private async Task Toolbar_BindsWhatTheStonesRowCalls() {
    await this.StartNewCity(ModTestScenario.Archipelago, "BreakwaterTool look");

    var bindings = LookScenario.Bindings();

    foreach (var path in LookScenario.ToolbarBindings) {
      this.Check(
        bindings.ContainsKey(path),
        $"The game binds {path}. If not: find what the asset menu binds now, and follow it in " +
        "the Stones row's add tile (breakwater-tool.ts) and in this scenario."
      );
    }

    await this.Finish();
  }

  [Test]
  [UsedImplicitly]
  private async Task AssetMenu_PicksStonesAndKeepsTheTool() {
    var toolSystem = this.World.GetExistingSystemManaged<ToolSystem>();
    // Other mods' tools may go ahead, as they do the same: a tool of the game's must not.
    var ahead = toolSystem.tools.Take(toolSystem.tools.IndexOf(this.Tool)).ToArray();

    this.Check(
      ahead.All(static tool => tool.GetType().Assembly != typeof(ToolSystem).Assembly),
      "The game offers a picked prefab to the tool ahead of its own tools; ahead of it: " +
      $"{string.Join(", ", ahead.Select(static tool => tool.GetType().FullName))}."
    );

    // The tool reads the look at its activation, and none is kept.
    BreakwaterToolSystem.DebugForgetLook();
    this.Tool.Toggle();
    await this.WaitFrames(5);

    var stones = this.Breakwaters.DefaultStones;
    var boulder = stones.FirstOrDefault();
    var category = this.CategoryOf(boulder);

    this.Check(
      this.Tool.IsActive &&
      category != Entity.Null &&
      this.Tool.Look == BreakwaterStyles.Default.Defaults,
      "With no look kept, the tool takes the default style as it comes: " +
      $"{BreakwaterToolSystem.DebugLook()}, its stones in {this.NameOf(category)}."
    );

    // A curated style names its own stones, so the tool takes no prefab the game offers: the
    // stones' category, opened, goes to the Object tool with its asset, as from any tool of the
    // game. Custom, below, keeps the tool through the same opening.
    await this.RunScript(LookScenario.SelectCategory(category));

    this.Check(
      !this.Tool.IsActive && toolSystem.activeTool is ObjectToolSystem,
      "On a curated style, opening the stones' category leaves for the object tool: " +
      $"{toolSystem.activeTool.toolID}. If not: read how the toolbar offers a category's asset " +
      "now (ToolbarUISystem.SelectAssetCategory), and follow it in " +
      "BreakwaterToolSystem.TrySetPrefab."
    );

    this.Tool.Toggle();
    await this.WaitFrames(5);

    // Custom opens on the stones of the style left.
    BreakwaterToolSystem.DebugSetStyle(CustomStyle.Id);

    this.Check(
      this.Tool.IsActive &&
      this.Tool.Look.Style is CustomStyle.Id &&
      this.Tool.Look.StonePrefabs.SequenceEqual(stones),
      $"Switched to Custom, the tool holds the default style's stones: {this.Chosen()}."
    );

    var told = new List<PrefabBase>();

    void Tell(PrefabBase prefab) => told.Add(prefab);

    toolSystem.EventPrefabChanged += Tell;

    // What the Stones row's add tile sends, the menu closed: the tool was entered by its key.
    // Sent twice, as from a tile clicked again while Find It hides the menu it opened.
    var changes = await this.RunScript(LookScenario.SelectAsset(boulder)) +
      await this.RunScript(LookScenario.SelectAsset(boulder));

    toolSystem.EventPrefabChanged -= Tell;

    this.Check(
      this.Shown() == category &&
      this.Tool.IsActive &&
      changes == 0 &&
      this.Tool.Look.StonePrefabs.SequenceEqual(stones),
      "The add tile opens the stones' category, the tool kept and the stones as they were: shown " +
      $"{this.NameOf(this.Shown())}, active {this.Tool.IsActive}, {changes} changes, stones " +
      $"{this.Chosen()}."
    );

    // Find It closes its panel on it, which uncovers the asset menu.
    this.Check(
      told.Count(prefab => prefab.name == this.NameOf(boulder)) == 2,
      "The tool says it took the add tile's stone at each offer, the stone it already shows too: " +
      $"told {string.Join(", ", told.Select(static prefab => prefab.name))}."
    );

    // The toolbar offers the category's remembered asset again, as a click on its tab does.
    changes = await this.RunScript(LookScenario.SelectCategory(category));

    this.Check(
      this.Tool.IsActive && changes == 0 && this.Tool.Look.StonePrefabs.SequenceEqual(stones),
      "Opening the category shown again adds nothing, the tool kept: active " +
      $"{this.Tool.IsActive}, {changes} changes, stones {this.Chosen()}."
    );

    var stone = this.Prefabs<ObjectData>()
      .FirstOrDefault(prefab =>
        this.CategoryOf(prefab) == category &&
        this.Breakwaters.CanLay(prefab) &&
        !stones.Contains(prefab)
      );

    changes = await this.RunScript(LookScenario.ToggleStone(stone));

    this.Check(
      this.Tool.IsActive && changes == 1 && this.Tool.Look.StonePrefabs.Contains(stone),
      $"A click on another stone of the category, {this.NameOf(stone)}, adds it, the tool kept: " +
      $"active {this.Tool.IsActive}, {changes} changes, stones {this.Chosen()}."
    );

    changes = await this.RunScript(LookScenario.ToggleStone(stone));

    this.Check(
      this.Tool.IsActive && changes == 1 && this.Tool.Look.StonePrefabs.SequenceEqual(stones),
      $"A second click on {this.NameOf(stone)} takes it out again: active {this.Tool.IsActive}, " +
      $"{changes} changes, stones {this.Chosen()}."
    );

    // The stones' category also holds buildings, which only their own tool takes.
    var building = this.Prefabs<BuildingData>()
      .FirstOrDefault(prefab => this.CategoryOf(prefab) == category);

    if (building != Entity.Null) {
      changes = await this.RunScript(LookScenario.ToggleStone(building));

      this.Check(
        !this.Tool.IsActive &&
        toolSystem.activeTool is ObjectToolSystem &&
        this.Tool.Look.StonePrefabs.SequenceEqual(stones),
        $"A click on a building of the category, {this.NameOf(building)}, leaves for its own " +
        $"tool, the stones as they were: {toolSystem.activeTool.toolID}, stones {this.Chosen()}."
      );

      this.Tool.Toggle();
      await this.WaitFrames(5);
    }

    // A category whose asset the tool cannot lay, a terraforming one, goes to its own tool.
    var terraform = this.Prefabs<TerraformingData>()
      .FirstOrDefault(prefab => this.CategoryOf(prefab) != Entity.Null);

    await this.RunScript(LookScenario.SelectAsset(boulder));
    await this.RunScript(LookScenario.SelectCategory(this.CategoryOf(terraform)));

    this.Check(
      !this.Tool.IsActive && toolSystem.activeTool is TerrainToolSystem,
      $"Opening the category of {this.NameOf(terraform)} leaves for the terrain tool: " +
      $"{toolSystem.activeTool.toolID}."
    );

    var thumbnail = this.World.GetExistingSystemManaged<PrefabSystem>()
      .TryGetPrefab<PrefabBase>(boulder, out var prefab)
      ? ImageSystem.GetThumbnail(prefab)
      : null;

    this.Check(
      !string.IsNullOrEmpty(thumbnail),
      $"The default style's stone has a thumbnail for the Stones row: {thumbnail}."
    );

    this.Tool.Toggle();
    await this.WaitFrames(5);

    // Entered by its key, the tool shows no category: an offer of a prop it can lay, as Find It's
    // reopening sends, keeps the tool and changes no stone, and any other goes to its own tool.
    var prop = this.Prefabs<ObjectData>()
      .FirstOrDefault(other =>
        this.Breakwaters.CanLay(other) && !this.IsOfMenu(this.CategoryOf(other), category)
      );

    var isKept = this.Offer(prop);

    await this.WaitFrames(5);

    this.Check(
      isKept && this.Tool.IsActive && this.Tool.Look.StonePrefabs.SequenceEqual(stones),
      $"A prop of another menu, {this.NameOf(prop)}, offered keeps the tool and the stones: " +
      $"active {this.Tool.IsActive}, stones {this.Chosen()}."
    );

    var tree = this.Prefabs<TreeData>().FirstOrDefault();
    var isLeft = this.Offer(tree);

    await this.WaitFrames(5);

    this.Check(
      isLeft && !this.Tool.IsActive && toolSystem.activeTool is ObjectToolSystem,
      $"A tree, {this.NameOf(tree)}, offered leaves for the object tool: " +
      $"{toolSystem.activeTool.toolID}."
    );

    toolSystem.activeTool = this.World.GetExistingSystemManaged<DefaultToolSystem>();
    await this.WaitFrames(5);

    await this.Finish();
  }

  [Test]
  [UsedImplicitly]
  private async Task Look_IsKeptForTheNextSession() {
    this.Tool.Toggle();
    await this.WaitFrames(5);

    this.Tool.SetControl(nameof(BreakwaterParameters.Tumble), 0.35f);

    var custom = this.Tool.Look;

    this.Check(
      this.Tool.IsActive &&
      this.Tool.Picked == Entity.Null &&
      custom.Parameters is { Tumble: 0.35f } &&
      custom.Style is CustomStyle.Id &&
      custom.StonePrefabs.SequenceEqual(this.Breakwaters.DefaultStones),
      "The tool, nothing picked, holds a Custom look of its own: " +
      $"{BreakwaterToolSystem.DebugLook()}."
    );

    await this.CheckKept(custom);

    // A curated style off its defaults is kept as its id and its control values.
    BreakwaterToolSystem.DebugSetStyle(RockArmour.Id);
    this.Tool.SetControl(RockArmour.Roughness, 0.5f);
    this.Tool.SetControl(RockArmour.Slope, 0.5f);

    var curated = this.Tool.Look;

    this.Check(
      curated ==
      BreakwaterStyles.Default.Defaults
        .With(RockArmour.Roughness, 0.5f)
        .With(RockArmour.Slope, 0.5f) with {
        Seed = custom.Seed
      },
      "Switched to a curated style, the tool holds its defaults but the controls set since: " +
      $"{BreakwaterToolSystem.DebugLook()}."
    );

    await this.CheckKept(curated);

    await this.Finish();
  }

  [Test]
  [UsedImplicitly]
  private async Task ClearVegetation_RevertPutsBackThePlants() {
    var camera = this.World.GetExistingSystemManaged<CameraUpdateSystem>().activeCameraController;
    var entry = ((float3) camera.pivot).xz;

    // The free plant nearest to the city's entry on dry ground, which a new city has nothing on.
    var middle = this.Plants()
      .Select(static plant => plant.Transform.m_Position.xz)
      .Where(at => Album.SeaDepth(this.World, at) <= 0f)
      .OrderBy(at => math.distance(at, entry))
      .FirstOrDefault();

    var before = this.PlantsAround(middle);

    var outcome = BreakwaterApi.Create(
      [
        middle + new float2(-LookScenario.HalfSide, -LookScenario.HalfSide),
        middle + new float2(LookScenario.HalfSide, -LookScenario.HalfSide),
        middle + new float2(LookScenario.HalfSide, LookScenario.HalfSide),
        middle + new float2(-LookScenario.HalfSide, LookScenario.HalfSide)
      ],
      this.Tool.Look
    );

    await this.WaitFrames(5);

    this.Check(
      outcome.WhyNothing is null && before.Length > 0,
      $"A breakwater is laid round {before.Length} plants at ({middle.x:F0}, {middle.y:F0}): " +
      $"{outcome.WhyNothing ?? "laid"}."
    );

    BreakwaterToolSystem.DebugPick(outcome.Breakwater);
    this.Tool.ClearPickedVegetation();
    await this.WaitFrames(5);

    var left = this.PlantsAround(middle).Length;

    this.Check(left == 0, $"Clear vegetation removes the plants inside: {left} left.");

    BreakwaterToolSystem.DebugRevert();
    await this.WaitFrames(5);

    var after = this.PlantsAround(middle);
    var same = before.Count(after.Contains);

    this.Check(
      after.Length == before.Length && same == before.Length,
      "Revert puts back the plants, each with its prefab, place, growth and seed: " +
      $"{after.Length} of {before.Length} back, {same} the same."
    );

    await this.Finish();
  }

  [Test]
  [UsedImplicitly]
  private async Task Slider_OnASlowBreakwater_LaysOnceLetGo() {
    var record = this.Tool.Picked;
    var laid = this.Roughness(record);

    // As slow as a breakwater of thousands of stones, under a drag held still.
    BreakwaterToolSystem.DebugLayoutCost(record, 500.0);
    BreakwaterToolSystem.DebugHoldPointer(true);
    this.Tool.SetControl(RockArmour.Roughness, 0.25f);
    await this.WaitFrames(1);

    var shown = this.Tool.Look.Controls[RockArmour.Roughness];
    var moved = this.Roughness(record);

    this.Check(
      shown is 0.25f && moved == laid,
      $"A slider's value shows at once, {shown}, and the breakwater keeps {moved}."
    );

    await this.WaitSeconds(1f);

    var held = this.Roughness(record);

    this.Check(held == laid, $"Held still past the rest, the breakwater keeps {held}.");

    BreakwaterToolSystem.DebugHoldPointer(false);
    await this.WaitFrames(5);

    var rested = this.Roughness(record);

    BreakwaterToolSystem.DebugHoldPointer(null);
    this.Check(rested is 0.25f, $"Let go, the breakwater is laid with {rested}.");

    // A release, then the tool left inside the wait.
    this.Tool.SetControl(RockArmour.Roughness, 0.75f);
    this.Tool.Toggle();
    await this.WaitFrames(5);

    var left = this.Roughness(record);

    this.Check(
      !this.Tool.IsActive && left is 0.75f,
      $"Leaving the tool inside the wait lays the value: {left}."
    );

    await this.Finish();
  }

  /// <summary>
  /// The button a slider's wait reads, pressed and released where a click does nothing: the tool
  /// left, the pointer on the screen's top edge.
  /// </summary>
  [Test]
  [UsedImplicitly]
  private async Task HeldPointer_IsTheMousesPrimaryButton() {
    using var input = new NativeInput();

    input.MovePointer(new Vector2(Screen.width / 2f, Screen.height - 1f));
    await this.WaitFrames(3);
    input.SetButton(MouseButton.Left, true);
    await this.WaitFrames(3);

    var pressed = BreakwaterToolSystem.DebugIsPointerHeld();

    input.SetButton(MouseButton.Left, false);
    await this.WaitFrames(3);

    var released = BreakwaterToolSystem.DebugIsPointerHeld();

    this.Check(
      pressed && !released,
      $"A slider's wait reads the mouse's primary button: held {pressed} once pressed, " +
      $"{released} once released. If not: find how the input system tells that button now, and " +
      "read it in BreakwaterToolSystem.IsPointerHeld."
    );

    await this.Finish();
  }

  /// <summary>
  /// A picked breakwater switched to Custom keeps every stone where it is; switched to a curated
  /// style it takes that style's defaults and is laid again; and Revert brings back the look and
  /// the stones it had when picked.
  /// </summary>
  [Test]
  [UsedImplicitly]
  private async Task Style_SwitchesAndRevertBringsTheBreakwaterBack() {
    var record = BreakwaterApi.List()[0];

    this.Tool.Toggle();
    await this.WaitFrames(5);
    BreakwaterToolSystem.DebugPick(record);
    await this.WaitFrames(5);

    var picked = BreakwaterApi.Read(record);
    var stones = this.Breakwaters.DefaultStones;

    BreakwaterToolSystem.DebugSetStyle(CustomStyle.Id);
    await this.WaitFrames(5);

    var pinned = BreakwaterApi.Read(record);

    this.Check(
      picked is { Look.Style: RockArmour.Id, Stones.Length: > 0 } &&
      pinned is { Look.Style: CustomStyle.Id } &&
      pinned.Look.StonePrefabs.SequenceEqual(stones) &&
      pinned.Stones.SequenceEqual(picked.Stones) &&
      this.Tool.Look == pinned.Look &&
      this.Tool.CanRevert,
      "Switched to Custom, the picked breakwater keeps its stones as they are and takes its " +
      $"style's own: {pinned?.Stones.Length} of {picked?.Stones.Length} stones, " +
      $"{BreakwaterToolSystem.DebugLook()}."
    );

    BreakwaterToolSystem.DebugSetStyle(RockArmour.Id);
    await this.WaitFrames(5);

    var curated = BreakwaterApi.Read(record);

    var defaults = BreakwaterStyles.Default.Defaults with {
      Seed = picked?.Look.Seed ?? 0
    };

    this.Check(
      curated?.Look == defaults &&
      curated.Stones.Length > 0 &&
      !curated.Stones.Intersect(picked?.Stones ?? []).Any(),
      "Switched to a curated style, it takes the style's defaults and is laid again: " +
      $"{BreakwaterToolSystem.DebugLook()}, {curated?.Stones.Length} stones."
    );

    BreakwaterToolSystem.DebugRevert();
    await this.WaitFrames(5);

    var reverted = BreakwaterApi.Read(record);

    this.Check(
      reverted?.Look == picked?.Look &&
      reverted?.Stones.Length == picked?.Stones.Length &&
      !this.Tool.CanRevert,
      "Reverted, it has the look and the stones it had when picked: " +
      $"{BreakwaterToolSystem.DebugLook()}, {reverted?.Stones.Length} stones."
    );

    await this.Finish();
  }

  /// <summary>
  /// Find It's contract: a select on a curated style, which a Ctrl-click in Find It sends, and its
  /// Shift-click, which deselects the stones outside its range, then selects the range; each change
  /// of the stones raises the event Find It reads them again on.
  /// </summary>
  [Test]
  [UsedImplicitly]
  private async Task FindIt_RangeSelect_SetsTheStonesInOneLay() {
    var prefabSystem = this.World.GetExistingSystemManaged<PrefabSystem>();
    var record = BreakwaterApi.List()[0];
    var stones = this.Breakwaters.DefaultStones;
    var raised = 0;

    void Count() => raised++;

    this.Tool.SelectedPrefabsChanged += Count;

    BreakwaterToolSystem.DebugPick(record);
    await this.WaitFrames(5);

    var styled = this.Tool.Look;

    raised = 0;
    this.Tool.SelectPrefab(prefabSystem.GetPrefab<PrefabBase>(stones[0]));
    await this.WaitFrames(5);

    this.Check(
      styled.Style is RockArmour.Id &&
      this.Tool.Look == styled &&
      !this.Tool.GetSelectedPrefabs().Any() &&
      this.Tool.Refusal?.id == "BreakwaterTool.Tool.REFUSED[StyleStones]" &&
      raised == 0,
      "On a curated style, a select from Find It changes nothing and says why, and Find It reads " +
      $"no prefab as selected: {BreakwaterToolSystem.DebugLook()}, refusal " +
      $"{this.Tool.Refusal?.id}, raised {raised}."
    );

    BreakwaterToolSystem.DebugSetStyle(CustomStyle.Id);
    await this.WaitFrames(5);

    this.Check(
      raised == 1 && this.Tool.GetSelectedPrefabs().Count() == this.Tool.Look.StonePrefabs.Count,
      $"Switched to Custom, Find It is told of the stones it can now read: raised {raised}."
    );

    var chosen = this.Tool.Look.StonePrefabs.ToArray();
    var category = this.CategoryOf(chosen[0]);
    var range = this.Prefabs<ObjectData>()
      .Where(prefab =>
        this.CategoryOf(prefab) == category &&
        this.Breakwaters.CanLay(prefab) &&
        !chosen.Contains(prefab)
      )
      .Take(2)
      .ToArray();

    var revision = this.Breakwaters.Revision;

    raised = 0;

    foreach (var stone in chosen) {
      this.Tool.DeselectPrefab(prefabSystem.GetPrefab<PrefabBase>(stone));
    }

    foreach (var stone in range) {
      this.Tool.SelectPrefab(prefabSystem.GetPrefab<PrefabBase>(stone));
    }

    await this.WaitFrames(5);

    var laid = BreakwaterApi.Read(record)?.Look.StonePrefabs ?? [];
    var lays = this.Breakwaters.Revision - revision;

    this.Check(
      range.Length == 2 &&
      this.Tool.Look.StonePrefabs.SequenceEqual(range) &&
      laid.SequenceEqual(range) &&
      lays <= 2 &&
      raised == chosen.Length + range.Length,
      $"A range selected in Find It sets the stones to it in one lay, each change told: stones " +
      $"{this.Chosen()}, {laid.Count} laid, revision +{lays}, raised {raised}."
    );

    this.Tool.SelectedPrefabsChanged -= Count;

    this.Tool.Toggle();
    await this.WaitFrames(5);
    this.Tool.Toggle();
    await this.WaitFrames(5);
    BreakwaterToolSystem.DebugSetStyle(RockArmour.Id);
    await this.WaitFrames(5);
    this.Tool.SelectPrefab(prefabSystem.GetPrefab<PrefabBase>(stones[0]));
    await this.WaitFrames(5);

    var refusal = this.Tool.Refusal?.id;

    BreakwaterToolSystem.DebugSetStyle(CustomStyle.Id);
    await this.WaitFrames(5);

    this.Check(
      this.Tool.Picked == Entity.Null &&
      refusal == "BreakwaterTool.Tool.REFUSED[StyleStones]" &&
      this.Tool.Look.Style is CustomStyle.Id &&
      this.Tool.Refusal is null,
      "With nothing picked, the switch to Custom a refusal asks for clears it: refusal " +
      $"{refusal}, then {this.Tool.Refusal?.id}, {BreakwaterToolSystem.DebugLook()}."
    );

    await this.Finish();
  }

  /// <summary>
  /// The last stone taken out of a picked breakwater, which keeps its outline, and an outline laid
  /// with no stone.
  /// </summary>
  [Test]
  [UsedImplicitly]
  private async Task Stones_TheLastOneOut_LeavesABreakwaterWithNone() {
    var record = BreakwaterApi.List()[0];

    // Picked afresh, so that Revert goes back to the stones the test before left it.
    this.Tool.Toggle();
    await this.WaitFrames(5);
    this.Tool.Toggle();
    await this.WaitFrames(5);
    BreakwaterToolSystem.DebugPick(record);
    await this.WaitFrames(5);

    var picked = BreakwaterApi.Read(record);

    foreach (var stone in this.Tool.Look.StonePrefabs.ToArray()) {
      BreakwaterToolSystem.DebugRemoveStone(stone);
    }

    await this.WaitFrames(5);

    var emptied = BreakwaterApi.Read(record);

    this.Check(
      picked is { Look.Style: CustomStyle.Id, Stones.Length: > 0 } &&
      emptied is { Look.StonePrefabs.Count: 0, Stones.Length: 0 } &&
      emptied.Polygon.SequenceEqual(picked.Polygon) &&
      this.Tool.Picked == record &&
      this.Tool.Refusal is null,
      "Its last stone out, the picked breakwater keeps its outline and lays none: " +
      $"{emptied?.Stones.Length} stones, {BreakwaterToolSystem.DebugLook()}, refusal " +
      $"{this.Tool.Refusal?.id}."
    );

    BreakwaterToolSystem.DebugRevert();
    await this.WaitFrames(5);

    var reverted = BreakwaterApi.Read(record);

    this.Check(
      reverted?.Look == picked?.Look && reverted?.Stones.Length == picked?.Stones.Length,
      $"Reverted, its stones are back: {reverted?.Stones.Length} of {picked?.Stones.Length}."
    );

    // Off and on again, nothing picked, the look is the next breakwater's.
    this.Tool.Toggle();
    await this.WaitFrames(5);
    this.Tool.Toggle();
    await this.WaitFrames(5);
    BreakwaterToolSystem.DebugSetStyle(CustomStyle.Id);

    foreach (var stone in this.Tool.Look.StonePrefabs.ToArray()) {
      BreakwaterToolSystem.DebugRemoveStone(stone);
    }

    await this.WaitFrames(5);

    var outline = picked?.Polygon.Select(static point => point + new float2(0f, 200f)).ToArray();
    var outcome = BreakwaterApi.Create(outline ?? [], this.Tool.Look);

    await this.WaitFrames(5);

    this.Check(
      this.Tool.Picked == Entity.Null &&
      outcome.WhyNothing is null &&
      BreakwaterApi.Read(outcome.Breakwater) is { Stones.Length: 0, Look.Style: CustomStyle.Id },
      "An outline laid with no stone chosen is a breakwater with none: " +
      $"{outcome.WhyNothing ?? "laid"}, {BreakwaterToolSystem.DebugLook()}."
    );

    await this.Finish();
  }

  /// <summary>
  /// A look that passes the stone limit on the picked breakwater, kept with no stone and said in
  /// the panel, said again at the next pick, and the stones back once the look comes under it.
  /// </summary>
  [Test]
  [UsedImplicitly]
  private async Task Look_OverTheLimit_IsKeptAndLaysNoStone() {
    const string density = nameof(BreakwaterParameters.Density);

    // A square of 80 m beside the first breakwater, which the densest look passes the limit on.
    var first = BreakwaterApi.Read(BreakwaterApi.List()[0]);
    var corner = first?.Polygon[0] ?? float2.zero;

    float2[] square = [
      corner + new float2(150f, 0f), corner + new float2(230f, 0f),
      corner + new float2(230f, 80f), corner + new float2(150f, 80f)
    ];

    var record = BreakwaterApi.Create(square, first?.Look ?? this.Tool.Look).Breakwater;

    this.Tool.Toggle();
    await this.WaitFrames(5);
    this.Tool.Toggle();
    await this.WaitFrames(5);
    BreakwaterToolSystem.DebugPick(record);
    await this.WaitFrames(5);

    var picked = BreakwaterApi.Read(record);

    // Laid as the slider moves, as a quick breakwater is.
    BreakwaterToolSystem.DebugLayoutCost(record, 0);
    BreakwaterToolSystem.DebugSetControl(density, 100f);
    await this.WaitFrames(5);

    var kept = BreakwaterApi.Read(record);

    this.Check(
      picked is { Stones.Length: > 0 } &&
      kept is { Stones.Length: 0 } &&
      kept.Look.Controls[density] > picked.Look.Controls[density] &&
      this.Tool.NothingLaid?.id == "BreakwaterTool.Tool.OVER_LIMIT" &&
      this.Tool.Refusal is null &&
      this.Tool.Picked == record,
      "Past the stone limit, the picked breakwater keeps its look and lays no stone, the panel " +
      $"saying why: {kept?.Stones.Length} stones, {BreakwaterToolSystem.DebugLook()}, nothing " +
      $"laid {this.Tool.NothingLaid?.id}, refusal {this.Tool.Refusal?.id}."
    );

    this.Tool.Toggle();
    await this.WaitFrames(5);
    this.Tool.Toggle();
    await this.WaitFrames(5);
    BreakwaterToolSystem.DebugPick(record);
    await this.WaitFrames(5);

    this.Check(
      this.Tool.NothingLaid is not null,
      "Picked again, the panel says why it holds no stone, read from its look and outline."
    );

    BreakwaterToolSystem.DebugSetControl(density, picked?.Look.Controls[density] ?? 1f);
    await this.WaitFrames(5);

    this.Check(
      BreakwaterApi.Read(record)?.Stones.Length == picked?.Stones.Length &&
      this.Tool.NothingLaid is null,
      "Back under the limit, its stones are laid again: " +
      $"{BreakwaterApi.Read(record)?.Stones.Length} of {picked?.Stones.Length}, nothing laid " +
      $"{this.Tool.NothingLaid?.id}."
    );

    var refused = BreakwaterApi.Edit(record, look: kept?.Look);

    await this.WaitFrames(5);

    var after = BreakwaterApi.Read(record);

    this.Check(
      refused is not null &&
      after?.Stones.Length == picked?.Stones.Length &&
      after?.Look.Controls[density] == picked?.Look.Controls[density],
      "Past the stone limit, an edit through the API changes nothing and says why: " +
      $"{refused ?? "laid"}, {after?.Stones.Length} of {picked?.Stones.Length} stones."
    );

    // The vanilla bulldozer deletes a stone with its link: the first breakwater, under the limit,
    // holds no stone once its own are deleted so.
    var under = BreakwaterApi.List()[0];

    foreach (var stone in BreakwaterApi.Read(under)?.Stones ?? []) {
      this.World.EntityManager.AddComponent<Deleted>(stone);
    }

    this.Tool.Toggle();
    await this.WaitFrames(5);
    this.Tool.Toggle();
    await this.WaitFrames(5);
    BreakwaterToolSystem.DebugPick(under);
    await this.WaitFrames(5);

    this.Check(
      BreakwaterApi.Read(under) is { Stones.Length: 0 } && this.Tool.NothingLaid is null,
      "Under the limit with its stones deleted by another tool, a pick says nothing of the " +
      $"limit: {BreakwaterApi.Read(under)?.Stones.Length} stones, nothing laid " +
      $"{this.Tool.NothingLaid?.id}."
    );

    BreakwaterApi.FitToTerrain(under);
    await this.WaitFrames(5);

    await this.Finish();
  }

  /// <summary>
  /// Small stones beside large ones on a picked breakwater the small ones alone pass the stone
  /// limit on: the large ones are laid, the small ones' tile says why they are not, and the small
  /// ones alone lay nothing.
  /// </summary>
  [Test]
  [UsedImplicitly]
  private async Task Stones_PastTheLimit_TheLargerPropIsLaid() {
    var boulders = BreakwaterSystem.DebugPrefabs("BoulderRandom01")[0];
    var rocks = BreakwaterSystem.DebugPrefabs("RockRandom01")[0];

    // A square of 120 m clear of the other tests' breakwaters, which Rock Random's 30 small rocks
    // alone pass the limit on, where Boulder Random's 8 boulders do not.
    var first = BreakwaterApi.Read(BreakwaterApi.List()[0]);
    var corner = (first?.Polygon[0] ?? float2.zero) + new float2(260f, 0f);

    float2[] square = [
      corner, corner + new float2(120f, 0f), corner + new float2(120f, 120f),
      corner + new float2(0f, 120f)
    ];

    var record = BreakwaterApi.Create(square, BreakwaterLook.Custom([boulders])).Breakwater;

    this.Tool.Toggle();
    await this.WaitFrames(5);
    this.Tool.Toggle();
    await this.WaitFrames(5);
    BreakwaterToolSystem.DebugPick(record);
    BreakwaterToolSystem.DebugLayoutCost(record, 0);
    await this.WaitFrames(5);

    var alone = BreakwaterApi.Read(record)?.Stones.Length;

    BreakwaterToolSystem.DebugToggleStone(rocks);
    await this.WaitFrames(5);

    var both = BreakwaterApi.Read(record)?.Stones.Length;
    var tiles = this.Tool.JudgeStones();

    this.Check(
      alone > 0 &&
      both == alone &&
      this.Tool.NothingLaid is null &&
      tiles is [{ Laid: > 0, LeftOut: StoneLeftOut.None }, { Laid: 0, LeftOut: StoneLeftOut.Limit }],
      "Rocks beside the boulders, the boulders alone are laid and the rocks' tile says the limit " +
      $"left them out: {both} stones of {alone}, tiles " +
      $"{string.Join(", ", tiles.Select(static tile => $"{tile.Name} {tile.Laid} {tile.LeftOut}"))}," +
      $" {BreakwaterSystem.DebugLastLayout()}."
    );

    BreakwaterToolSystem.DebugRemoveStone(boulders);
    await this.WaitFrames(5);

    this.Check(
      BreakwaterApi.Read(record) is { Stones.Length: 0 } && this.Tool.NothingLaid is not null,
      "The rocks alone lay nothing, the panel saying why: " +
      $"{BreakwaterApi.Read(record)?.Stones.Length} stones, nothing laid " +
      $"{this.Tool.NothingLaid?.id}."
    );

    BreakwaterToolSystem.DebugToggleStone(boulders);
    BreakwaterToolSystem.DebugRemoveStone(rocks);
    await this.WaitFrames(5);

    this.Check(
      BreakwaterApi.Read(record)?.Stones.Length == alone && this.Tool.NothingLaid is null,
      $"The boulders alone again, as many are laid: {BreakwaterApi.Read(record)?.Stones.Length}."
    );

    await this.Finish();
  }

  /// <summary>
  /// Leaves the tool, checks the settings keep its look, then starts as a new session does and
  /// checks the tool reads that look back.
  /// </summary>
  private async Task CheckKept(BreakwaterLook look) {
    this.Tool.Toggle();
    await this.WaitFrames(5);

    var kept = LookText.Read(Mod.Settings.LastLook);

    this.Check(
      !this.Tool.IsActive &&
      kept?.Look.Style == look.Style &&
      kept.Value.Stones.Length == look.StonePrefabs.Count,
      $"Leaving the tool keeps its look in the settings: {Mod.Settings.LastLook}."
    );

    // The tool reads the look kept at its first activation.
    BreakwaterToolSystem.DebugForgetLook();
    this.Tool.Toggle();
    await this.WaitFrames(5);

    this.Check(
      this.Tool.Look == look,
      $"The next session's tool reads that look back: {BreakwaterToolSystem.DebugLook()}."
    );
  }

  /// <summary>
  /// The value a breakwater's record holds of the default style's roughness.
  /// </summary>
  private float? Roughness(Entity record) =>
    BreakwaterApi.Read(record)?.Look.Controls.TryGetValue(RockArmour.Roughness, out var value)
      is true
      ? value
      : null;

  /// <summary>
  /// The stones the tool's look holds, by prefab name.
  /// </summary>
  private string Chosen() =>
    string.Join(
      ", ",
      this.Tool.Look.StonePrefabs.Select(this.NameOf)
    );

  /// <summary>
  /// Every binding the game's UI holds, by path, through the composites systems nest.
  /// </summary>
  private static Dictionary<string, BindingBase> Bindings() {
    var bindings = new Dictionary<string, BindingBase>();

    Collect(GameManager.instance.userInterface.bindings);

    return bindings;

    void Collect(IBindingRegistry registry) {
      if (registry is not CompositeBinding composite) {
        return;
      }

      foreach (var binding in composite.bindings) {
        if (binding is BindingBase named) {
          bindings[named.path] = named;
        }

        if (binding is IBindingRegistry nested) {
          Collect(nested);
        }
      }
    }
  }

  private static string SelectCategory(Entity category) =>
    $"engine.trigger('toolbar.selectAssetCategory', {LookScenario.Js(category)});";

  private static string SelectAsset(Entity prefab) =>
    $"engine.trigger('toolbar.selectAsset', {LookScenario.Js(prefab)}, true);";

  /// <summary>
  /// A click on an asset of the asset menu while the tool picks stones, which the UI sends to the
  /// tool and to the toolbar (breakwater-tool.ts, toggleStone).
  /// </summary>
  private static string ToggleStone(Entity prefab) =>
    $"engine.trigger('breakwaterTool.tool.toggleStone', {LookScenario.Js(prefab)}); " +
    LookScenario.SelectAsset(prefab);

  /// <summary>
  /// Offers a prefab to the tools as the game's lists and Find It do: whether a tool took it.
  /// </summary>
  private bool Offer(Entity prefab) =>
    this.World.GetExistingSystemManaged<PrefabSystem>()
      .TryGetPrefab<PrefabBase>(prefab, out var offered) &&
    this.World.GetExistingSystemManaged<ToolSystem>().ActivatePrefabTool(offered);

  /// <summary>
  /// An entity as the UI sends it.
  /// </summary>
  private static string Js(Entity entity) =>
    $"{{ index: {entity.Index}, version: {entity.Version} }}";

  /// <summary>
  /// Waits for a span of real time, which a wait in frames cannot promise.
  /// </summary>
  private async Task WaitSeconds(float seconds) {
    var end = Time.realtimeSinceStartup + seconds;

    while (Time.realtimeSinceStartup < end) {
      await this.WaitFrames(1);
    }
  }

  /// <summary>
  /// Runs a script in the game's UI, as a click there does, and returns how many times the look
  /// changed meanwhile.
  /// </summary>
  private async Task<uint> RunScript(string script) {
    var revision = this.Tool.LookRevision;

    GameManager.instance.userInterface.view.View.ExecuteScript(script);
    await this.WaitFrames(5);

    return this.Tool.LookRevision - revision;
  }

  /// <summary>
  /// The asset menu category the toolbar shows, as the Stones row reads it.
  /// </summary>
  private Entity Shown() =>
    LookScenario.Bindings().GetValueOrDefault(LookScenario.ShownCategory)
      is ValueBinding<Entity> shown
      ? shown.value
      : Entity.Null;

  /// <summary>
  /// The prefabs of the asset menu that hold a component.
  /// </summary>
  private Entity[] Prefabs<T>() where T : unmanaged, IComponentData {
    using var query = this.World.EntityManager.CreateEntityQuery(
      ComponentType.ReadOnly<UIObjectData>(),
      ComponentType.ReadOnly<T>()
    );

    using var prefabs = query.ToEntityArray(Allocator.Temp);

    return prefabs.ToArray();
  }

  private Entity CategoryOf(Entity prefab) =>
    this.World.EntityManager.TryGetComponent<UIObjectData>(prefab, out var item)
      ? item.m_Group
      : Entity.Null;

  private bool IsOfMenu(Entity category, Entity other) =>
    this.World.EntityManager.TryGetComponent<UIAssetCategoryData>(category, out var data) &&
    this.World.EntityManager.TryGetComponent<UIAssetCategoryData>(other, out var otherData) &&
    data.m_Menu != Entity.Null &&
    data.m_Menu == otherData.m_Menu;

  private string NameOf(Entity prefab) =>
    this.World.GetExistingSystemManaged<PrefabSystem>()
      .TryGetPrefab<PrefabBase>(prefab, out var named)
      ? named.name
      : prefab.ToString();

  /// <summary>
  /// The plants of the map that belong to no building or road, as the breakwater clears them.
  /// </summary>
  private PlantState[] Plants() {
    var manager = this.World.EntityManager;

    using var query = manager.CreateEntityQuery(
      ComponentType.ReadOnly<Plant>(),
      ComponentType.ReadOnly<Transform>(),
      ComponentType.Exclude<Owner>(),
      ComponentType.Exclude<Deleted>(),
      ComponentType.Exclude<Temp>()
    );

    using var plants = query.ToEntityArray(Allocator.Temp);

    return [
      .. plants.ToArray()
        .Select(plant => new PlantState(
            manager.GetComponentData<PrefabRef>(plant).m_Prefab,
            manager.GetComponentData<Transform>(plant),
            manager.TryGetComponent<PseudoRandomSeed>(plant, out var seed)
              ? seed.m_Seed
              : (ushort) 0,
            manager.TryGetComponent<Tree>(plant, out var tree) ? tree : null,
            manager.HasComponent<Native>(plant)
          )
        )
    ];
  }

  /// <summary>
  /// The free plants inside the square laid round a point.
  /// </summary>
  private PlantState[] PlantsAround(float2 middle) => [
    .. this.Plants()
      .Where(plant =>
        math.all(math.abs(plant.Transform.m_Position.xz - middle) < LookScenario.HalfSide)
      )
  ];
}
