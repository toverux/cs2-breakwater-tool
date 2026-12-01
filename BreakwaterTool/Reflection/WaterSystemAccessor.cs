#if DEBUG
using System;
using System.Reflection;
using Game.Simulation;

namespace BreakwaterTool.Reflection {
  /// <summary>
  /// The water system's copy of the water's highest surface, which the camera's height follows: the
  /// game reads it back from the GPU one tile of the map at a time, every few water steps.
  /// </summary>
  internal static class WaterSystemAccessor {
    private static readonly FieldInfo MaxHeightReaderField =
      typeof(WaterSystem).GetField(
        "m_maxHeightReader",
        BindingFlags.Instance | BindingFlags.NonPublic
      ) ??
      throw new MissingFieldException(nameof(WaterSystem), "m_maxHeightReader");

    // The reader's type is internal to the game: its members are found on the field's type.
    private static readonly PropertyInfo FullReadbackProperty =
      WaterSystemAccessor.MaxHeightReaderField.FieldType.GetProperty(
        "FullReadback",
        BindingFlags.Instance | BindingFlags.Public
      ) ??
      throw new MissingMemberException(
        WaterSystemAccessor.MaxHeightReaderField.FieldType.Name,
        "FullReadback"
      );

    private static readonly MethodInfo ExecuteReadBackMethod =
      WaterSystemAccessor.MaxHeightReaderField.FieldType.GetMethod(
        "ExecuteReadBack",
        BindingFlags.Instance | BindingFlags.Public,
        null,
        Type.EmptyTypes,
        null
      ) ??
      throw new MissingMethodException(
        WaterSystemAccessor.MaxHeightReaderField.FieldType.Name,
        "ExecuteReadBack"
      );

    // The public PendingReadback beside it is never written.
    private static readonly FieldInfo PendingReadbackField =
      WaterSystemAccessor.MaxHeightReaderField.FieldType.GetField(
        "m_PendingReadback",
        BindingFlags.Instance | BindingFlags.NonPublic
      ) ??
      throw new MissingFieldException(
        WaterSystemAccessor.MaxHeightReaderField.FieldType.Name,
        "m_PendingReadback"
      );

    extension(WaterSystem water) {
      /// <summary>
      /// Whether a readback of the highest surface is on its way: the game requests no other while
      /// one is.
      /// </summary>
      internal bool IsReadingMaxHeights =>
        (bool) WaterSystemAccessor.PendingReadbackField.GetValue(water.MaxHeightReader);

      private object MaxHeightReader =>
        WaterSystemAccessor.MaxHeightReaderField.GetValue(water);

      /// <summary>
      /// Requests a readback of the whole highest surface, which lands a few frames later; nothing
      /// is requested while another readback is on its way.
      /// </summary>
      internal void ReadAllMaxHeights() {
        var reader = water.MaxHeightReader;

        WaterSystemAccessor.FullReadbackProperty.SetValue(reader, true);
        WaterSystemAccessor.ExecuteReadBackMethod.Invoke(reader, null);
      }
    }
  }
}
#endif
