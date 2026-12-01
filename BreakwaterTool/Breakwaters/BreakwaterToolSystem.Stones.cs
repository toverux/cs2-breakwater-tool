using System;
using System.Collections.Generic;
using System.Linq;
using Game.Prefabs;
using Game.UI.Localization;
using Unity.Entities;

namespace BreakwaterTool.Breakwaters {
  /// <summary>
  /// The stones a look of the Custom style lays, which change only by a click the tool receives as
  /// a toggle: in the game's asset menu, in Find It, or on a tile of the Stones row.
  /// A prefab the game offers through <see cref="TrySetPrefab"/> never changes them: an offer does
  /// not say who makes it, so a click, a page or a category the asset menu opens while the player
  /// browses, Find It's click and its reopening all arrive alike.
  /// </summary>
  internal sealed partial class BreakwaterToolSystem {
    // Created in OnCreate.
    private PrefabSystem prefabSystem = null!;

    // The prop whose category the asset menu shows, which the tool gives as its own prefab while it
    // is active: the toolbar shows the category of the active tool's prefab, and clears its menu on
    // any frame the active tool, other than the default one, gives none (read in the decompile's
    // ToolbarUISystem.OnUpdate).
    private PrefabBase? shown;

    // Whether the stones changed since the tool's last update, which lays them.
    private bool isChoiceDue;

    // The frame of the last select refused on a curated style: a Shift-click range in Find It
    // selects each of its prefabs in one frame, and the game plays each fail sound over the others.
    private int refusedFrame = -1;

    /// <summary>
    /// Raised whenever the stones <see cref="GetSelectedPrefabs"/> lists change, whatever changed
    /// them: Find It then reads them again.
    /// With the three methods below it makes Find It's multi-select contract, which Find It finds
    /// by reflection on the active tool, by these names and signatures: a Ctrl-click in Find It
    /// toggles a prefab, and a Shift-click sets the stones to a range.
    /// </summary>
    public event Action? SelectedPrefabsChanged;

    /// <summary>
    /// Adds a prefab to the stones, where the tool can lay it; does nothing otherwise, silently, as
    /// a Shift-click range crosses many such prefabs. On a curated style, which chooses its own
    /// stones, it is refused, saying why.
    /// A range comes as a call per prefab in one frame, so each call only changes the stones, and
    /// the tool's next update lays them once.
    /// </summary>
    // ReSharper disable once UnusedMember.Global
    public void SelectPrefab(PrefabBase prefab) {
      if (!this.CanChooseStones) {
        this.Refusal = LocalizedString.Id("BreakwaterTool.Tool.REFUSED[StyleStones]");

        if (this.refusedFrame != UnityEngine.Time.frameCount) {
          this.refusedFrame = UnityEngine.Time.frameCount;
          this.PlaySound(static sounds => sounds.m_PlaceBuildingFailSound);
        }

        return;
      }

      if (this.prefabSystem.TryGetEntity(prefab, out var entity) &&
        !this.Look.StonePrefabs.Contains(entity) &&
        this.breakwaters.CanLay(entity)) {
        this.ChooseStones([.. this.Look.StonePrefabs, entity]);
      }
    }

    /// <summary>
    /// Takes a prefab out of the stones, as a tile of the Stones row does.
    /// </summary>
    // ReSharper disable once UnusedMember.Global
    public void DeselectPrefab(PrefabBase prefab) {
      if (this.prefabSystem.TryGetEntity(prefab, out var entity)) {
        this.RemoveStone(entity);
      }
    }

    /// <summary>
    /// The stones, in Custom; none on a style that names its own.
    /// </summary>
    // ReSharper disable once UnusedMember.Global
    public IEnumerable<PrefabBase> GetSelectedPrefabs() =>
      this.CanChooseStones
        ? this.Look.StonePrefabs
          .Select(entity => this.prefabSystem.TryGetPrefab<PrefabBase>(entity, out var prefab)
            ? prefab
            : null
          )
          .OfType<PrefabBase>()
        : [];

    /// <summary>
    /// A click on an asset of the asset menu, while the look takes a choice of stones: a prefab
    /// among the stones leaves them, and one the tool can lay joins them. The toolbar takes the
    /// same click, which gives any other prefab to its own tool.
    /// </summary>
    internal void ToggleStone(Entity prefab) {
      if (!this.CanChooseStones ||
        !this.prefabSystem.TryGetPrefab<PrefabBase>(prefab, out var asset) ||
        asset is null or BreakwaterToolPrefab) {
        return;
      }

      if (this.Look.StonePrefabs.Contains(prefab)) {
        this.RemoveStone(prefab);
      }
      else if (this.breakwaters.CanLay(prefab)) {
        this.ChooseStones([.. this.Look.StonePrefabs, prefab]);
      }
    }

    /// <summary>
    /// Takes a prefab out of the stones, the last one too, which leaves a breakwater with none.
    /// </summary>
    internal void RemoveStone(Entity prefab) {
      if (this.CanChooseStones && this.Look.StonePrefabs.Contains(prefab)) {
        this.ChooseStones([.. this.Look.StonePrefabs.Where(kept => kept != prefab)]);
      }
    }

    /// <summary>
    /// Takes a prop the game offers, the asset menu's as the player browses it, as the asset whose
    /// category the menu shows, which keeps the tool, while the look takes a choice of stones; it
    /// changes no stone. Any other prefab is left to its own tool.
    /// </summary>
    private bool TakeShown(PrefabBase prefab) {
      if (!this.CanChooseStones ||
        !this.prefabSystem.TryGetEntity(prefab, out var entity) ||
        !this.breakwaters.CanLay(entity)) {
        return false;
      }

      this.shown = prefab;

      // Find It closes its panel on a prefab it did not give, which uncovers the asset menu it
      // hides. Raised on every take, where the game's tools raise it on a change only: the add tile
      // offers its stone again while Find It hides the menu that tile opened.
      this.m_ToolSystem.EventPrefabChanged?.Invoke(prefab);

      return true;
    }

    /// <summary>
    /// Sets the stones, which the tool's next update lays, once for all the changes of a frame.
    /// </summary>
    private void ChooseStones(Entity[] stones) {
      this.Look = this.Look with {
        StonePrefabs = stones
      };

      this.isChoiceDue = true;
      this.SelectedPrefabsChanged?.Invoke();
    }

    /// <summary>
    /// Lays the stones chosen since the last update; a picked breakwater that refuses them shows
    /// its own again.
    /// </summary>
    private void LayChoice() {
      if (!this.isChoiceDue) {
        return;
      }

      this.isChoiceDue = false;
      this.ChangeLook(this.Look);
    }

    private void OnCreateStones() {
      this.prefabSystem = this.World.GetOrCreateSystemManaged<PrefabSystem>();

      // The game offers a prefab picked in its asset menu to each tool in turn, and the first that
      // takes it becomes the active one: ahead of the vanilla tools, this one takes a prop the
      // player browses to while it is active, where the Object tool would take the tool over.
      this.m_ToolSystem.tools.Remove(this);
      this.m_ToolSystem.tools.Insert(0, this);
    }
  }
}
