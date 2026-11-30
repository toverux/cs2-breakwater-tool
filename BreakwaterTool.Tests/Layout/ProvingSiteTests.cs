using System.Linq;
using BreakwaterTool.Layout;
using BreakwaterTool.Scenarios.Ground;
using BreakwaterTool.Styles;
using BreakwaterTool.Tests.Scenarios.Ground;
using Xunit;

namespace BreakwaterTool.Tests.Layout;

/// <summary>
/// The layout's invariants on every site of the proving ground, by the site's own look and by each
/// curated style at each end of each of its controls, and the sites' pictures.
/// </summary>
public sealed class ProvingSiteTests {
  /// <summary>
  /// The most stones a picture is drawn for: past it, a site is about scale, not looks.
  /// </summary>
  private const int PictureLimit = 5000;

  /// <summary>
  /// The most room the barest point of a layout may leave, in stones: where rows of two sides meet
  /// at an angle, the places they lose would leave more.
  /// </summary>
  private const float MostRoom = 1.3f;

  public static TheoryData<string> Sites { get; } = [
    .. ProvingSites.All.Select(static site => site.Name)
  ];

  /// <summary>
  /// Every site with each style pictured on it: each curated style, at its defaults, and Custom
  /// where the site's own look is Custom's.
  /// </summary>
  public static TheoryData<string, string> SitesInStyles { get; } = [
    .. from site in ProvingSites.All
    from style in CuratedStyles.All
      .Select(static style => style.Id)
      .Append(site.Look(FixtureStones.Catalog).Style)
      .Distinct()
    select (site.Name, style)
  ];

  /// <summary>
  /// Every site with each end of each control of each curated style, but the end the control stands
  /// at by default.
  /// </summary>
  public static TheoryData<string, string, string, float> SitesAtControlEnds { get; } = [
    .. from site in ProvingSites.All
    from end in CuratedStyles.ControlEnds
    select (site.Name, end.Style, end.Control, end.End)
  ];

  [Theory]
  [MemberData(nameof(ProvingSiteTests.Sites))]
  public void Lay_Site_ReachesItsVerdict(string name) {
    var site = ProvingSites.Named(name);

    Assert.Equal(site.Verdict, GroundFixture.Layout(site).Verdict);
  }

  [Theory]
  [MemberData(nameof(ProvingSiteTests.Sites))]
  public void Lay_Site_LaysNoMoreThanTheGuard(string name) {
    var result = GroundFixture.Layout(ProvingSites.Named(name));

    Assert.InRange(result.Stones.Count, 0, BreakwaterLayout.Guard);
  }

  [Theory]
  [MemberData(nameof(ProvingSiteTests.Sites))]
  public void Lay_Site_KeepsTheInvariants(string name) {
    var site = ProvingSites.Named(name);
    var (shapes, parameters) = GroundFixture.Resolve(site.Look(FixtureStones.Catalog));

    Assert.Null(
      LayoutInvariants.Breach(site.Outline, GroundFixture.Layout(site), shapes, parameters)
    );
  }

  [Theory]
  [MemberData(nameof(ProvingSiteTests.Sites))]
  public void Lay_Site_LeavesNoHole(string name) {
    var site = ProvingSites.Named(name);
    var result = GroundFixture.Layout(site);

    if (result.Verdict is not LayoutVerdict.Laid) {
      return;
    }

    var (shapes, parameters) = GroundFixture.Resolve(site.Look(FixtureStones.Catalog));
    var (rooms, _) = LayoutInvariants.Barest(site.Outline, result, shapes, parameters);

    Assert.InRange(rooms, 0f, ProvingSiteTests.MostRoom);
  }

  [Theory]
  [MemberData(nameof(ProvingSiteTests.SitesAtControlEnds))]
  public void Lay_SiteAtAControlEnd_KeepsTheInvariantsAndLeavesNoHole(
    string name,
    string style,
    string control,
    float end
  ) {
    var site = ProvingSites.Named(name);
    var look = BreakwaterStyles.Find(style)!.Defaults.With(control, end);
    var (shapes, parameters) = GroundFixture.Resolve(look);
    var result = GroundFixture.Lay(site, look);

    // Whatever the verdict: a site over the guard at the default may lay at a lower density.
    Assert.Null(LayoutInvariants.Breach(site.Outline, result, shapes, parameters));

    if (result.Verdict is LayoutVerdict.Laid) {
      Assert.InRange(
        LayoutInvariants.Barest(site.Outline, result, shapes, parameters).Rooms,
        0f,
        ProvingSiteTests.MostRoom
      );
    }
  }

  [Theory]
  [MemberData(nameof(ProvingSiteTests.Sites))]
  public void Lay_Site_KeepsTheBrickBond(string name) {
    var site = ProvingSites.Named(name);
    var result = GroundFixture.Layout(site);

    if (!ProvingSiteTests.IsPictured(result)) {
      return;
    }

    var (shapes, parameters) = GroundFixture.Resolve(site.Look(FixtureStones.Catalog));
    var share = BrickBond.BrokenShare(site.Outline, result, shapes, parameters);

    Assert.InRange(share, 0f, BrickBond.MostBroken);
  }

  [Theory]
  [MemberData(nameof(ProvingSiteTests.Sites))]
  public void Lay_Site_LaysTheSameStonesAgain(string name) {
    var site = ProvingSites.Named(name);

    Assert.Equal(GroundFixture.Layout(site).Stones, GroundFixture.Lay(site).Stones);
  }

  [Theory]
  [MemberData(nameof(ProvingSiteTests.SitesInStyles))]
  public void Lay_SiteInAStyle_MatchesItsApprovedPicture(string name, string style) {
    var site = ProvingSites.Named(name);

    // The sites pictured are the same for every style: those whose own look is one to look at.
    if (!ProvingSiteTests.IsPictured(GroundFixture.Layout(site))) {
      return;
    }

    var own = site.Look(FixtureStones.Catalog);
    var look = own.Style == style ? own : BreakwaterStyles.Find(style)!.Defaults;
    var (shapes, parameters) = GroundFixture.Resolve(look);
    var result = GroundFixture.Lay(site, look);

    Assert.Equal(LayoutVerdict.Laid, result.Verdict);

    PictureApproval.Verify(
      $"{style}-{name}",
      LayoutPicture.Render(
        site.Outline,
        result.ToeEdges,
        ("laid", LayoutPicture.Footprints(result.Stones, shapes, parameters.Embed))
      )
    );
  }

  private static bool IsPictured(LayoutResult result) =>
    result.Verdict is LayoutVerdict.Laid && result.Stones.Count <= ProvingSiteTests.PictureLimit;
}
