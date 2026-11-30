using System.Linq;
using BreakwaterTool.Styles;
using Xunit;

namespace BreakwaterTool.Tests.Styles;

/// <summary>
/// Rock armour's controls, and what each moves of the layout.
/// </summary>
public sealed class RockArmourTests {
  private static StyleDefinition Style => RockArmour.Definition;

  [Fact]
  public void Controls_AreItsOwn_InThePanelsOrder() {
    // Saved with every breakwater of the style: an id here never changes once released.
    Assert.Equal(
      ["Density", "Roughness", "Variety", "Depth", "Slope"],
      RockArmourTests.Style.Controls.Select(static control => control.Id)
    );

    Assert.Equal(["BoulderRandom01"], RockArmourTests.Style.Stones);
  }

  [Fact]
  public void Parameters_AtItsDefaults_AreTheApprovedLook() {
    Assert.Equal(
      BreakwaterParameters.Default,
      RockArmourTests.Style.Parameters(RockArmourTests.Style.Defaults)
    );
  }

  [Fact]
  public void Parameters_AtItsRoughest_TurnAndTipTheStones() {
    var look = RockArmourTests.Style.Defaults.With(RockArmour.Roughness, 1f);

    Assert.Equal(
      BreakwaterParameters.Default with {
        TurnJitter = 45f,
        Irregularity = 0.05f,
        LevelTops = 0f,
        Tumble = 0.03f
      },
      RockArmourTests.Style.Parameters(look)
    );
  }

  [Fact]
  public void Parameters_OfTheOtherControls_MoveOneParameterEach() {
    var look = RockArmourTests.Style.Defaults
      .With(StyleDefinition.Density, 0.25f)
      .With(RockArmour.Variety, 1f)
      .With(RockArmour.Depth, 0.75f)
      .With(RockArmour.Slope, 0f) with {
      Seed = 42
    };

    Assert.Equal(
      BreakwaterParameters.Default with {
        Density = 0.25f * BreakwaterParameters.Default.Density,
        Mixing = 1f,
        Embed = 0.75f,
        FollowSlope = 0f,
        Seed = 42
      },
      RockArmourTests.Style.Parameters(look)
    );
  }

  [Fact]
  public void Parameters_OfALookNotFittedYet_AreThoseOfTheFittedOne() {
    // Density above the style's own would show ground a curated style promises to cover.
    var look = RockArmourTests.Style.Defaults.With(StyleDefinition.Density, 3f).With("Later", 1f);

    Assert.Equal(BreakwaterParameters.Default, RockArmourTests.Style.Parameters(look));
  }
}
