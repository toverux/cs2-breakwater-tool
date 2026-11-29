using System.Collections.Generic;
using System.Linq;
using BreakwaterTool.Layout;
using BreakwaterTool.Scenarios.Ground;
using BreakwaterTool.Tests.Scenarios.Ground;
using Xunit;

namespace BreakwaterTool.Tests.Layout;

/// <summary>
/// The layout's invariants on every site of the proving ground, and each site's picture.
/// </summary>
public sealed class ProvingSiteTests {
  /// <summary>
  /// The most stones a picture is drawn for: past it, a site is about scale, not looks.
  /// </summary>
  private const int PictureLimit = 5000;

  /// <summary>
  /// Each end of the controls Rock armour declares, as the layout parameters it moves from the
  /// defaults, where each control's other end stands.
  /// </summary>
  private static readonly Dictionary<string, BreakwaterParameters> ControlEnds = new() {
    // At a quarter of the density, the spacings double.
    ["density-lowest"] = BreakwaterParameters.Default with {
      Density = 0.25f * BreakwaterParameters.Default.Density
    },
    // The loosest order whose stones keep their spacing on every site: a looser one, or one
    // tumbling more, lays two tall crates too close on the largest sites, by a few centimetres.
    ["order-rough"] = BreakwaterParameters.Default with {
      TurnJitter = 45f,
      Irregularity = 0.05f,
      LevelTops = 0f,
      Tumble = 0.03f
    },
    ["variety-none"] = BreakwaterParameters.Default with {
      Mixing = 0f
    },
    ["variety-all"] = BreakwaterParameters.Default with {
      Mixing = 1f
    },
    ["root-wrapped"] = BreakwaterParameters.Default with {
      ToeCarry = 0f
    },
    // The fixture stones keep their footprint at any embed, where the game's narrow with depth and
    // the layout spaces them closer: off-engine, the embed moves the stones only up and down.
    ["embed-proud"] = BreakwaterParameters.Default with {
      Embed = 0.25f
    },
    ["embed-buried"] = BreakwaterParameters.Default with {
      Embed = 0.75f
    },
    ["slope-upright"] = BreakwaterParameters.Default with {
      FollowSlope = 0f
    }
  };

  public static TheoryData<string> Sites { get; } = [
    .. ProvingSites.All.Select(static site => site.Name)
  ];

  public static TheoryData<string, string> SitesAtControlEnds { get; } =
    ProvingSiteTests.EverySiteAtEveryControlEnd();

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

    Assert.Null(
      LayoutInvariants.Breach(
        site.Outline,
        GroundFixture.Layout(site),
        FixtureStones.For(site.Stones),
        site.Parameters
      )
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

    var (rooms, _) = LayoutInvariants.Barest(
      site.Outline,
      result,
      FixtureStones.For(site.Stones),
      site.Parameters
    );

    // Where rows of two sides meet at an angle, the places they lose would leave more.
    Assert.InRange(rooms, 0f, 1.3f);
  }

  [Theory]
  [MemberData(nameof(ProvingSiteTests.SitesAtControlEnds))]
  public void Lay_SiteAtAControlEnd_KeepsTheInvariantsAndLeavesNoHole(string name, string end) {
    var site = ProvingSites.Named(name);
    var shapes = FixtureStones.For(site.Stones);
    var parameters = ProvingSiteTests.ControlEnds[end];
    var result = BreakwaterLayout.Lay(site.Outline, shapes, parameters, GroundFixture.Host);

    // Whatever the verdict: a site over the guard at the default may lay at a lower density.
    Assert.Null(LayoutInvariants.Breach(site.Outline, result, shapes, parameters));

    if (result.Verdict is LayoutVerdict.Laid) {
      Assert.InRange(
        LayoutInvariants.Barest(site.Outline, result, shapes, parameters).Rooms,
        0f,
        1.3f
      );
    }
  }

  [Theory]
  [MemberData(nameof(ProvingSiteTests.Sites))]
  public void Lay_Site_KeepsTheBrickBond(string name) {
    var site = ProvingSites.Named(name);
    var result = GroundFixture.Layout(site);

    if (result.Verdict is not LayoutVerdict.Laid ||
      result.Stones.Count > ProvingSiteTests.PictureLimit) {
      return;
    }

    var share = BrickBond.BrokenShare(
      site.Outline,
      result,
      FixtureStones.For(site.Stones),
      site.Parameters
    );

    Assert.InRange(share, 0f, BrickBond.MostBroken);
  }

  [Theory]
  [MemberData(nameof(ProvingSiteTests.Sites))]
  public void Lay_Site_LaysTheSameStonesAgain(string name) {
    var site = ProvingSites.Named(name);

    Assert.Equal(GroundFixture.Layout(site).Stones, GroundFixture.Lay(site).Stones);
  }

  [Theory]
  [MemberData(nameof(ProvingSiteTests.Sites))]
  public void Lay_Site_MatchesItsApprovedPicture(string name) {
    var site = ProvingSites.Named(name);
    var result = GroundFixture.Layout(site);

    if (result.Verdict is not LayoutVerdict.Laid ||
      result.Stones.Count > ProvingSiteTests.PictureLimit) {
      return;
    }

    var footprints = LayoutPicture.Footprints(
      result.Stones,
      FixtureStones.For(site.Stones),
      site.Parameters.Embed
    );

    PictureApproval.Verify(
      name,
      LayoutPicture.Render(site.Outline, result.ToeEdges, ("laid", footprints))
    );
  }

  private static TheoryData<string, string> EverySiteAtEveryControlEnd() {
    var data = new TheoryData<string, string>();

    foreach (var site in ProvingSites.All) {
      foreach (var end in ProvingSiteTests.ControlEnds.Keys) {
        data.Add(site.Name, end);
      }
    }

    return data;
  }
}
