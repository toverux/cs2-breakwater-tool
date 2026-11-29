using System;
using Unity.Collections;
using Unity.Mathematics;

namespace BreakwaterTool.Layout;

/// <summary>
/// Places stones along a row's lines, a stone spacing apart, in a brick bond with the row below.
/// </summary>
internal struct RowSampler : IDisposable {
  /// <summary>
  /// Over how many stones from an end of its line the bond eases to a stone flush with the end.
  /// </summary>
  internal const int Ease = 4;

  /// <summary>
  /// How far back along its row a stone may shift, in stone spacings, to sit between two stones of
  /// the row below: enough to hold the bond where rows close up, too little to crowd them.
  /// </summary>
  private const float Pull = 0.22f;

  /// <summary>
  /// How far ahead it may, where rows fan out: less, since a wide joint shows the ground.
  /// </summary>
  private const float Stretch = 0.125f;

  /// <summary>
  /// How far ahead, in stone spacings, its place in the bond may be before a stone takes the one
  /// behind it instead: the row gains a stone, in place of wide joints.
  /// </summary>
  private const float Drift = 0.4f;

  /// <summary>
  /// How far each way along a line from a stone its direction is read, over as much again, in stone
  /// spacings: past the diagonal that cuts a corner of the line, a cell long.
  /// </summary>
  private const float Bend = 0.2f;

  /// <summary>
  /// The cosine of the turn between the directions read each way, under which a line has a corner.
  /// </summary>
  private const float Corner = 0.95f;

  /// <summary>
  /// How far past an end of its line a stone stands on the end, in stone spacings.
  /// </summary>
  private const float Past = 0.05f;

  // The distance between stones along a row.
  private readonly float spacing;

  // How far from a stone the two stones of the row below that it sits between may stand.
  private readonly float reach;

  // The outline whose square ends the open lines end flush with, a stone in from the edge in place
  // of one standing on it, when they do.
  private readonly Outline outline;

  private readonly bool isFlush;

  // [PERF] Asked per stone for the two it sits between, in place of every place of the row below
  // projected on the line.
  private SpatialIndex rowBelow;

  private NativeList<float2> near;

  // The lengths along a line of its places, and before an end was eased flush.
  private NativeList<float> lengths;

  private NativeList<float> plain;

  private NativeList<BondedPlace> places;

  private Walk walk;

  /// <param name="spacings">The distances between stones along a row, and between rows.</param>
  /// <param name="outline">The outline the rows are laid in.</param>
  /// <param name="isFlush">Whether an open line ends flush with a square end.</param>
  internal RowSampler(float2 spacings, Outline outline, bool isFlush, Allocator allocator) {
    this.spacing = spacings.x;
    this.reach = math.length(spacings.yx);
    this.outline = outline;
    this.isFlush = isFlush;
    this.rowBelow = new SpatialIndex(allocator);
    this.near = new NativeList<float2>(allocator);
    this.lengths = new NativeList<float>(allocator);
    this.plain = new NativeList<float>(allocator);
    this.places = new NativeList<BondedPlace>(allocator);
    this.walk = new Walk(allocator);
  }

  /// <summary>
  /// The places of a row, line after line, each with its place in the bond, where the row above
  /// bonds to it: where it stood before an end was eased flush. The list is the sampler's own, and
  /// the next call fills it again.
  /// </summary>
  /// <param name="lines">The lines the row follows.</param>
  /// <param name="below">The row below's places in the bond, empty for the first row.</param>
  /// <param name="phase">
  /// Where the first stone of an open line stands when no row below faces it, in stone spacings.
  /// </param>
  /// <param name="corners">
  /// Where the lines turn, if created: a place at each corner, along the side it turns from.
  /// </param>
  internal NativeList<BondedPlace> Place(
    in RowLines lines,
    NativeList<RowPlace> below,
    float phase,
    NativeList<RowPlace> corners
  ) {
    this.places.Clear();
    this.rowBelow.Clear(this.reach);

    foreach (var place in below) {
      this.rowBelow.Add(place.Position);
    }

    foreach (var line in lines.lines) {
      this.walk.Start(lines, line, RowSampler.Bend * this.spacing, below.Length == 0);

      if (this.walk.Length < this.spacing) {
        var lone = this.Lone(below);

        this.places.Add(new BondedPlace(lone, lone.Position));
      }
      else {
        this.Along(phase);
      }

      if (corners.IsCreated) {
        this.walk.Corners(this.spacing, corners);
      }
    }

    return this.places;
  }

