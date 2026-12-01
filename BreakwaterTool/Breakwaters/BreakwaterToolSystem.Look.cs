using System.Linq;
using BreakwaterTool.Styles;
using Unity.Entities;

namespace BreakwaterTool.Breakwaters {
  /// <summary>
  /// The look the tool's panel shows and sets: a style, its control values, the seed and, in
  /// Custom, the stones.
  /// It is the picked breakwater's, which every change lays again, and what the next breakwater
  /// drawn starts from: the one picked last, or what was set since.
  /// The mod's settings keep it from one session to the next.
  /// </summary>
  internal sealed partial class BreakwaterToolSystem {
    /// <summary>
    /// The seconds between two looks at the ground under the picked breakwater.
    /// </summary>
    private const float GroundWatchPeriod = 0.5f;

    // Whether the settings' look was read, which waits for a city, where the prefabs are loaded.
    private bool isLookLoaded;

    // [PERF] What the look's style resolves it to, kept with the look, in place of resolved at each
    // frame.
    private BreakwaterParameters resolved = BreakwaterParameters.Default;

    // When the ground under the picked breakwater is next looked at, in real seconds, and whether
    // an edit or a pick asks for a look at once.
    private float groundWatchAt;

    private bool isOutdatedDue;

    /// <summary>
    /// The look: what a new breakwater takes, and what the picked one has. Its style is one this
    /// build knows, but for a picked breakwater saved by a build that knew another.
    /// </summary>
    internal BreakwaterLook Look { get; private set; } = BreakwaterStyles.Default.Defaults;

    /// <summary>
    /// Moves whenever the look, the pick or its toe changes: what the panel's bindings compare to
    /// know whether to write the look again.
    /// </summary>
    internal uint LookRevision { get; private set; }

    /// <summary>
    /// Whether the ground under the picked breakwater changed since its stones were laid.
    /// </summary>
    internal bool IsOutdated { get; private set; }

    /// <summary>
    /// Whether the look's style lays the stones its player chooses, as Custom does: only then do
    /// the Stones row, the asset menu, and Find It change them.
    /// </summary>
    private bool CanChooseStones => BreakwaterStyles.Find(this.Look.Style) is { Stones: null };

    /// <summary>
    /// Switches to a style. A curated style comes with its own stones and its controls at their
    /// defaults, and lays the picked breakwater again. Custom takes the stones and the parameters
    /// the look resolves to, and lays nothing: every stone of the picked breakwater stays where it
    /// is. The style the look has, or one this build does not know, changes nothing.
    /// </summary>
    internal void SetStyle(string id) {
      if (id == this.Look.Style || BreakwaterStyles.Find(id) is not {} style) {
        return;
      }

      // A refusal speaks of the style left: on a curated style, a select from Find It is refused
      // with a request for Custom.
      this.Refusal = null;

      if (id is not CustomStyle.Id) {
        this.ChangeLook(
          style.Defaults with {
            Seed = this.Look.Seed
          }
        );
      }
      else if (this.gestures.Picked is {} picked) {
        this.PinPicked(picked);
      }
      else if (this.breakwaters.ToCustom(this.Look) is {} custom) {
        this.ShowLook(custom);
      }
    }

    /// <summary>
    /// Sets one control of the look's style by its id, a flag as 0 or 1; a control the style does
    /// not declare, or the value it holds, changes nothing. A picked breakwater too slow to lay as
    /// a slider moves is laid once the slider rests, let go.
    /// </summary>
    internal void SetControl(string id, float value) {
      if (BreakwaterStyles.Find(this.Look.Style)?.Control(id) is not {} control) {
        return;
      }

      var changed = this.Look.With(id, control.Fit(value));

      if (changed == this.Look) {
        return;
      }

      if (this.gestures.Picked is {} picked && !this.IsLaidLive(picked)) {
        this.Wait(picked, changed);

        return;
      }

      this.ChangeLook(changed);
    }

    /// <summary>
    /// Draws another arrangement of the same look.
    /// </summary>
    internal void Reshuffle() =>
      this.ChangeLook(
        this.Look with {
          Seed = unchecked(this.Look.Seed + 1)
        }
      );

    /// <summary>
    /// Clears the plants inside the picked breakwater's outline; Revert brings them back.
    /// </summary>
    internal void ClearPickedVegetation() {
      if (this.gestures.Picked is not {} picked) {
        return;
      }

      var before = this.snapshot ?? this.breakwaters.Snapshot(picked);
      var cleared = this.breakwaters.ClearVegetation(picked);

      if (cleared.Length == 0 || before is null) {
        this.PlaySound(static sounds => sounds.m_PlaceBuildingFailSound);

        return;
      }

      before.Cleared.AddRange(cleared);
      this.snapshot = before;
      this.PlaySound(static sounds => sounds.m_BulldozeSound);
    }

