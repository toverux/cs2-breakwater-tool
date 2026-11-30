using System.Collections.Generic;
using BreakwaterTool.Styles;
using Xunit;

namespace BreakwaterTool.Tests.Styles;

/// <summary>
/// The look as the settings keep it from a session to the next, which a player can edit and another
/// build may have written.
/// </summary>
public sealed class LookTextTests {
  public static TheoryData<string> Looks { get; } = ["curated", "custom", "bare"];

  [Theory]
  [MemberData(nameof(LookTextTests.Looks))]
  public void Read_WhatWasWritten_IsEqual(string which) {
    var look = which switch {
      "curated" => BreakwaterStyles.Default.Defaults.With(RockArmour.Roughness, 0.35f) with {
        Seed = 4_000_000_000
      },
      // Numbers no float holds exactly.
      "custom" => BreakwaterLook.Custom(
        [],
        BreakwaterParameters.Default with {
          Density = 2.37f,
          Irregularity = 0.07f,
          IsLongAxisAcross = true
        }
      ),
      _ => new BreakwaterLook {
        Style = "Bare"
      }
    };

    string[] stones = which is "custom" ? ["StaticObjectPrefab:Boulder01", "Other:Rock"] : [];

    var read = LookText.Read(LookText.Write(look, stones));

    Assert.NotNull(read);
    Assert.Equal(look, read.Value.Look);
    Assert.Equal(stones, read.Value.Stones);
  }

  [Theory]
  [InlineData("")]
  [InlineData("  ")]
  [InlineData("|Density=1|3|Boulder")]
  public void Read_ATextThatNamesNoStyle_GivesNone(string text) => Assert.Null(LookText.Read(text));

  [Fact]
  public void Read_ATextOfAStyleAlone_LeavesTheRestAtTheLooksDefaults() {
    var read = LookText.Read("RockArmour");

    Assert.NotNull(read);

    Assert.Equal(
      new BreakwaterLook {
        Style = RockArmour.Id
      },
      read.Value.Look
    );

    Assert.Empty(read.Value.Stones);
  }

  [Fact]
  public void Read_ATextEditedByHand_KeepsWhatItCanAndFitsToItsStyle() {
    // A text an older or a newer version wrote, or one edited by hand.
    var read = LookText.Read(
      " RockArmour |Bogus;Density=x; Roughness = 0.5 ;Later=3;Depth=2;Variety=0.5=1|-4|a,,b|more"
    );

    Assert.NotNull(read);

    Assert.Equal(
      BreakwaterStyles.Default.Defaults
        .With(RockArmour.Roughness, 0.5f)
        .With(RockArmour.Depth, 0.75f),
      BreakwaterStyles.Fit(read.Value.Look)
    );

    Assert.Equal(["a", "b"], read.Value.Stones);
  }

  [Fact]
  public void ReadControls_WhatWasWritten_IsEqual() {
    var controls = new Dictionary<string, float> {
      ["One"] = 0.1f,
      ["Two"] = -2.5e-7f,
      ["Three"] = 180f
    };

    Assert.Equal(controls, LookText.ReadControls(LookText.WriteControls(controls)));
  }
}
