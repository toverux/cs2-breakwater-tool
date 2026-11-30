using System.Linq;
using System.Reflection;
using BreakwaterTool.Styles;
using Xunit;

namespace BreakwaterTool.Tests.Styles;

/// <summary>
/// Custom, whose controls are the layout's parameters under their own names.
/// </summary>
public sealed class CustomStyleTests {
  /// <summary>
  /// Every parameter off its default, the numbers no float holds exactly among them.
  /// </summary>
  private static readonly BreakwaterParameters Unusual = new() {
    Density = 2.37f,
    Embed = 0.61f,
    Irregularity = 0.07f,
    Seed = 4_000_000_000,
    RowRatio = 0.83f,
    LevelTops = 0.31f,
    IsLongAxisAcross = true,
    FollowSlope = 0.72f,
    TurnJitter = 12.5f,
    SizeTolerance = 0.21f,
    Mixing = 0.43f,
    Layers = 2,
    UnderLayerDepth = 0.53f,
    Tumble = 0.11f,
    ToeShare = 0.33f,
    LevelHeight = 3.1f,
    ToeCarry = 41f,
    HasFlushEnds = false
  };

  [Fact]
  public void Controls_NameEveryParameterButTheSeed() {
    // A parameter added to the layout takes a control here, or no Custom look can set it.
    var parameters = typeof(BreakwaterParameters)
      .GetProperties(BindingFlags.Public | BindingFlags.Instance)
      .Where(static property => property.SetMethod is { IsPublic: true })
      .Select(static property => property.Name)
      .Except([nameof(BreakwaterParameters.Seed)]);

    Assert.Equal(
      parameters.Order(),
      CustomStyle.Definition.Controls.Select(static control => control.Id).Order()
    );

    Assert.Null(CustomStyle.Definition.Stones);
  }

  [Fact]
  public void Controls_ThatShowOnlyWithAnother_NameAControlOfTheStyle() {
    Assert.All(
      CustomStyle.Definition.Controls.Where(static control => control.Needs is not null),
      static control => Assert.NotNull(CustomStyle.Definition.Control(control.Needs!.Value.Control))
    );
  }

  [Fact]
  public void Parameters_AtItsDefaults_AreTheLayoutsDefaults() {
    Assert.Equal(BreakwaterParameters.Default, CustomStyle.Definition.Defaults.Parameters);
  }

  [Fact]
  public void Parameters_OfACustomLook_AreThoseItWasMadeOf() {
    var look = BreakwaterLook.Custom([], CustomStyleTests.Unusual);

    Assert.Equal(CustomStyleTests.Unusual, look.Parameters);
    Assert.Equal(CustomStyleTests.Unusual.Seed, look.Seed);
  }

  [Fact]
  public void Parameters_OutOfTheRangeTheLayoutHoldsIn_AreBroughtBackIntoIt() {
    var look = BreakwaterLook.Custom(
      [],
      BreakwaterParameters.Default with {
        Density = 0f,
        RowRatio = 1e30f,
        Embed = float.NaN,
        Layers = 3,
        TurnJitter = -5f
      }
    );

    Assert.Equal(
      BreakwaterParameters.Default with {
        Density = 0.01f,
        RowRatio = 100f,
        Layers = 2,
        TurnJitter = 0f
      },
      look.Parameters
    );
  }

  [Fact]
  public void Parameters_OfALookOfAnotherStyle_AreNone() {
    Assert.Null(BreakwaterStyles.Default.Defaults.Parameters);
  }
}