  public void Dispose() {
    this.rowBelow.Dispose();
    this.near.Dispose();
    this.lengths.Dispose();
    this.plain.Dispose();
    this.places.Dispose();
    this.walk.Dispose();
  }

  /// <summary>
  /// Moves an open line's places so that its first or last stone, or both, lie half a step in from
  /// the line's end, the bond eased to each over the stones nearest it; a line too short to ease
  /// both ends apart takes its stones evenly between them.
  /// </summary>
  private static void Flush(
    NativeList<float> lengths,
    float length,
    float step,
    (bool First, bool Last) ends
  ) {
    if (ends is { First: true, Last: true } && lengths.Length < 2 * RowSampler.Ease) {
      var span = length - step;
      var joints = (int) math.round(span / step);

      // A joint never stretches past what the bond allows: a stone more closes it up.
      if (joints > 0 && span / joints > (1f + RowSampler.Stretch) * step) {
        joints++;
      }

      lengths.Clear();

      // A lone stone stands in the middle, as far from each end.
      if (joints == 0) {
        lengths.Add(0.5f * length);

        return;
      }

      for (var i = 0; i <= joints; i++) {
        lengths.Add((0.5f * step) + (i * span / joints));
      }

      return;
    }

    var first = ends.First ? (0.5f * step) - lengths[0] : 0f;
    var last = ends.Last ? length - (0.5f * step) - lengths[^1] : 0f;
    var ease = math.min(RowSampler.Ease, lengths.Length);

    for (var i = 0; i < ease; i++) {
      var share = (float) (ease - i) / ease;

      lengths[i] += first * share;
      lengths[lengths.Length - 1 - i] += last * share;
    }
  }

  /// <summary>
  /// The place in the middle of a line too short for two. A ring that short is about a cell of the
  /// field across, and runs as the grid does: its place takes the direction of the nearest below.
  /// </summary>
  private RowPlace Lone(NativeList<RowPlace> below) {
    if (!this.walk.IsClosed) {
      return this.walk.At(this.walk.Length / 2f);
    }

    var centre = this.walk.Centre();

    if (below.Length == 0) {
      return centre;
    }

    var nearest = below[0];
    var least = math.distancesq(nearest.Position, centre.Position);

    for (var i = 1; i < below.Length; i++) {
      var distance = math.distancesq(below[i].Position, centre.Position);

      if (distance < least) {
        nearest = below[i];
        least = distance;
      }
    }

    return centre with {
      Along = nearest.Along
    };
  }

  private void Along(float phase) {
    var step = this.walk.IsClosed
      ? this.walk.Length / math.round(this.walk.Length / this.spacing)
      : this.spacing;

    if (!this.TryStart(step, out var at)) {
      at = this.walk.IsClosed ? 0f : phase * step;
    }

    var end = this.walk.IsClosed ? at + this.walk.Length - (0.5f * step) : this.walk.Length;

    this.lengths.Clear();

    while (at <= end + (RowSampler.Past * step)) {
      this.lengths.Add(at);

      at += step;

      var shift = (this.TryShift(at, out var found) ? found : 0f) / step;

      at += step *
        (shift > RowSampler.Drift
          ? -RowSampler.Pull
          : math.clamp(shift, -RowSampler.Pull, RowSampler.Stretch));
    }

    this.plain.Clear();
    this.plain.AddRange(this.lengths.AsArray());

    if (this.isFlush && !this.walk.IsClosed) {
      RowSampler.Flush(
        this.lengths,
        this.walk.Length,
        step,
        (this.outline.IsSquareEnd(this.walk.At(0f)),
          this.outline.IsSquareEnd(this.walk.At(this.walk.Length)))
      );
    }

    // A line too short to ease its ends, re-spaced to another count of stones, has no plain place
    // per stone, so its places are their own bond; at its own count, each keeps its plain one.
    var isEased = this.plain.Length == this.lengths.Length;

    for (var i = 0; i < this.lengths.Length; i++) {
      var place = this.walk.At(this.lengths[i]);

      var bond = isEased && this.plain[i] != this.lengths[i]
        ? this.walk.At(this.plain[i]).Position
        : place.Position;

      this.places.Add(new BondedPlace(place, bond));
    }
  }

