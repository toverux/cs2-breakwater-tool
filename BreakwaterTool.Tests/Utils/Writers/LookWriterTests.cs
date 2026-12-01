using System.Linq;
using BreakwaterTool.Breakwaters;
using BreakwaterTool.Styles;
using BreakwaterTool.Utils.Writers;
using Unity.Entities;
using Xunit;

namespace BreakwaterTool.Tests.Utils.Writers;

public sealed class LookWriterTests {
  private static readonly StoneVerdict Stone = new(
    new Entity {
      Index = 7,
      Version = 1
    },
    "Boulder",
    8,
    7,
    StoneLeftOut.None
  );

  [Fact]
  public void Write_AnyLook_GivesEachTypeOneShape() {
    var writer = new ShapeRecordingJsonWriter();

    LookView[] looks = [
      new(BreakwaterStyles.Default.Defaults, [], [], []),
      // A style this build does not know, with no control and with one.
      new(
        new BreakwaterLook {
          Style = "FromALaterBuild"
        },
        [],
        [],
        []
      ),
      new(
        new BreakwaterLook {
          Style = "FromALaterBuild"
        }.With("Later", 1f),
        [],
        [],
        []
      ),
      new(
        BreakwaterLook.Custom([LookWriterTests.Stone.Prefab]),
        [LookWriterTests.Stone],
        ["thumbnail://one"],
        ["fallback"]
      ),
      new(
        BreakwaterLook.Custom([LookWriterTests.Stone.Prefab, LookWriterTests.Stone.Prefab]),
        [
          LookWriterTests.Stone,
          LookWriterTests.Stone with {
            Laid = 0,
            LeftOut = StoneLeftOut.Unprotectable
          }
        ],
        ["thumbnail://one", ""],
        ["fallback", "fallback"]
      )
    ];

    foreach (var look in looks) {
      new LookWriter().Write(writer, look);
    }

    // The UI caches a type's properties by its name at the first write.
    Assert.Empty(writer.ConflictingTypeNames);
  }

  [Fact]
  public void Write_ALook_NamesWhatThePanelReads() {
    var writer = new ShapeRecordingJsonWriter();

    new LookWriter().Write(
      writer,
      new LookView(
        BreakwaterLook.Custom([LookWriterTests.Stone.Prefab]),
        [LookWriterTests.Stone],
        ["thumbnail://one"],
        ["fallback"]
      )
    );

    // The panel reads these names: the UI's `Look`, `ControlValue`, and `Stone` types.
    Assert.Equal("style,values,stones", writer.Shapes["BreakwaterTool.Look"].Single());
    Assert.Equal("id,value", writer.Shapes["BreakwaterTool.ControlValue"].Single());

    Assert.Equal(
      "prefab,name,thumbnail,fallback,stones,laid,leftOut",
      writer.Shapes["BreakwaterTool.Stone"].Single()
    );
  }
}
