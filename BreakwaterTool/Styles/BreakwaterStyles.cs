using System.Collections.Generic;
using System.Linq;
using BreakwaterTool.Layout;
using Unity.Mathematics;

namespace BreakwaterTool.Styles;

/// <summary>
/// The styles the tool offers, in the panel's order, and the layout entered by a look: its style,
/// the stones and the parameters that style resolves it to, and its placement.
/// </summary>
internal static class BreakwaterStyles {
  /// <summary>
  /// The id of the style a first breakwater takes, before any look is kept.
  /// </summary>
  internal const string DefaultId = RockArmour.Id;

  internal static IReadOnlyList<StyleDefinition> All { get; } = [
    RockArmour.Definition, CustomStyle.Definition
  ];

  internal static StyleDefinition Default => RockArmour.Definition;

  /// <summary>
  /// What laying a look of a style this build does not know gives: nothing, and why.
  /// </summary>
  internal static LayoutResult Unknown { get; } = new() {
    Verdict = LayoutVerdict.UnknownStyle
  };

  /// <summary>
  /// The style of an id, or null for one this build does not know, as a save written by another
  /// build can hold.
  /// </summary>
  internal static StyleDefinition? Find(string id) =>
    BreakwaterStyles.All.FirstOrDefault(style => style.Id == id);

  /// <summary>
  /// A look as its style reads it, or as it stands where its style is unknown.
  /// </summary>
  internal static BreakwaterLook Fit(BreakwaterLook look) =>
    BreakwaterStyles.Find(look.Style)?.Fit(look) ?? look;

  /// <summary>
  /// Custom's look of the stones and the parameters a look resolves to in this build, which lays
  /// the same stones where its style lays through the row placement; null where its style is
  /// unknown.
  /// </summary>
  internal static BreakwaterLook? ToCustom(BreakwaterLook look, IStoneCatalog catalog) =>
    BreakwaterStyles.Find(look.Style) is {} style
      ? BreakwaterLook.Custom(style.PrefabsOf(look, catalog), style.Parameters(look))
      : null;

  /// <summary>
  /// Lays a look's stones over a polygon: the stones its style names, found in the catalog, by the
  /// parameters its control values give. A look of an unknown style lays nothing.
  /// </summary>
  /// <param name="toeEdges">
  /// Per edge, whether it is toe; null leaves the choice to the layout.
  /// </param>
  internal static LayoutResult Lay(
    IReadOnlyList<float2> polygon,
    BreakwaterLook look,
    IStoneCatalog catalog,
    ILayoutHost host,
    IReadOnlyList<bool>? toeEdges = null
  ) {
    if (BreakwaterStyles.Find(look.Style) is not {} style) {
      return BreakwaterStyles.Unknown;
    }

    var stones = style.StonesOf(look, catalog);

    return style.Lay(
      polygon,
      look,
      [.. stones.Select(stone => catalog.Shape(stone.Stone))],
      host,
      toeEdges,
      [.. stones.Select(static stone => stone.Prop)]
    );
  }
}
