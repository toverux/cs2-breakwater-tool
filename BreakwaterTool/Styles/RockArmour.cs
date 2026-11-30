using System.Collections.Generic;
using Unity.Mathematics;

namespace BreakwaterTool.Styles;

/// <summary>
/// Rock armour, the default style: the game's own boulders in courses, each stone between two of
/// the row below, the look the judges and the user approved.
/// </summary>
internal static class RockArmour {
  internal const string Id = "RockArmour";

  /// <summary>
  /// How loosely the stones are laid, from even courses at 0 to rock turned and tipped at 1.
  /// </summary>
  internal const string Roughness = "Roughness";

  /// <summary>
  /// How many of a row's stones are drawn at random, from one stone shape a row at 0 to every stone
  /// at 1.
  /// </summary>
  internal const string Variety = "Variety";

  /// <summary>
  /// How deep the stones sit, as the share of their height under the ground.
  /// </summary>
  internal const string Depth = "Depth";

  /// <summary>
  /// How far the stones tilt with the ground, from upright at 0.
  /// </summary>
  internal const string Slope = "Slope";

  // Written before the definition, which reads them: static fields are set in the order they are
  // written.
  private static readonly BreakwaterParameters Coursed = BreakwaterParameters.Default;

  // The roughest look whose stones keep their spacing on every outline tried: a rougher one, or one
  // tipping more, lays two tall stones too close.
  private static readonly BreakwaterParameters Rough = RockArmour.Coursed with {
    TurnJitter = 45f,
    Irregularity = 0.05f,
    LevelTops = 0f,
    Tumble = 0.03f
  };

  internal static StyleDefinition Definition { get; } = StyleDefinition.Curated(
    RockArmour.Id,
    ["BoulderRandom01"],
    [
      StyleControl.Slider(RockArmour.Roughness, (0f, 1f), 0f, 0.05f),
      StyleControl.Slider(RockArmour.Variety, (0f, 1f), RockArmour.Coursed.Mixing, 0.05f),
      StyleControl.Slider(RockArmour.Depth, (0.25f, 0.75f), RockArmour.Coursed.Embed, 0.05f),
      StyleControl.Slider(RockArmour.Slope, (0f, 1f), RockArmour.Coursed.FollowSlope, 0.05f)
        .Advanced()
    ],
    RockArmour.Tune
  );

  private static BreakwaterParameters Tune(IReadOnlyDictionary<string, float> values) {
    var roughness = values[RockArmour.Roughness];
    var coursed = RockArmour.Coursed;
    var rough = RockArmour.Rough;

    return coursed with {
      TurnJitter = math.lerp(coursed.TurnJitter, rough.TurnJitter, roughness),
      Irregularity = math.lerp(coursed.Irregularity, rough.Irregularity, roughness),
      LevelTops = math.lerp(coursed.LevelTops, rough.LevelTops, roughness),
      Tumble = math.lerp(coursed.Tumble, rough.Tumble, roughness),
      Mixing = values[RockArmour.Variety],
      Embed = values[RockArmour.Depth],
      FollowSlope = values[RockArmour.Slope]
    };
  }
}
