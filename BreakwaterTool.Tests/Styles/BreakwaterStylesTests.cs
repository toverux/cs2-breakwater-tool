using System.Collections.Generic;
using System.Linq;
using BreakwaterTool.Layout;
using BreakwaterTool.Scenarios.Ground;
using BreakwaterTool.Styles;
using BreakwaterTool.Tests.Layout;
using Unity.Entities;
using Unity.Mathematics;
using Xunit;

namespace BreakwaterTool.Tests.Styles;

/// <summary>
/// The styles the tool offers: how each reads a look, as a save or another mod hands it over, and
/// what it lays.
/// </summary>
public sealed class BreakwaterStylesTests {
  private const string Later = "FromALaterBuild";

  private static readonly float2[] Revetment = [
    new(0f, 0f), new(40f, 0f), new(40f, 10f), new(0f, 10f)
  ];

  private static readonly FixtureHost Slope = new(static xz => 0.5f * xz.y);

  private static readonly Entity Stone = new() {
    Index = 7,
    Version = 1
  };

  public static TheoryData<string> Ids { get; } = [
    .. BreakwaterStyles.All.Select(static style => style.Id)
  ];

  [Fact]
  public void All_NamesEachStyleOnce_TheDefaultAmongThem() {
    var ids = BreakwaterStyles.All.Select(static style => style.Id).ToArray();

    Assert.Equal(ids.Distinct(), ids);
    Assert.Contains(BreakwaterStyles.DefaultId, ids);
    Assert.Same(BreakwaterStyles.Find(BreakwaterStyles.DefaultId), BreakwaterStyles.Default);
  }

  [Theory]
  [MemberData(nameof(BreakwaterStylesTests.Ids))]
  public void Controls_OfEveryStyle_KeepSomeUnderAdvanced(string id) {
    // The panel shows every style with an Advanced section, which the player looks for there.
    Assert.Contains(BreakwaterStyles.Find(id)!.Controls, static control => control.IsAdvanced);
  }

  [Theory]
  [MemberData(nameof(BreakwaterStylesTests.Ids))]
  public void Fit_AStylesDefaults_GivesThemBack(string id) {
    var defaults = BreakwaterStyles.Find(id)!.Defaults;

    Assert.Equal(defaults, BreakwaterStyles.Fit(defaults));
  }

  [Fact]
  public void Fit_AControlTheStyleDoesNotDeclare_DropsIt() {
    var look = BreakwaterStyles.Default.Defaults.With("Later", 3f);

    Assert.Equal(BreakwaterStyles.Default.Defaults, BreakwaterStyles.Fit(look));
  }

  [Fact]
  public void Fit_AMissingControl_TakesItsDefault() {
    var look = new BreakwaterLook {
      Controls = new Dictionary<string, float> {
        [RockArmour.Roughness] = 0.5f
      }
    };

    Assert.Equal(
      BreakwaterStyles.Default.Defaults.With(RockArmour.Roughness, 0.5f),
      BreakwaterStyles.Fit(look)
    );
  }

  [Theory]
  [InlineData(StyleDefinition.Density, 5f, 1f)]
  [InlineData(StyleDefinition.Density, 0f, 0.25f)]
  [InlineData(RockArmour.Depth, float.NegativeInfinity, 0.25f)]
  [InlineData(RockArmour.Roughness, float.PositiveInfinity, 1f)]
  public void Fit_AValueOutOfItsRange_TakesTheNearestEnd(string control, float value, float end) {
    var fitted = BreakwaterStyles.Fit(BreakwaterStyles.Default.Defaults.With(control, value));

    Assert.Equal(BreakwaterStyles.Default.Defaults.With(control, end), fitted);
  }

  [Fact]
  public void Fit_AValueThatIsNoNumber_TakesTheDefault() {
    var look = BreakwaterStyles.Default.Defaults.With(RockArmour.Depth, float.NaN);

    Assert.Equal(BreakwaterStyles.Default.Defaults, BreakwaterStyles.Fit(look));
  }

  [Theory]
  [InlineData(nameof(BreakwaterParameters.Layers), 1.6f, 2f)]
  [InlineData(nameof(BreakwaterParameters.Layers), 7f, 2f)]
  [InlineData(nameof(BreakwaterParameters.HasFlushEnds), 0.4f, 0f)]
  public void Fit_AChoiceOffItsOptions_TakesTheNearest(string control, float value, float option) {
    var fitted = BreakwaterStyles.Fit(CustomStyle.Definition.Defaults.With(control, value));

    Assert.Equal(option, fitted.Controls[control]);
  }

