using System.Linq;
using BreakwaterTool.Styles;
using BreakwaterTool.Utils.Writers;
using Xunit;

namespace BreakwaterTool.Tests.Utils.Writers;

public sealed class StyleWriterTests {
  [Fact]
  public void Write_EveryStyle_GivesEachTypeOneShape() {
    var writer = new ShapeRecordingJsonWriter();

    // Sliders and choices, with and without a need, a style with stones of its own and one without:
    // the UI caches a type's properties by its name at the first write.
    foreach (var style in BreakwaterStyles.All) {
      new StyleWriter().Write(writer, style);
    }

    Assert.Empty(writer.ConflictingTypeNames);
  }

  [Fact]
  public void Write_AStyle_NamesWhatThePanelReads() {
    var writer = new ShapeRecordingJsonWriter();

    new StyleWriter().Write(writer, CustomStyle.Definition);

    // The panel reads these names: the UI's `Style`, `StyleControl`, and `ControlOption` types.
    Assert.Equal("id,hasStoneChoice,controls", writer.Shapes["BreakwaterTool.Style"].Single());

    Assert.Equal(
      "id,isAdvanced,from,to,step,unit,options,needs,needsAbove",
      writer.Shapes["BreakwaterTool.Control"].Single()
    );

    Assert.Equal("id,value", writer.Shapes["BreakwaterTool.ControlOption"].Single());
  }
}
