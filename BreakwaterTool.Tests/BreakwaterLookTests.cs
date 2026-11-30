using System.Collections.Generic;
using Unity.Entities;
using Xunit;

namespace BreakwaterTool.Tests;

public sealed class BreakwaterLookTests {
  private static readonly Entity Stone = new() {
    Index = 7,
    Version = 1
  };

  private static BreakwaterLook Look =>
    new() {
      Style = "Any",
      Controls = new Dictionary<string, float> {
        ["One"] = 1f,
        ["Two"] = 2f
      },
      Seed = 3,
      StonePrefabs = [BreakwaterLookTests.Stone]
    };

  [Fact]
  public void Equals_LooksHoldingTheSameValues_AreEqual() {
    var other = new BreakwaterLook {
      Style = "Any",
      Controls = new Dictionary<string, float> {
        ["Two"] = 2f,
        ["One"] = 1f
      },
      Seed = 3,
      StonePrefabs = [BreakwaterLookTests.Stone]
    };

    Assert.Equal(BreakwaterLookTests.Look, other);
    Assert.Equal(BreakwaterLookTests.Look.GetHashCode(), other.GetHashCode());
  }

  [Fact]
  public void Equals_LooksThatDifferByOneThing_AreNot() {
    var look = BreakwaterLookTests.Look;

    BreakwaterLook[] others = [
      look with {
        Style = "Other"
      },
      look with {
        Seed = 4
      },
      look with {
        StonePrefabs = []
      },
      look.With("One", 1.5f),
      look.With("Three", 3f),
      look with {
        Controls = new Dictionary<string, float> {
          ["One"] = 1f,
          ["Three"] = 2f
        }
      }
    ];

    Assert.All(others, other => Assert.NotEqual(look, other));
  }

  [Fact]
  public void With_AControl_SetsItOnACopy() {
    var look = BreakwaterLookTests.Look;
    var changed = look.With("One", 5f);

    Assert.Equal(5f, changed.Controls["One"]);
    Assert.Equal(2f, changed.Controls["Two"]);
    Assert.Equal(1f, look.Controls["One"]);
  }
}
