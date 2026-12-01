using System;
using System.Collections.Generic;
using System.Linq;
using BreakwaterTool.Layout;
using Unity.Entities;
using Unity.Mathematics;

namespace BreakwaterTool.Styles;

/// <summary>
/// A style: a look the tool offers by name, whole in this one definition. Its name and its
/// description are the locale keys its id carries.
/// A curated style names its stones and tunes its placement to them; its controls are its own, each
/// free to move several of the layout's parameters.
/// What a control does underneath may change from one release to the next; the style's id and its
/// controls' ids are saved with every breakwater, and never do.
/// </summary>
internal sealed class StyleDefinition {
  /// <summary>
  /// The control every curated style declares: how close its stones are, as a share of the style's
  /// own density, which leaves no bare ground and is the most it takes.
  /// </summary>
  internal const string Density = "Density";

  private readonly Func<IReadOnlyDictionary<string, float>, BreakwaterParameters> tune;

  /// <param name="stones">
  /// The static object prefabs the style lays, by name; null for a style that lays the stones its
  /// look holds, which its player chooses.
  /// </param>
  /// <param name="tune">
  /// What the row placement takes for a value of each control, the seed left to the look.
  /// </param>
  internal StyleDefinition(
    string id,
    IReadOnlyList<string>? stones,
    IReadOnlyList<StyleControl> controls,
    Func<IReadOnlyDictionary<string, float>, BreakwaterParameters> tune
  ) {
    this.Id = id;
    this.Stones = stones;
    this.Controls = controls;
    this.tune = tune;

    this.Defaults = this.Fit(new BreakwaterLook());
  }

  internal string Id { get; }

  internal IReadOnlyList<string>? Stones { get; }

  internal IReadOnlyList<StyleControl> Controls { get; }

  /// <summary>
  /// The style's look as it comes, every control at its default.
  /// </summary>
  internal BreakwaterLook Defaults { get; }

  /// <summary>
  /// A curated style: its controls after the density every curated style offers, which scales the
  /// density its tuning gives.
  /// </summary>
  internal static StyleDefinition Curated(
    string id,
    IReadOnlyList<string> stones,
    IReadOnlyList<StyleControl> controls,
    Func<IReadOnlyDictionary<string, float>, BreakwaterParameters> tune
  ) =>
    new(
      id,
      stones,
      [StyleControl.Slider(StyleDefinition.Density, (0.25f, 1f), 1f, 0.05f), .. controls],
      values => {
        var tuned = tune(values);

        return tuned with {
          Density = tuned.Density * values[StyleDefinition.Density]
        };
      }
    );

  internal StyleControl? Control(string id) =>
    this.Controls.FirstOrDefault(control => control.Id == id);

  /// <summary>
  /// A look as the style reads it: a value for each control it declares and no other, a missing one
  /// at its default and each within its control's range, and no stones unless the style lays its
  /// look's.
  /// </summary>
  internal BreakwaterLook Fit(BreakwaterLook look) =>
    new() {
      Style = this.Id,
      Controls = this.Controls.ToDictionary(
        static control => control.Id,
        control => look.Controls.TryGetValue(control.Id, out var value)
          ? control.Fit(value)
          : control.Default
      ),
      Seed = look.Seed,
      StonePrefabs = this.Stones is null ? look.StonePrefabs : []
    };

  /// <summary>
  /// What the placement takes for a look.
  /// </summary>
  internal BreakwaterParameters Parameters(BreakwaterLook look) =>
    this.tune(this.Fit(look).Controls) with {
      Seed = look.Seed
    };

  /// <summary>
  /// The prefabs a look lays: the style's own, those the game holds, or the look's.
  /// </summary>
  internal IReadOnlyList<Entity> PrefabsOf(BreakwaterLook look, IStoneCatalog catalog) =>
    this.Stones is {} names ? catalog.Resolve(names) : look.StonePrefabs;

  /// <summary>
  /// The stones a look lays, each once: those its prefabs list, each with the index of the first
  /// prefab that lists it.
  /// </summary>
  internal List<(Entity Stone, int Prop)> StonesOf(BreakwaterLook look, IStoneCatalog catalog) =>
    catalog.ExpandByProp(this.PrefabsOf(look, catalog));

  /// <summary>
  /// Lays a look's stones over a polygon, through the row placement.
  /// </summary>
  /// <param name="shapes">The shapes of <see cref="StonesOf"/>, in its order.</param>
  /// <param name="props">The props of <see cref="StonesOf"/>, in its order.</param>
  internal LayoutResult Lay(
    IReadOnlyList<float2> polygon,
    BreakwaterLook look,
    IReadOnlyList<StoneShape> shapes,
    ILayoutHost host,
    IReadOnlyList<bool>? toeEdges = null,
    IReadOnlyList<int>? props = null
  ) =>
    BreakwaterLayout.Lay(polygon, shapes, this.Parameters(look), host, toeEdges, props);
}
