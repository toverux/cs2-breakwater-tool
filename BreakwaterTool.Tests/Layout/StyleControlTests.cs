using BreakwaterTool.Layout;
using BreakwaterTool.Scenarios.Ground;
using BreakwaterTool.Styles;
using BreakwaterTool.Tests.Scenarios.Ground;
using Unity.Mathematics;
using Xunit;

namespace BreakwaterTool.Tests.Layout;

/// <summary>
/// What each control of each curated style does to the stones, seen from above: a picture of each
/// end of each control on one revetment, the style's other controls at their defaults.
/// </summary>
public sealed class StyleControlTests {
  /// <summary>
  /// A revetment wide and deep enough for a hundred boulders, a point halfway up its right side,
  /// rising 0.5 m per metre from its toe at z = 0.
  /// </summary>
  private static readonly float2[] Wide = [
    new(0f, 0f), new(50f, 0f), new(50f, 10f), new(50f, 20f), new(0f, 20f)
  ];

  private static readonly FixtureHost Slope = new(static xz => 0.5f * xz.y);

  public static TheoryData<string, string, float> ControlEnds { get; } = [
    .. CuratedStyles.ControlEnds
  ];

  [Theory]
  [MemberData(nameof(StyleControlTests.ControlEnds))]
  public void Lay_AControlAtAnEnd_MatchesItsApprovedPicture(
    string style,
    string control,
    float end
  ) {
    var definition = BreakwaterStyles.Find(style)!;
    var look = definition.Defaults.With(control, end);
    var (shapes, parameters) = GroundFixture.Resolve(look);

    var result = BreakwaterStyles.Lay(
      StyleControlTests.Wide,
      look,
      FixtureStones.Catalog,
      StyleControlTests.Slope
    );

    Assert.Equal(LayoutVerdict.Laid, result.Verdict);

    var which = end == definition.Control(control)!.Min ? "min" : "max";

    PictureApproval.Verify(
      $"{style}-{control}-{which}",
      LayoutPicture.Render(
        StyleControlTests.Wide,
        result.ToeEdges,
        ("laid", LayoutPicture.Footprints(result.Stones, shapes, parameters.Embed))
      )
    );
  }
}
