using System;
using Unity.Collections;
using Unity.Mathematics;

namespace BreakwaterTool.Layout;

/// <summary>
/// The places of a layer: the ones taken, the ones refused for standing too near them, and the
/// corners of its rows.
/// </summary>
internal struct PlaceGrid : IDisposable {
  /// <summary>
  /// The room that makes a spot a hole, in rooms of the even bond: enough over it that a row a
  /// little off the bond holds none.
  /// </summary>
  private const float Hole = 1.1f;

  /// <summary>
  /// How far round a place watched the taken ones are read, in rooms: to a room and a half past the
  /// spots weighed.
  /// </summary>
  private const float Sight = 2.5f;

  /// <summary>
  /// How many spots round a place watched are weighed.
  /// </summary>
  private const int SpotCount = 48;

  /// <summary>
  /// The turn, in radians, from one spot of a spiral to the next that spreads them evenly.
  /// </summary>
  private const float GoldenAngle = 2.3999632f;

  // The spots weighed, from the place watched, in rooms: a spiral that fills a circle of one.
  // [PERF] Placed once a layout, in place of round each place watched.
  private readonly NativeArray<float2> spots;

  private SpatialIndex taken;

  // [PERF] Its own index for the holes, which reaches farther, in place of a far reach for every
  // place taken.
  private SpatialIndex sight;

  // Where holes are looked for: round the refused places and the corners of the rows.
  private NativeList<RowPlace> watched;

  private NativeList<float2> near;

  // The most room between the places of an even bond: how far from them its barest spot is.
  private float room;

  internal PlaceGrid(Allocator allocator) {
    this.spots = new NativeArray<float2>(PlaceGrid.SpotCount, allocator);
    this.taken = new SpatialIndex(allocator);
    this.sight = new SpatialIndex(allocator);
    this.watched = new NativeList<RowPlace>(allocator);
    this.near = new NativeList<float2>(allocator);
    this.room = 0f;

    for (var i = 0; i < PlaceGrid.SpotCount; i++) {
      math.sincos(i * PlaceGrid.GoldenAngle, out var sin, out var cos);

      this.spots[i] = math.sqrt((i + 0.5f) / PlaceGrid.SpotCount) * new float2(cos, sin);
    }
  }

  /// <summary>
  /// Empties the grid for a layer.
  /// </summary>
  /// <param name="gap">The most that two places may have to be apart.</param>
  /// <param name="room">
  /// The most room between the places of an even bond: how far from them its barest spot is.
  /// </param>
  internal void Clear(float gap, float room) {
    this.taken.Clear(gap);
    this.watched.Clear();
    this.room = room;
  }

  /// <summary>
  /// Takes a place, unless one already taken is nearer than a distance, a gap at most, which leaves
  /// it refused.
  /// </summary>
  internal bool TryTake(RowPlace place, float least) {
    this.taken.Near(place.Position, this.near);

    if (this.SquaredRoom(place.Position) < least * least) {
      this.watched.Add(place);

      return false;
    }

    this.taken.Add(place.Position);

    return true;
  }

  /// <summary>
  /// Looks for a hole round a row's corner too, where the row turns: rows that meet at a mitre can
  /// leave one with no place refused.
  /// </summary>
  internal void Watch(RowPlace corner) => this.watched.Add(corner);

  /// <summary>
  /// Puts into a list the roomiest spot round each refused place and corner that is a hole: rows
  /// that meet at an angle leave one beside the places they lose.
  /// </summary>
  internal void TakeHoles(Outline outline, NativeList<RowPlace> holes) {
    holes.Clear();

    if (this.watched.Length == 0) {
      return;
    }

    this.sight.Clear(PlaceGrid.Sight * this.room);

    foreach (var point in this.taken.Points) {
      this.sight.Add(point);
    }

    foreach (var place in this.watched) {
      // [PERF] Read once for all the spots round the place, in place of once a spot.
      this.sight.Near(place.Position, this.near);

      if (!this.TryHoleBy(place.Position, outline, out var hole)) {
        continue;
      }

      this.sight.Add(hole);

      holes.Add(
        place with {
          Position = hole
        }
      );
    }
  }

  public void Dispose() {
    this.spots.Dispose();
    this.taken.Dispose();
    this.sight.Dispose();
    this.watched.Dispose();
    this.near.Dispose();
  }

  /// <summary>
  /// Finds the hole with the most room within a room of a point, in the outline, from the places
  /// read round it.
  /// </summary>
  private readonly bool TryHoleBy(float2 point, Outline outline, out float2 hole) {
    var isFound = false;
    var most = PlaceGrid.Hole * PlaceGrid.Hole * this.room * this.room;

    hole = point;

    foreach (var offset in this.spots) {
      var spot = point + (this.room * offset);
      var spotRoom = this.SquaredRoom(spot);

      if (spotRoom > most && outline.Contains(spot)) {
        hole = spot;
        most = spotRoom;
        isFound = true;
      }
    }

    return isFound;
  }

  /// <summary>
  /// How far from a point the nearest of the places read is, squared.
  /// </summary>
  private readonly float SquaredRoom(float2 point) {
    var nearest = float.PositiveInfinity;

    foreach (var place in this.near) {
      nearest = math.min(nearest, math.distancesq(place, point));
    }

    return nearest;
  }
}
