using Colossal.Serialization.Entities;
using Unity.Collections;
using Unity.Entities;

namespace BreakwaterTool.Breakwaters;

/// <summary>
/// A breakwater: its style and its seed, its protection, whether its toe is picked by hand, and the
/// ground its stones were laid on, on an entity of its own that also holds its outline
/// (<see cref="BreakwaterVertex"/>), its style's control values
/// (<see cref="BreakwaterControlValue"/>), and, in the Custom style, its stone choice
/// (<see cref="BreakwaterStonePrefab"/>).
/// It holds nothing of what its style resolves them to, so a style retuned by a later release
/// reaches it at its next lay.
/// Its stones point at it through their <see cref="StoneLink"/>; it lists none of them.
/// </summary>
internal struct BreakwaterRecord : IComponentData, ISerializable {
  private const int FormatVersion = 1;

  /// <summary>
  /// The style's id, which another build of the mod may not know.
  /// </summary>
  public FixedString64Bytes style;

  public uint seed;

  public StoneProtectionKind protection;

  /// <summary>
  /// Whether the toe is the edges flagged in the outline, in place of the layout's own choice.
  /// </summary>
  public bool isToeByHand;

  /// <summary>
  /// The hash of the ground the stones were laid on (<see cref="GroundHash"/>).
  /// </summary>
  public ulong groundHash;

  internal BreakwaterRecord(BreakwaterState state) {
    this.style = BreakwaterRecord.Text(state.Look.Style);
    this.seed = state.Look.Seed;
    this.protection = state.Protection;
    this.isToeByHand = state.Toe is not null;
    this.groundHash = state.GroundHash;
  }

  /// <summary>
  /// An id as a record holds it. One too long for it, which no build writes, is cut short, and
  /// names no style.
  /// </summary>
  internal static FixedString64Bytes Text(string id) {
    var text = default(FixedString64Bytes);

    text.CopyFromTruncated(id);

    return text;
  }

  public readonly void Serialize<TWriter>(TWriter writer) where TWriter : IWriter {
    writer.Write(BreakwaterRecord.FormatVersion);
    writer.Write(this.style.ToString());
    writer.Write(this.seed);
    writer.Write((byte) this.protection);
    writer.Write(this.isToeByHand);
    writer.Write(this.groundHash);
  }

  public void Deserialize<TReader>(TReader reader) where TReader : IReader {
    // Version 1 is the only format yet: a later one branches on it here.
    reader.Read(out int _);
    reader.Read(out string styleId);
    reader.Read(out this.seed);
    reader.Read(out byte protectionByte);
    reader.Read(out this.isToeByHand);
    reader.Read(out this.groundHash);

    this.style = BreakwaterRecord.Text(styleId);
    this.protection = (StoneProtectionKind) protectionByte;
  }
}