  [Fact]
  public void Fit_ALook_KeepsItsSeedAndTheStonesOnlyOfAStyleThatLaysThem() {
    var custom = BreakwaterLook.Custom([BreakwaterStylesTests.Stone]) with {
      Seed = 7
    };

    var curated = custom with {
      Style = RockArmour.Id
    };

    Assert.Equal(custom, BreakwaterStyles.Fit(custom));
    Assert.Empty(BreakwaterStyles.Fit(curated).StonePrefabs);
    Assert.Equal(7u, BreakwaterStyles.Fit(curated).Seed);
  }

  [Fact]
  public void Fit_AStyleThisBuildDoesNotKnow_KeepsTheLookAsStored() {
    var look = new BreakwaterLook {
      Style = BreakwaterStylesTests.Later,
      Controls = new Dictionary<string, float> {
        ["Later"] = float.NaN
      },
      Seed = 9,
      StonePrefabs = [BreakwaterStylesTests.Stone]
    };

    var fitted = BreakwaterStyles.Fit(look);

    Assert.Same(look, fitted);
    Assert.Null(BreakwaterStyles.Find(look.Style));
  }

  [Theory]
  [MemberData(nameof(BreakwaterStylesTests.Ids))]
  public void Lay_AStyleAtItsDefaults_LaysTheRevetment(string id) {
    var style = BreakwaterStyles.Find(id)!;

    // A style that lays its look's stones takes the fixture's boulders.
    var look = style.Stones is null
      ? style.Defaults with {
        StonePrefabs = FixtureStones.Catalog.Resolve([FixtureStones.Boulder])
      }
      : style.Defaults;

    var result = BreakwaterStylesTests.Lay(look);

    Assert.Equal(LayoutVerdict.Laid, result.Verdict);
    Assert.NotEmpty(result.Stones);
  }

  [Fact]
  public void Lay_AStyleThisBuildDoesNotKnow_LaysNothingAndSaysWhy() {
    var result = BreakwaterStylesTests.Lay(
      new BreakwaterLook {
        Style = BreakwaterStylesTests.Later
      }
    );

    Assert.Equal(LayoutVerdict.UnknownStyle, result.Verdict);
    Assert.Empty(result.Stones);
    Assert.NotNull(result.WhyNothing);
  }

  [Fact]
  public void ToCustom_ACuratedLook_LaysEveryStoneWhereItWas() {
    // Every control off its default, so that one Custom would read otherwise shows.
    var look = BreakwaterStyles.Default.Defaults
      .With(StyleDefinition.Density, 0.6f)
      .With(RockArmour.Roughness, 0.5f)
      .With(RockArmour.Variety, 0.8f)
      .With(RockArmour.Depth, 0.4f) with {
      Seed = 7
    };

    var custom = BreakwaterStyles.ToCustom(look, FixtureStones.Catalog);

    Assert.NotNull(custom);
    Assert.Equal(CustomStyle.Id, custom.Style);
    Assert.Equal(BreakwaterStyles.Default.Parameters(look), custom.Parameters);
    Assert.Equal(BreakwaterStylesTests.Lay(look).Stones, BreakwaterStylesTests.Lay(custom).Stones);
  }

  [Fact]
  public void ToCustom_ACustomLook_GivesItBack() {
    var look = BreakwaterLook.Custom(
      [BreakwaterStylesTests.Stone],
      BreakwaterParameters.Default with {
        Tumble = 0.35f,
        Seed = 3
      }
    );

    Assert.Equal(look, BreakwaterStyles.ToCustom(look, FixtureStones.Catalog));
  }

  [Fact]
  public void ToCustom_AStyleThisBuildDoesNotKnow_GivesNone() {
    var look = new BreakwaterLook {
      Style = BreakwaterStylesTests.Later
    };

    Assert.Null(BreakwaterStyles.ToCustom(look, FixtureStones.Catalog));
  }

  private static LayoutResult Lay(BreakwaterLook look) =>
    BreakwaterStyles.Lay(
      BreakwaterStylesTests.Revetment,
      look,
      FixtureStones.Catalog,
      BreakwaterStylesTests.Slope
    );
}
