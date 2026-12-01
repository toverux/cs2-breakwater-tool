using System.Collections.Generic;
using BreakwaterTool.Breakwaters;
using Colossal.UI.Binding;

namespace BreakwaterTool.Utils.Writers;

/// <summary>
/// What the tool's panel shows of the look.
/// </summary>
/// <param name="Stones">
/// How each chosen prefab fares, in the order chosen; none for a style that names its own stones.
/// </param>
/// <param name="Thumbnails">
/// Each chosen prefab's thumbnail URL, as <paramref name="Stones"/>.
/// </param>
/// <param name="Fallbacks">
/// Each chosen prefab's image where the game draws no thumbnail of it, as
/// <paramref name="Stones"/>.
/// </param>
internal sealed record LookView(
  BreakwaterLook Look,
  IReadOnlyList<StoneVerdict> Stones,
  IReadOnlyList<string> Thumbnails,
  IReadOnlyList<string> Fallbacks
);

/// <summary>
/// The look's wire format: its style's id, its control values as pairs of an id and a number, a
/// flag as 0 or 1, and the stones. The controls differ from a style to the next, so they travel as
/// a list: each type holds the same properties at every write.
/// </summary>
internal sealed class LookWriter : IWriter<LookView> {
  public void Write(IJsonWriter writer, LookView view) {
    writer.TypeBegin("BreakwaterTool.Look");

    writer.PropertyName("style");
    writer.Write(view.Look.Style);

    writer.PropertyName("values");
    writer.ArrayBegin((uint) view.Look.Controls.Count);

    foreach (var (control, value) in view.Look.Controls) {
      writer.TypeBegin("BreakwaterTool.ControlValue");
      writer.PropertyName("id");
      writer.Write(control);
      writer.PropertyName("value");
      writer.Write(value);
      writer.TypeEnd();
    }

    writer.ArrayEnd();

    writer.PropertyName("stones");
    writer.ArrayBegin((uint) view.Stones.Count);

    for (var i = 0; i < view.Stones.Count; i++) {
      var stone = view.Stones[i];

      writer.TypeBegin("BreakwaterTool.Stone");
      writer.PropertyName("prefab");
      writer.Write(stone.Prefab);
      writer.PropertyName("name");
      writer.Write(stone.Name);
      writer.PropertyName("thumbnail");
      writer.Write(view.Thumbnails[i]);
      writer.PropertyName("fallback");
      writer.Write(view.Fallbacks[i]);
      writer.PropertyName("stones");
      writer.Write(stone.Stones);
      writer.PropertyName("laid");
      writer.Write(stone.Laid);
      // Written at every stone, null included, so the frontend keeps one shape for a stone.
      writer.PropertyName("leftOut");

      if (stone.LeftOut is StoneLeftOut.None) {
        writer.WriteNull();
      }
      else {
        writer.Write(stone.LeftOut.ToString().ToLowerInvariant());
      }
      writer.TypeEnd();
    }

    writer.ArrayEnd();

    writer.TypeEnd();
  }
}
