using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace BreakwaterTool.Styles;

/// <summary>
/// Custom: any stones, which its player chooses, laid by every parameter of the layout, each a
/// control under the parameter's own name; the seed, which every look holds, is none.
/// It promises nothing of the look, and no later tuning of another style reaches it.
/// </summary>
internal static class CustomStyle {
  internal const string Id = "Custom";

  // [PERF] Resolved once, in place of a lookup by name at each read or write.
  // Written before the definition, which reads them: static fields are set in the order they are
  // written.
  private static readonly Dictionary<string, PropertyInfo> Properties =
    typeof(BreakwaterParameters)
      .GetProperties(BindingFlags.Public | BindingFlags.Instance)
      .Where(static property =>
        property.SetMethod is { IsPublic: true } &&
        property.Name is not nameof(BreakwaterParameters.Seed)
      )
      .ToDictionary(static property => property.Name);

  /// <summary>
  /// The style, its controls in the panel's order. Each takes the range in which the layout's
  /// arithmetic holds, the stone spacings within a hundred footprints, and its slider shows the
  /// part of it a player uses.
  /// </summary>
  internal static StyleDefinition Definition { get; } = new(
    CustomStyle.Id,
    null,
    [
      CustomStyle.Slider(nameof(BreakwaterParameters.Density), (0.01f, 100f), 0.05f)
        .Shown(0.5f, 4f),
      CustomStyle.Slider(nameof(BreakwaterParameters.Embed), (0f, 1f), 0.05f).Shown(0f, 0.9f),
      CustomStyle.Slider(nameof(BreakwaterParameters.Irregularity), (0f, 1f), 0.01f)
        .Shown(0f, 0.5f),
      CustomStyle.Slider(nameof(BreakwaterParameters.RowRatio), (0.01f, 100f), 0.01f)
        .Shown(0.5f, 2f)
        .Advanced(),
      CustomStyle.Slider(nameof(BreakwaterParameters.TurnJitter), (0f, 180f), 1f)
        .In(ControlUnit.Degrees)
        .Advanced(),
      CustomStyle.Slider(nameof(BreakwaterParameters.Mixing), (0f, 1f), 0.05f).Advanced(),
      CustomStyle.Slider(nameof(BreakwaterParameters.SizeTolerance), (0f, 100f), 0.05f)
        .Shown(0f, 5f)
        .Advanced(),
      CustomStyle.Slider(nameof(BreakwaterParameters.LevelTops), (0f, 1f), 0.05f).Advanced(),
      CustomStyle.Slider(nameof(BreakwaterParameters.FollowSlope), (0f, 1f), 0.05f).Advanced(),
      // Shown for stones dumped, which the placement choice sets.
      CustomStyle.Slider(nameof(BreakwaterParameters.Tumble), (0f, 1f), 0.05f)
        .Shown(0.05f, 1f)
        .Advanced()
        .When(nameof(BreakwaterParameters.Tumble), 0f),
      CustomStyle.Choice(
          nameof(BreakwaterParameters.IsLongAxisAcross),
          ("Along", 0f),
          ("Across", 1f)
        )
        .Advanced(),
      CustomStyle.Choice(nameof(BreakwaterParameters.Layers), ("One", 1f), ("Two", 2f))
        .Advanced(),
      CustomStyle.Slider(nameof(BreakwaterParameters.UnderLayerDepth), (0f, 1f), 0.05f)
        .Advanced()
        .When(nameof(BreakwaterParameters.Layers), 1f),
      CustomStyle.Slider(nameof(BreakwaterParameters.ToeShare), (0f, 1f), 0.05f).Advanced(),
      CustomStyle.Slider(nameof(BreakwaterParameters.LevelHeight), (0f, 1000f), 0.5f)
        .In(ControlUnit.Metres)
        .Shown(0f, 20f)
        .Advanced(),
      CustomStyle.Slider(nameof(BreakwaterParameters.ToeCarry), (0f, 180f), 5f)
        .In(ControlUnit.Degrees)
        .Shown(0f, 90f)
        .Advanced(),
      CustomStyle.Choice(nameof(BreakwaterParameters.HasFlushEnds), ("Off", 0f), ("On", 1f))
        .Advanced()
    ],
    CustomStyle.Parameters
  );

  /// <summary>
  /// The layout parameters as Custom's control values, a flag as 0 or 1.
  /// </summary>
  internal static Dictionary<string, float> Values(BreakwaterParameters parameters) =>
    CustomStyle.Properties.ToDictionary(
      static pair => pair.Key,
      pair => CustomStyle.Read(pair.Value, parameters)
    );

  /// <summary>
  /// The layout parameters a value of each of Custom's controls gives.
  /// </summary>
  private static BreakwaterParameters Parameters(IReadOnlyDictionary<string, float> values) {
    var parameters = BreakwaterParameters.Default with {
    };

    foreach (var (name, property) in CustomStyle.Properties) {
      // An init accessor is a setter to reflection, and the copy is not shared yet.
      property.SetValue(
        parameters,
        property.PropertyType == typeof(bool)
          ? values[name] != 0f
          : Convert.ChangeType(values[name], property.PropertyType, CultureInfo.InvariantCulture)
      );
    }

    return parameters;
  }

  private static StyleControl Slider(string parameter, (float Min, float Max) range, float step) =>
    StyleControl.Slider(parameter, range, CustomStyle.Default(parameter), step);

  private static StyleControl Choice(string parameter, params (string Id, float Value)[] options) =>
    StyleControl.Choice(
      parameter,
      CustomStyle.Default(parameter),
      [.. options.Select(static option => new ControlOption(option.Id, option.Value))]
    );

  private static float Default(string parameter) =>
    CustomStyle.Read(CustomStyle.Properties[parameter], BreakwaterParameters.Default);

  private static float Read(PropertyInfo property, BreakwaterParameters parameters) =>
    Convert.ToSingle(property.GetValue(parameters), CultureInfo.InvariantCulture);
}
