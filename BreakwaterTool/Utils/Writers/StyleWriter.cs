using BreakwaterTool.Styles;
using Colossal.UI.Binding;

namespace BreakwaterTool.Utils.Writers;

/// <summary>
/// A style's wire format, from which the panel draws it: its id, whether it takes a choice of
/// stones, and the controls it declares, in order. Every control holds the same properties, a
/// slider with no option, a control that always shows with no need.
/// </summary>
internal sealed class StyleWriter : IWriter<StyleDefinition> {
  public void Write(IJsonWriter writer, StyleDefinition style) {
    writer.TypeBegin("BreakwaterTool.Style");

    writer.PropertyName("id");
    writer.Write(style.Id);

    writer.PropertyName("hasStoneChoice");
    writer.Write(style.Stones is null);

    writer.PropertyName("controls");
    writer.ArrayBegin((uint) style.Controls.Count);

    foreach (var control in style.Controls) {
      writer.TypeBegin("BreakwaterTool.Control");
      writer.PropertyName("id");
      writer.Write(control.Id);
      writer.PropertyName("isAdvanced");
      writer.Write(control.IsAdvanced);
      writer.PropertyName("from");
      writer.Write(control.From);
      writer.PropertyName("to");
      writer.Write(control.To);
      writer.PropertyName("step");
      writer.Write(control.Step);
      writer.PropertyName("unit");
      writer.Write(control.Unit.ToString());

      writer.PropertyName("options");
      writer.ArrayBegin((uint) control.Options.Count);

      foreach (var option in control.Options) {
        writer.TypeBegin("BreakwaterTool.ControlOption");
        writer.PropertyName("id");
        writer.Write(option.Id);
        writer.PropertyName("value");
        writer.Write(option.Value);
        writer.TypeEnd();
      }

      writer.ArrayEnd();

      writer.PropertyName("needs");
      writer.Write(control.Needs?.Control ?? "");
      writer.PropertyName("needsAbove");
      writer.Write(control.Needs?.Above ?? 0f);
      writer.TypeEnd();
    }

    writer.ArrayEnd();

    writer.TypeEnd();
  }
}