  /// <summary>
  /// Finds where a line's first stone stands, the bond continued back to the line's start, false
  /// where no row below faces the line.
  /// </summary>
  private bool TryStart(float step, out float start) {
    for (var at = 0f; at <= this.walk.Length; at += step) {
      if (this.TryShift(at, out var shift)) {
        start = at + shift - (math.floor(((at + shift) / step) + RowSampler.Past) * step);

        return true;
      }
    }

    start = 0f;

    return false;
  }

  /// <summary>
  /// Finds how far along a line from a length a stone is as far from one as from the other of the
  /// two stones of the row below it stands between. False past an end of that row, and where the
  /// two are not about a stone spacing apart.
  /// </summary>
  private bool TryShift(float at, out float shift) {
    var (point, along) = this.walk.On(at);
    var behind = (Length: float.MinValue, Offset: float2.zero);
    var ahead = (Length: float.MaxValue, Offset: float2.zero);

    this.rowBelow.Near(point, this.near);

    foreach (var place in this.near) {
      var offset = place - point;
      var length = math.dot(offset, along);

      // The row below is downhill, on the line's right.
      if ((along.x * offset.y) - (along.y * offset.x) > 0f) {
        continue;
      }

      if (length > 0f && length < ahead.Length) {
        ahead = (length, offset);
      }
      else if (length <= 0f && length > behind.Length) {
        behind = (length, offset);
      }
    }

    var gap = ahead.Length - behind.Length;
    var isBetween = gap > 0.5f * this.spacing && gap < 1.5f * this.spacing;

    shift = isBetween
      ? (math.lengthsq(ahead.Offset) - math.lengthsq(behind.Offset)) / (2f * gap)
      : 0f;

    return isBetween;
  }

  /// <summary>
  /// A line walked by its length.
  /// </summary>
  private struct Walk : IDisposable {
    // A closed line's points come back to its first.
    private NativeList<float2> points;

    // The length walked at each point.
    private NativeList<float> lengths;

    // The last segment found, where the next search starts.
    private int segment;

    // How far each way the line's direction is read, and over how much.
    private float bend;

    // Whether the line is of the first row, where a stone on a corner stands across the turn; past
    // it, such a stone follows the side of the corner it is on.
    private bool isFirstRow;

    internal Walk(Allocator allocator) {
      this.points = new NativeList<float2>(allocator);
      this.lengths = new NativeList<float>(allocator);
      this.segment = 0;
      this.bend = 0f;
      this.isFirstRow = false;
      this.IsClosed = false;
    }

    internal bool IsClosed { get; private set; }

    internal readonly float Length => this.lengths[^1];

    /// <summary>
    /// Walks a line from its start.
    /// </summary>
    internal void Start(in RowLines lines, RowLine line, float bend, bool isFirstRow) {
      this.points.Clear();
      this.lengths.Clear();
      this.segment = 0;
      this.bend = bend;
      this.isFirstRow = isFirstRow;
      this.IsClosed = line.IsClosed;

      for (var i = line.Start; i <= line.Last; i++) {
        this.points.Add(lines.points[i]);
      }

      if (line.IsClosed) {
        this.points.Add(lines.points[line.Start]);
      }

      this.lengths.Add(0f);

      for (var i = 1; i < this.points.Length; i++) {
        this.lengths.Add(this.lengths[i - 1] + math.distance(this.points[i - 1], this.points[i]));
      }
    }

