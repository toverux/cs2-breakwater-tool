using System.Collections.Generic;
using System.Linq;
using BreakwaterTool.Styles;
using Unity.Entities;

namespace BreakwaterTool;

/// <summary>
/// A breakwater's look: its style, the values of the controls that style declares, the draw of its
/// random choices, and, in the Custom style alone, which lays any stones by every parameter of the
/// layout, its stones.
/// <see cref="BreakwaterApi.Styles"/> lists each style's controls. A control left out takes its
/// default, a value out of its control's range is clamped, and a control the style does not declare
/// is dropped.
/// Two looks that hold the same values are equal.
/// </summary>
public sealed record BreakwaterLook {
  /// <summary>
  /// The style's id, as <see cref="BreakwaterApi.Styles"/> lists it: the default style's unless
  /// set.
  /// </summary>
  public string Style { get; init; } = BreakwaterStyles.DefaultId;

  /// <summary>
  /// The style's control values, by control id; a flag is 0 or 1.
  /// </summary>
  public IReadOnlyDictionary<string, float> Controls { get; init; } =
    new Dictionary<string, float>();

  /// <summary>
  /// The draw of every random choice: the same look and seed lay the same stones, and another seed
  /// reshuffles them.
  /// </summary>
  public uint Seed { get; init; } = 1;

  /// <summary>
  /// The prefabs the Custom style lays, in the order chosen: static objects with a mesh, or random
  /// prefabs whose variants are laid. Every other style lays its own stones, and holds none here.
  /// </summary>
  public IReadOnlyList<Entity> StonePrefabs { get; init; } = [];

  /// <summary>
  /// The Custom style's control values and the seed as the layout's parameters; null for a look of
  /// another style.
  /// </summary>
  public BreakwaterParameters? Parameters =>
    this.Style is CustomStyle.Id ? CustomStyle.Definition.Parameters(this) : null;

  /// <summary>
  /// A look of the Custom style.
  /// </summary>
  /// <param name="stonePrefabs">
  /// The prefabs to lay: static objects with a mesh, or random prefabs whose variants are laid.
  /// </param>
  /// <param name="parameters">The layout, its seed included, or null for the defaults.</param>
  public static BreakwaterLook Custom(
    IReadOnlyList<Entity> stonePrefabs,
    BreakwaterParameters? parameters = null
  ) {
    parameters ??= BreakwaterParameters.Default;

    return new BreakwaterLook {
      Style = CustomStyle.Id,
      Controls = CustomStyle.Values(parameters),
      Seed = parameters.Seed,
      StonePrefabs = [.. stonePrefabs]
    };
  }

  /// <summary>
  /// The look with one control set.
  /// </summary>
  public BreakwaterLook With(string control, float value) {
    var controls = this.Controls.ToDictionary(static pair => pair.Key, static pair => pair.Value);

    controls[control] = value;

    return this with {
      Controls = controls
    };
  }

  public bool Equals(BreakwaterLook? other) =>
    other is not null &&
    this.Style == other.Style &&
    this.Seed == other.Seed &&
    this.Controls.Count == other.Controls.Count &&
    this.Controls.All(pair =>
      other.Controls.TryGetValue(pair.Key, out var value) && value.Equals(pair.Value)
    ) &&
    this.StonePrefabs.SequenceEqual(other.StonePrefabs);

  // Equal looks hold the same style, seed, and counts, which is enough to spread them.
  public override int GetHashCode() =>
    (this.Style, this.Seed, this.Controls.Count, this.StonePrefabs.Count).GetHashCode();
}