    /// <summary>
    /// How each chosen prefab fares with the look's parameters, over the picked breakwater's
    /// outline, for the panel's Stones row; none for a style that names its own stones.
    /// </summary>
    internal StoneVerdict[] JudgeStones() =>
      this.CanChooseStones
        ? this.breakwaters.Judge(
          this.Look.StonePrefabs,
          this.resolved,
          this.gestures.Picked is {} picked ? this.breakwaters.Read(picked)?.Polygon : null
        )
        : [];

    /// <summary>
    /// Changes the look: the picked breakwater is laid again with it and the panel shows what its
    /// record then holds; with none picked, the next breakwater drawn takes it.
    /// </summary>
    private void ChangeLook(BreakwaterLook look) {
      if (this.gestures.Picked is {} picked) {
        this.EditPicked(picked, new BreakwaterChange(Look: look));
      }
      else {
        this.ShowLook(look);
      }
    }

    /// <summary>
    /// Switches the picked breakwater to Custom, which lays nothing; Revert brings back the style
    /// it had.
    /// </summary>
    private void PinPicked(Entity record) {
      // A value a slider left waiting is laid first, as the style it belongs to goes.
      this.LayWaiting();

      var before = this.snapshot ?? this.breakwaters.Snapshot(record);
      var why = this.breakwaters.SwitchToCustom(record);

      this.Settle(why, record);

      if (why is null) {
        this.snapshot = before;
      }
    }

    /// <summary>
    /// Takes a look as the tool's own, and tells the panel.
    /// </summary>
    private void ShowLook(BreakwaterLook look) {
      var wasChoosing = this.CanChooseStones;
      var choice = this.Look.StonePrefabs;

      this.Look = look;

      if (this.CanChooseStones != wasChoosing || !look.StonePrefabs.SequenceEqual(choice)) {
        this.SelectedPrefabsChanged?.Invoke();
      }

      // On a style that names its own stones, by a switch, a pick, or a revert, no prop stands in
      // for the tool's own prefab any more.
      if (!this.CanChooseStones) {
        this.shown = null;
      }

      this.resolved = BreakwaterStyles.Find(look.Style)?.Parameters(look) ??
        BreakwaterParameters.Default;

      this.LookRevision++;
    }

    /// <summary>
    /// Looks at the ground under the picked breakwater twice a second, and at once after a pick or
    /// an edit: whether it changed since the stones were laid, and whether it holds a mound to
    /// dress. Other tools reshape the terrain and the water rises and falls while the breakwater
    /// stays picked.
    /// </summary>
    // [PERF] Twice a second, in place of every frame: the look reads every height cell under the
    // outline's bounds, and samples the ground and the water across it.
    private void WatchGround() {
      // A press on the terrain leaves the pick for a new outline without the tool's unpick, and
      // what the panel said of the breakwater goes with it.
      if (this.gestures.Picked is not {} picked) {
        this.IsOutdated = false;
        this.NothingLaid = null;

        return;
      }

      if (this.gestures.Held >= 0) {
        return;
      }

      var now = UnityEngine.Time.realtimeSinceStartup;

      if (!this.isOutdatedDue && now < this.groundWatchAt) {
        return;
      }

      this.isOutdatedDue = false;
      this.groundWatchAt = now + BreakwaterToolSystem.GroundWatchPeriod;
      this.IsOutdated = this.breakwaters.IsOutdated(picked);
      this.JudgePickedGround();
    }

    /// <summary>
    /// Reads the look the settings keep, once a city gives the prefabs; the default style's as it
    /// comes where they keep none, or one of a style this build does not know.
    /// </summary>
    private void LoadLook() {
      if (this.isLookLoaded) {
        return;
      }

      this.isLookLoaded = true;

      if (LookText.Read(Mod.Settings.LastLook) is not {} kept ||
        BreakwaterStyles.Find(kept.Look.Style) is not {} style) {
        this.ShowLook(BreakwaterStyles.Default.Defaults);

        return;
      }

      this.ShowLook(
        style.Fit(
          kept.Look with {
            StonePrefabs = [.. this.breakwaters.Resolve(kept.Stones).Where(this.breakwaters.CanLay)]
          }
        )
      );
    }

    /// <summary>
    /// Keeps the look in the settings, as the tool is left.
    /// </summary>
    private void SaveLook() {
      if (!this.isLookLoaded) {
        return;
      }

      var look = LookText.Write(
        this.Look,
        this.Look.StonePrefabs.Select(this.breakwaters.IdOf)
      );

      if (look == Mod.Settings.LastLook) {
        return;
      }

      Mod.Settings.LastLook = look;
      Mod.Settings.ApplyAndSave();
    }
  }
}