    internal RowPlace At(float length) {
      var (point, side) = this.On(length);
      var ahead = this.Direction(length + this.bend);
      var behind = this.Direction(length - (2f * this.bend));
      var isCorner = math.dot(ahead, behind) < RowSampler.Corner;

      var along = isCorner && !this.isFirstRow
        ? math.dot(ahead, side) > math.dot(behind, side) ? ahead : behind
        : ahead + behind;

      // Past its ends, a short line has no direction to read either way.
      return new RowPlace(point, math.normalizesafe(along, side));
    }

    /// <summary>
    /// Adds a place at each corner of the line, the sharpest of the points that turn as a stone on
    /// a corner does, along the side it turns from, read a stone back: the line cuts a corner
    /// across a cell or two, which a read nearer would take.
    /// </summary>
    internal void Corners(float spacing, NativeList<RowPlace> corners) {
      // A closed line comes back to its first point, its last one.
      var last = this.points.Length - 2;
      var sharpest = (Turn: RowSampler.Corner, At: -1, Along: float2.zero);

      for (var k = this.IsClosed ? 0 : 1; k <= last; k++) {
        // Near an end of an open line, there is no direction to read on one side.
        if (!this.IsClosed &&
          (this.lengths[k] < 2f * this.bend || this.lengths[k] > this.Length - (2f * this.bend))) {
          continue;
        }

        var behind = this.Direction(this.lengths[k] - (2f * this.bend));
        var turn = math.dot(this.Direction(this.lengths[k] + this.bend), behind);

        if (turn < sharpest.Turn) {
          sharpest = (turn, k, this.Direction(this.lengths[k] - spacing));

          continue;
        }

        // A corner ends where its points stop turning.
        if (sharpest.At >= 0 && turn >= RowSampler.Corner) {
          corners.Add(new RowPlace(this.points[sharpest.At], sharpest.Along));

          sharpest = (RowSampler.Corner, -1, float2.zero);
        }
      }

      if (sharpest.At >= 0) {
        corners.Add(new RowPlace(this.points[sharpest.At], sharpest.Along));
      }
    }

    /// <summary>
    /// The middle of a closed line too short to hold a ring of stones, along the line's first side.
    /// </summary>
    internal RowPlace Centre() {
      var sum = float2.zero;

      for (var i = 0; i < this.points.Length - 1; i++) {
        sum += this.points[i];
      }

      return new RowPlace(sum / (this.points.Length - 1), this.On(0f).Side);
    }

    /// <summary>
    /// The point at a length, and the direction there of the line's side that holds it.
    /// </summary>
    internal (float2 Point, float2 Side) On(float length) {
      length = this.Within(length);

      var k = this.Segment(length);
      var side = (this.points[k + 1] - this.points[k]) / this.Span(k);

      return (this.points[k] + (side * (length - this.lengths[k])), side);
    }

    public void Dispose() {
      this.points.Dispose();
      this.lengths.Dispose();
    }

    /// <summary>
    /// The line's direction from a length on, none past an end of the line.
    /// </summary>
    private float2 Direction(float from) =>
      math.normalizesafe(this.Point(from + this.bend) - this.Point(from));

    private float2 Point(float length) {
      length = this.Within(length);

      var k = this.Segment(length);

      return math.lerp(
        this.points[k],
        this.points[k + 1],
        (length - this.lengths[k]) / this.Span(k)
      );
    }

    /// <summary>
    /// A length brought back on the line: round a closed one, to the end of an open one.
    /// </summary>
    private readonly float Within(float length) =>
      this.IsClosed
        ? length - (math.floor(length / this.Length) * this.Length)
        : math.clamp(length, 0f, this.Length);

    private readonly float Span(int at) => math.max(this.lengths[at + 1] - this.lengths[at], 1e-6f);

    /// <summary>
    /// The segment that holds a length.
    /// </summary>
    private int Segment(float length) {
      // [PERF] From the last one found, in place of a search of the line: the lengths asked for
      // mostly grow or stay near.
      while (this.segment > 0 && length < this.lengths[this.segment]) {
        this.segment--;
      }

      while (this.segment < this.points.Length - 2 && length >= this.lengths[this.segment + 1]) {
        this.segment++;
      }

      return this.segment;
    }
  }
}
