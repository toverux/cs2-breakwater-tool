using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BreakwaterTool.Styles;

/// <summary>
/// A look as text, which the mod's settings keep the last one used in:
/// <c>Style|Control=value;Control=value|seed|stone,stone</c>, the stones as their prefab ids.
/// </summary>
internal static class LookText {
  /// <param name="stones">The ids of the look's stone prefabs.</param>
  internal static string Write(BreakwaterLook look, IEnumerable<string> stones) =>
    string.Join(
      "|",
      look.Style,
      LookText.WriteControls(look.Controls),
      look.Seed.ToString(CultureInfo.InvariantCulture),
      string.Join(",", stones)
    );

  /// <summary>
  /// The look a text holds, as written and not fitted to its style yet, with the ids of its stone
  /// prefabs, which the caller finds; null for a text that names no style.
  /// A part it lacks or cannot read is left at the look's default.
  /// </summary>
  internal static (BreakwaterLook Look, string[] Stones)? Read(string text) {
    var parts = text.Split('|');

    if (parts[0].Trim() is not { Length: > 0 } style) {
      return null;
    }

    var look = new BreakwaterLook {
      Style = style,
      Controls = LookText.ReadControls(parts.ElementAtOrDefault(1) ?? "")
    };

    if (uint.TryParse(
        parts.ElementAtOrDefault(2),
        NumberStyles.None,
        CultureInfo.InvariantCulture,
        out var seed
      )) {
      look = look with {
        Seed = seed
      };
    }

    return (
      look,
      (parts.ElementAtOrDefault(3) ?? "").Split([','], StringSplitOptions.RemoveEmptyEntries)
    );
  }

  /// <summary>
  /// Control values as text, <c>Control=value</c> pairs separated by semicolons.
  /// </summary>
  internal static string WriteControls(IReadOnlyDictionary<string, float> controls) =>
    string.Join(
      ";",
      controls.Select(static pair =>
        $"{pair.Key}={pair.Value.ToString("R", CultureInfo.InvariantCulture)}"
      )
    );

  /// <summary>
  /// The control values a text holds; a pair that holds no number is skipped.
  /// </summary>
  internal static Dictionary<string, float> ReadControls(string text) {
    var controls = new Dictionary<string, float>();

    foreach (var pair in text.Split([';'], StringSplitOptions.RemoveEmptyEntries)) {
      var parts = pair.Split('=');

      if (parts.Length == 2 &&
        float.TryParse(
          parts[1],
          NumberStyles.Float,
          CultureInfo.InvariantCulture,
          out var value
        )) {
        controls[parts[0].Trim()] = value;
      }
    }

    return controls;
  }
}
