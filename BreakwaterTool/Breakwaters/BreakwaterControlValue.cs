using Colossal.Serialization.Entities;
using Unity.Collections;
using Unity.Entities;

namespace BreakwaterTool.Breakwaters;

/// <summary>
/// The value of one control of a breakwater's style, by the control's id: a breakwater holds one
/// for each control its style declared when it was last laid.
/// </summary>
[InternalBufferCapacity(0)]
internal struct BreakwaterControlValue(string control, float value)
  : IBufferElementData, ISerializable {
  private const int FormatVersion = 1;

  public FixedString64Bytes control = BreakwaterRecord.Text(control);

  public float value = value;

  public readonly void Serialize<TWriter>(TWriter writer) where TWriter : IWriter {
    writer.Write(BreakwaterControlValue.FormatVersion);
    writer.Write(this.control.ToString());
    writer.Write(this.value);
  }

  public void Deserialize<TReader>(TReader reader) where TReader : IReader {
    reader.Read(out int _);
    reader.Read(out string controlId);
    reader.Read(out this.value);

    this.control = BreakwaterRecord.Text(controlId);
  }
}
