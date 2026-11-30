using System.Collections.Generic;
using System.Linq;
using Unity.Mathematics;

namespace BreakwaterTool.Styles;

/// <summary>
/// A control a style declares: one thing a player sets of its look, in the style's own words, as a
/// number within a range.
/// The panel shows it as a slider, or as a choice where it lists options; a flag is a choice of 0
/// or 1.
/// Its id is saved with every breakwater of its style: once released, it never changes.
/// </summary>
internal sealed record StyleControl {
  private StyleControl() {
  }

  /// <summary>
  /// Its id within its style, which its locale keys carry.
  /// </summary>
  internal string Id { get; private init; } = "";

  /// <summary>
  /// The least and the most it takes.
  /// </summary>
  internal float Min { get; private init; }

  internal float Max { get; private init; }

  internal float Default { get; private init; }

  /// <summary>
  /// Whether the panel shows it under the style's Advanced section.
  /// </summary>
  internal bool IsAdvanced { get; private init; }

  /// <summary>
  /// The range its slider shows, which may be narrower than the one it takes, what a move of the
  /// slider snaps to, and the unit its value shows in.
  /// </summary>
  internal float From { get; private init; }

  internal float To { get; private init; }

  internal float Step { get; private init; }

  internal ControlUnit Unit { get; private init; }

  /// <summary>
  /// The values a choice takes, each under the id its locale keys carry; empty for a slider.
  /// </summary>
  internal IReadOnlyList<ControlOption> Options { get; private init; } = [];

  /// <summary>
  /// The control of the same style, which may be itself, whose value must be above a threshold for
  /// the panel to show this one; null when it always shows.
  /// </summary>
  internal ControlNeed? Needs { get; private init; }

  /// <summary>
  /// A slider showing its value as a percentage, unless <see cref="In"/> sets another unit.
  /// </summary>
  internal static StyleControl Slider(
    string id,
    (float Min, float Max) range,
    float initial,
    float step
  ) =>
    new() {
      Id = id,
      Min = range.Min,
      Max = range.Max,
      Default = initial,
      From = range.Min,
      To = range.Max,
      Step = step
    };

  internal static StyleControl Choice(string id, float initial, params ControlOption[] options) =>
    new() {
      Id = id,
      Min = options.Min(static option => option.Value),
      Max = options.Max(static option => option.Value),
      Default = initial,
      Options = options
    };

  /// <summary>
  /// The control with its slider showing a part of its range.
  /// </summary>
  internal StyleControl Shown(float from, float to) =>
    this with {
      From = from,
      To = to
    };

  /// <summary>
  /// The control with its slider's value shown in a unit.
  /// </summary>
  internal StyleControl In(ControlUnit unit) =>
    this with {
      Unit = unit
    };

  internal StyleControl Advanced() =>
    this with {
      IsAdvanced = true
    };

  /// <summary>
  /// The control shown only while another's value is above a threshold.
  /// </summary>
  internal StyleControl When(string control, float above) =>
    this with {
      Needs = new ControlNeed(control, above)
    };

  /// <summary>
  /// A value as the control takes it: its default for a value that is not a number, the nearest end
  /// of its range for one outside it, and a choice's nearest option.
  /// </summary>
  internal float Fit(float value) {
    if (float.IsNaN(value)) {
      return this.Default;
    }

    var clamped = math.clamp(value, this.Min, this.Max);

    return this.Options.Count == 0
      ? clamped
      : this.Options.OrderBy(option => math.abs(option.Value - clamped)).First().Value;
  }
}

/// <param name="Id">The option's id within its control, which its locale keys carry.</param>
internal readonly record struct ControlOption(string Id, float Value);

internal readonly record struct ControlNeed(string Control, float Above);

/// <summary>
/// The unit a slider shows its value in; a percentage shows a value of 1 as 100 %.
/// </summary>
internal enum ControlUnit {
  Percent,

  Degrees,

  Metres
}
