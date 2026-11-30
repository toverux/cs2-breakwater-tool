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
/// The look in a new city: what the asset menu does on a curated style and its ways into Custom's
/// stones, the look kept for the next session, the plants a breakwater clears and Revert puts back,
/// a slider on a slow breakwater, and a switch of style.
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

  // The player's look, put back at the end: the scenario starts from none.
  private string userLook = "";

  private BreakwaterToolSystem Tool => this.World.GetExistingSystemManaged<BreakwaterToolSystem>();

  private BreakwaterSystem Breakwaters => this.World.GetExistingSystemManaged<BreakwaterSystem>();

  protected override Task OnPrepare() {
    this.userLook = Mod.Settings.LastLook;
    Mod.Settings.LastLook = "";

    return Task.CompletedTask;
  }

  protected override Task OnCleanup() {
    // Forgotten first, so that leaving the tool on the way out keeps none of the scenario's look.
    BreakwaterToolSystem.DebugForgetLook();
    BreakwaterToolSystem.DebugHoldPointer(null);
    Mod.Settings.LastLook = this.userLook;
    Mod.Settings.ApplyAndSave();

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
  private async Task AssetMenu_AddsStonesAndKeepsTheTool() {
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

    // What the Stones row's add tile sends.
    var changes = await this.RunScript(
      "engine.trigger('breakwaterTool.tool.expectOffer'); " +
      $"engine.trigger('toolbar.selectAssetCategory', {LookScenario.Js(category)});"
    );

    this.Check(
      this.Shown() == category &&
      this.Tool.IsActive &&
      changes == 0 &&
      this.Tool.Look.StonePrefabs.SequenceEqual(stones),
      "The add tile opens the stones' category, the tool kept and the stones as they were: shown " +
      $"{this.NameOf(this.Shown())}, active {this.Tool.IsActive}, {changes} changes, stones " +
      $"{this.Chosen()}."
    );

    var stone = this.Prefabs<ObjectData>()
      .FirstOrDefault(prefab =>
        this.CategoryOf(prefab) == category &&
        this.Breakwaters.CanLay(prefab) &&
        !stones.Contains(prefab)
      );

    changes = await this.RunScript(LookScenario.SelectAsset(stone));

    this.Check(
      this.Tool.IsActive && changes == 1 && this.Tool.Look.StonePrefabs.Contains(stone),
      $"A click on another stone of the category, {this.NameOf(stone)}, adds it, the tool kept: " +
      $"active {this.Tool.IsActive}, {changes} changes, " +
      $"stones {this.Chosen()}."
    );

    await this.CheckRefusal();

    // A terraforming prefab is no object, which only its own tool takes.
    var terraform = this.Prefabs<TerraformingData>()
      .FirstOrDefault(prefab => this.CategoryOf(prefab) != Entity.Null);

    await this.RunScript(LookScenario.SelectCategory(this.CategoryOf(terraform)));
    await this.RunScript(LookScenario.SelectAsset(terraform));

    this.Check(
      !this.Tool.IsActive && toolSystem.activeTool is TerrainToolSystem,
      $"A click on a terraforming prefab, {this.NameOf(terraform)}, leaves for the terrain tool: " +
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

    // An object the tool could lay, from another menu, as Find It offers one on a plain click.
    var prop = this.Prefabs<ObjectData>()
      .FirstOrDefault(other =>
        this.Breakwaters.CanLay(other) && !this.IsOfMenu(this.CategoryOf(other), category)
      );

    this.Tool.Toggle();
    await this.WaitFrames(5);

    // Entered by its key, the tool shows no category: a stone not among the stones goes to its own
    // tool, and the one Find It offers again as it reopens, its active prefab, which it keeps among
    // the stones, keeps the tool.
    var unchosen = this.Prefabs<ObjectData>()
      .FirstOrDefault(prefab =>
        this.CategoryOf(prefab) == category &&
        this.Breakwaters.CanLay(prefab) &&
        !this.Tool.Look.StonePrefabs.Contains(prefab)
      );

    var isLeft = this.Offer(unchosen);

    await this.WaitFrames(5);

    this.Check(
      isLeft && !this.Tool.IsActive && toolSystem.activeTool is ObjectToolSystem,
      $"A stone not chosen, {this.NameOf(unchosen)}, offered with no category shown leaves for " +
      $"the object tool: {toolSystem.activeTool.toolID}."
    );

    this.Tool.Toggle();
    await this.WaitFrames(5);

    var chosen = this.Tool.Look.StonePrefabs.ToArray();
    var isKept = this.Offer(stone);

    await this.WaitFrames(5);

    this.Check(
      isKept &&
      this.Tool.IsActive &&
      this.Tool.Look.StonePrefabs.SequenceEqual(chosen) &&
      this.Shown() == category,
      $"A stone already chosen, {this.NameOf(stone)}, offered with no category shown keeps the " +
      $"tool and the stones, and the toolbar shows its category: active {this.Tool.IsActive}, " +
      $"{toolSystem.activeTool.toolID}, stones {this.Chosen()}, shown " +
      $"{this.NameOf(this.Shown())}."
    );

    // Among the stones too, which keeps the tool only while no category is shown.
    BreakwaterToolSystem.DebugAddStone(prop);

    var isActivated = this.Offer(prop);

    await this.WaitFrames(5);

    this.Check(
      isActivated && !this.Tool.IsActive && toolSystem.activeTool is ObjectToolSystem,
      $"An object of another menu, {this.NameOf(prop)}, leaves for the object tool though the " +
      $"tool could lay it and holds it among the stones: {toolSystem.activeTool.toolID}."
    );

    BreakwaterToolSystem.DebugRemoveStone(prop);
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
      custom.StonePrefabs.Count == 2,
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
  /// Find It's Shift-click, which deselects the stones outside its range, then selects the range;
  /// and its Ctrl-click on a curated style, which changes nothing.
  /// </summary>
  [Test]
  [UsedImplicitly]
  private async Task FindIt_RangeSelect_SetsTheStonesInOneLay() {
    var prefabSystem = this.World.GetExistingSystemManaged<PrefabSystem>();
    var record = BreakwaterApi.List()[0];
    var stones = this.Breakwaters.DefaultStones;

    BreakwaterToolSystem.DebugPick(record);
    await this.WaitFrames(5);

    var styled = this.Tool.Look;

    this.Tool.SelectPrefab(prefabSystem.GetPrefab<PrefabBase>(stones[0]));
    await this.WaitFrames(5);

    this.Check(
      styled.Style is RockArmour.Id &&
      this.Tool.Look == styled &&
      !this.Tool.GetSelectedPrefabs().Any() &&
      this.Tool.Refusal?.id == "BreakwaterTool.Tool.REFUSED[StyleStones]",
      "On a curated style, a select from Find It changes nothing and says why, and Find It reads " +
      $"no prefab as selected: {BreakwaterToolSystem.DebugLook()}, refusal {this.Tool.Refusal?.id}."
    );

    BreakwaterToolSystem.DebugSetStyle(CustomStyle.Id);
    await this.WaitFrames(5);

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
      lays <= 2,
      $"A range selected in Find It sets the stones to it in one lay: stones " +
      $"{this.Chosen()}, {laid.Count} laid, revision +{lays}."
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
  /// Opens a category of the stones' menu holding no stone, and clicks an object of it: the tool
  /// refuses the object, and stays.
  /// </summary>
  private async Task CheckRefusal() {
    var stones = this.Shown();
    var choice = this.Tool.Look.StonePrefabs.ToArray();

    var tree = this.Prefabs<TreeData>()
      .FirstOrDefault(prefab =>
        this.IsOfMenu(this.CategoryOf(prefab), stones) && !this.Breakwaters.CanLay(prefab)
      );

    var trees = this.CategoryOf(tree);
    var changes = await this.RunScript(LookScenario.SelectCategory(trees));

    this.Check(
      tree != Entity.Null && this.Tool.IsActive && changes == 0,
      $"Opening {this.NameOf(trees)}, of the stones' menu, keeps the tool: active " +
      $"{this.Tool.IsActive}, {changes} changes."
    );

    changes = await this.RunScript(LookScenario.SelectAsset(tree));

    this.Check(
      this.Tool.IsActive &&
      this.Tool.Refusal?.id == "BreakwaterTool.Tool.REFUSED[NotAStone]" &&
      changes == 0 &&
      this.Tool.Look.StonePrefabs.SequenceEqual(choice),
      $"A click on {this.NameOf(tree)} is refused, the tool kept: active {this.Tool.IsActive}, " +
      $"refusal {this.Tool.Refusal?.id}, {changes} changes."
    );
  }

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
