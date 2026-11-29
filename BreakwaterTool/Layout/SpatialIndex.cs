using System;
using Unity.Collections;
using Unity.Mathematics;

namespace BreakwaterTool.Layout;

/// <summary>
/// Points, to find the ones within a reach of a point.
/// </summary>
internal struct SpatialIndex : IDisposable {
  /// <summary>
  /// How many hashed cells an emptied index starts with.
  /// </summary>
  private const int FirstSlots = 256;

  private NativeList<float2> points;

  // [PERF] A cell's points chained through arrays, in place of a dictionary of lists.
  private NativeList<int> nexts;

  // Per hashed cell, its last point's number, and nothing at 0; grown as points are added, the
  // first slots in use of a buffer kept from one use of the index to the next.
  private NativeList<int> heads;

  private int slots;

  private float reach;

  // The reach round a point spans two cells along x, and two along z.
  private float cell;

  internal SpatialIndex(Allocator allocator) {
    this.points = new NativeList<float2>(allocator);
    this.nexts = new NativeList<int>(allocator);
    this.heads = new NativeList<int>(SpatialIndex.FirstSlots, allocator);
    this.slots = 0;
    this.reach = 0f;
    this.cell = 0f;
  }

  internal readonly NativeList<float2> Points => this.points;

  /// <summary>
  /// Empties the index, for points to find within a reach.
  /// </summary>
  internal void Clear(float reach) {
    this.reach = reach;
    this.cell = 2f * reach;
    this.points.Clear();
    this.nexts.Clear();
    this.Empty(SpatialIndex.FirstSlots);
  }

  internal void Add(float2 point) {
    if (this.points.Length * 2 > this.slots) {
      this.Empty(this.slots * 4);

      for (var i = 0; i < this.points.Length; i++) {
        this.Link(i);
      }
    }

    this.points.Add(point);
    this.nexts.Add(0);
    this.Link(this.points.Length - 1);
  }

  /// <summary>
  /// Puts into a list the points within the reach of a point; one may come twice, where two cells
  /// share a hash.
  /// </summary>
  internal readonly void Near(float2 point, NativeList<float2> near) {
    var x = this.Column(point.x - this.reach);
    var z = this.Column(point.y - this.reach);

    near.Clear();

    for (var k = 0; k < 4; k++) {
      var number = this.heads[this.Slot(x + (k & 1), z + (k >> 1))];

      while (number > 0) {
        var found = this.points[number - 1];

        if (math.distancesq(found, point) < this.reach * this.reach) {
          near.Add(found);
        }

        number = this.nexts[number - 1];
      }
    }
  }

  public void Dispose() {
    this.points.Dispose();
    this.nexts.Dispose();
    this.heads.Dispose();
  }

  /// <summary>
  /// Takes a number of slots, all empty.
  /// </summary>
  private void Empty(int slots) {
    this.slots = slots;

    if (this.heads.Length < slots) {
      this.heads.Resize(slots, NativeArrayOptions.UninitializedMemory);
    }

    for (var i = 0; i < slots; i++) {
      this.heads[i] = 0;
    }
  }

  private void Link(int index) {
    var point = this.points[index];
    var slot = this.Slot(this.Column(point.x), this.Column(point.y));

    this.nexts[index] = this.heads[slot];
    this.heads[slot] = index + 1;
  }

  private readonly int Column(float coordinate) => (int) math.floor(coordinate / this.cell);

  private readonly int Slot(int x, int z) =>
    (int) ((uint) ((x * 73856093) ^ (z * 19349663)) & (uint) (this.slots - 1));
}
