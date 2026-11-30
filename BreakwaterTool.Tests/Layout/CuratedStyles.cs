using System.Collections.Generic;
using System.Linq;
using BreakwaterTool.Styles;

namespace BreakwaterTool.Tests.Layout;

/// <summary>
/// The styles that vouch for their look whatever the outline, and the looks a test holds them to:
/// read from each style's declaration, so a style or a control added later is tested as it comes.
/// </summary>
internal static class CuratedStyles {
  internal static IEnumerable<StyleDefinition> All =>
    BreakwaterStyles.All.Where(static style => style.Stones is not null);

  /// <summary>
  /// Each end of each control of each curated style, but the end the control stands at by default.
  /// </summary>
  internal static IEnumerable<(string Style, string Control, float End)> ControlEnds =>
    from style in CuratedStyles.All
    from control in style.Controls
    from end in new[] { control.Min, control.Max }
    where end != control.Default
    select (style.Id, control.Id, end);
}
