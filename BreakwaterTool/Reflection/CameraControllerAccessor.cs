#if DEBUG
using System;
using System.Reflection;
using Game;

namespace BreakwaterTool.Reflection;

/// <summary>
/// The game's camera controller, whose pivot follows the water's highest surface under it, or the
/// ground without water.
/// </summary>
internal static class CameraControllerAccessor {
  private static readonly FieldInfo MoveSmoothingField =
    typeof(CameraController).GetField(
      "m_MoveSmoothing",
      BindingFlags.Instance | BindingFlags.NonPublic
    ) ??
    throw new MissingFieldException(nameof(CameraController), "m_MoveSmoothing");

  extension(CameraController controller) {
    /// <summary>
    /// The share of its own height the pivot keeps each frame, the rest taken from the surface
    /// under it: 1 holds the height the pivot was set to.
    /// </summary>
    internal float MoveSmoothing {
      get => (float) CameraControllerAccessor.MoveSmoothingField.GetValue(controller);
      set => CameraControllerAccessor.MoveSmoothingField.SetValue(controller, value);
    }
  }
}
#endif
