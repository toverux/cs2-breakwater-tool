using System;
using Unity.Collections;
using Unity.Mathematics;
using Random = Unity.Mathematics.Random;

namespace BreakwaterTool.Layout;

internal partial struct LayoutWork {
  /// <summary>
  /// The rows of one layout and the stones they hold so far.
  /// </summary>
  private struct Builder<THeights> : IDisposable where THeights : struct, IHeights {
    /// <summary>
    /// The distance on the ground, round a stone, over which its tilt is read.
    /// </summary>
    private const float TiltReach = 1.5f;

    /// <summary>
    /// How near two stones of one layer may be placed, as a share of the smaller of the stone and
    /// row spacings: where rows from two sides meet, it keeps the stones of one from lying on the
    /// other's.
    /// </summary>
    private const float LeastGap = 2f / 3f;

    /// <summary>
    /// How near two stones of one layer may lie, as a share of the smaller of the stone and row
    /// spacings, once each is off its place by the irregularity.
    /// </summary>
    private const float LeastApart = 0.5f;

    private LayoutWork work;

    // The game's heights are sampled by reference, which a readonly field would copy at each read.
    #pragma warning disable IDE0044
    private THeights heights;
    #pragma warning restore IDE0044

    // Every random draw of the layout, in a fixed order, hence a single mutable stream.
    private Random random;

    private ToeField field;

    private RowSampler sampler;

    private PlaceGrid taken;

    private RowLines toe;

    private RowLines lines;

    // The row below's places in the bond, and the row's being laid.
    private NativeList<RowPlace> below;

    private NativeList<RowPlace> bonds;

    // The places a row, its closing or a layer's holes lay stones on.
    private NativeList<RowPlace> laid;

    private NativeList<RowPlace> corners;

    private int rowCount;

    internal Builder(LayoutWork work, THeights heights) {
      this.work = work;
      this.heights = heights;
      this.random = new Random(math.max(1u, (work.settings.Seed * 7919u) + 1u));
      this.field = new ToeField(work.outline, work.grid, work.distances, Allocator.Temp);

      this.sampler = new RowSampler(
        work.settings.Spacings,
        work.outline,
        work.settings.IsFlush,
        Allocator.Temp
      );

      this.taken = new PlaceGrid(Allocator.Temp);
      this.toe = new RowLines(Allocator.Temp);
      this.lines = new RowLines(Allocator.Temp);
      this.below = new NativeList<RowPlace>(Allocator.Temp);
      this.bonds = new NativeList<RowPlace>(Allocator.Temp);
      this.laid = new NativeList<RowPlace>(Allocator.Temp);
      this.corners = new NativeList<RowPlace>(Allocator.Temp);
      this.rowCount = 0;
    }

    private readonly LayoutSettings Settings => this.work.settings;

    private readonly float StoneSpacing => this.Settings.Spacings.x;

    private readonly float RowSpacing => this.Settings.Spacings.y;

    /// <summary>
    /// How far the barest spot of an even bond is from its stones: the radius of the circle through
    /// three of them.
    /// </summary>
    private readonly float Room =>
      ((0.25f * this.StoneSpacing * this.StoneSpacing) + (this.RowSpacing * this.RowSpacing)) /
      math.max(2f * this.RowSpacing, this.StoneSpacing);

    internal void Lay() {
      this.ToeLines();

      for (var layer = 0; layer < this.Settings.Layers; layer++) {
        this.LayRows(layer);
      }

      this.work.rows.Value = this.rowCount;
    }

    public void Dispose() {
      this.field.Dispose();
      this.sampler.Dispose();
      this.taken.Dispose();
      this.toe.Dispose();
      this.lines.Dispose();
      this.below.Dispose();
      this.bonds.Dispose();
      this.laid.Dispose();
      this.corners.Dispose();
    }

    /// <summary>
    /// The toe as lines: each run of consecutive toe edges, open, or the whole outline, closed,
    /// when every edge is toe.
    /// </summary>
    private void ToeLines() {
      var points = this.work.outline.Points;
      var isToe = this.work.outline.Toe;
      var start = isToe.IndexOf(false);

      if (start < 0) {
        this.toe.points.AddRange(points);
        this.toe.lines.Add(new RowLine(0, points.Length, true));

        return;
      }

      // Start after an edge off the toe, so that no run wraps round the start.
      var run = -1;

      for (var k = 1; k <= points.Length; k++) {
        var i = (start + k) % points.Length;

        if (!isToe[i]) {
          this.EndRun(ref run);

          continue;
        }

        if (run < 0) {
          run = this.toe.points.Length;
          this.toe.points.Add(points[i]);
        }

        this.toe.points.Add(points[(i + 1) % points.Length]);
      }

      this.EndRun(ref run);
    }

    private void EndRun(ref int run) {
      if (run >= 0) {
        this.toe.lines.Add(new RowLine(run, this.toe.points.Length - run, false));
      }

      run = -1;
    }

    /// <summary>
    /// Lays a layer's rows, the first on the toe, until none is left.
    /// </summary>
    private void LayRows(int layer) {
      // A second layer sits half a row and half a stone off the first.
      var shift = layer * 0.5f;
      var level = shift * this.RowSpacing;
      var gap = this.Gap(this.RowSpacing);

      this.taken.Clear(gap, this.Room);
      this.below.Clear();

      // Past the guard the layout is refused anyway: an outline that crosses itself misleads the
      // estimate, which nets its lobes' areas.
      while (level <= this.field.Highest && this.work.stones.Length <= BreakwaterLayout.Guard) {
        // The toe's own row is laid however short its lines are.
        if (level > 0f) {
          this.field.Contours(level, ref this.lines);
          this.DropSlivers();
        }

        this.laid.Clear();
        this.bonds.Clear();
        this.corners.Clear();

        var rowLines = level > 0f ? this.lines : this.toe;

        var places = this.sampler.Place(rowLines, this.below, shift, this.corners);

        foreach (var (place, bond) in places) {
          if (this.taken.TryTake(place, gap)) {
            this.laid.Add(place);
            this.bonds.Add(
              place with {
                Position = bond
              }
            );
          }
        }

        // At an edge off the toe, the roomiest spot is on the edge itself, and a stone there would
        // stand half outside: the rows end there anyway, as at the crest.
        foreach (var corner in this.corners) {
          if (this.work.outline.OffToeDistance(corner.Position) >=
            math.max(this.StoneSpacing, this.RowSpacing)) {
            this.taken.Watch(corner);
          }
        }

        this.rowCount += this.laid.Length > 0 ? 1 : 0;

        // Rows one spacing apart on the slope: closer seen from above where it is steeper.
        var rise = this.RowSpacing * math.max(0.5f, this.Emit(layer));

        this.Close(level, rise);
        this.Emit(layer);

        level += rise;

        (this.below, this.bonds) = (this.bonds, this.below);
      }

      this.taken.TakeHoles(this.work.outline, this.laid);
      this.Emit(layer);
    }

    /// <summary>
    /// The least distance between two places, seen from above, where rows are a distance apart.
    /// </summary>
    private readonly float Gap(float rows) =>
      Builder<THeights>.LeastGap * math.min(this.StoneSpacing, rows);

    /// <summary>
    /// Drops from a row's lines the pieces of row too short for two stones that the outline ends
    /// just above: the stone such a piece would hold stands over the crest.
    /// </summary>
    private void DropSlivers() {
      var count = 0;

      for (var i = 0; i < this.lines.lines.Length; i++) {
        var line = this.lines.lines[i];

        var isSliver = !line.IsClosed &&
          this.lines.Length(line) < this.StoneSpacing &&
          this.field.EndsUphill(
            (this.lines.points[line.Start] + this.lines.points[line.Last]) * 0.5f,
            0.25f * this.RowSpacing
          );

        if (!isSliver) {
          this.lines.lines[count++] = line;
        }
      }

      this.lines.lines.Resize(count, NativeArrayOptions.UninitializedMemory);
    }

    /// <summary>
    /// Puts into the laid places those that close the row with the one on the other side of the
    /// spine, where the next rows would come too near each other: on the spine when it is within a
    /// rise, otherwise on either side of it, as far from each other as from their rows. The closing
    /// lines bond to the row's places in the bond.
    /// </summary>
    private void Close(float level, float rise) {
      this.laid.Clear();

      var least = this.ClosingGap(rise);

      // Past the gap, so that the next row finds room on the spine where this one leaves it open.
      var reach = 1.7f * rise;

      // Off the row, whose own line may be the toe, where the field folds too, and low enough for
      // its line to stay clear of the spine.
      var start = math.max(0.25f * rise, this.field.LowestWhole - level);

      // [PERF] No line is traced where no sides meet, in place of a climb from each place.
      if (!this.field.HasFold(level + start, level + reach)) {
        return;
      }

      this.field.Contours(level + start, ref this.lines);

      foreach (var (place, _) in this.sampler.Place(this.lines, this.bonds, 0f, default)) {
        if (!this.field.TryClimb(place.Position, reach - start, out var spine)) {
          continue;
        }

        var climb = math.distance(place.Position, spine);
        var height = start + climb;

        var closing = place with {
          Position = height <= rise
            ? spine
            : math.lerp(place.Position, spine, ((2f / 3f * height) - start) / climb)
        };

        // Where the outline bends in, it can pass between the row and the spine.
        if (this.work.outline.Contains(closing.Position) && this.taken.TryTake(closing, least)) {
          this.laid.Add(closing);
        }
      }
    }

    /// <summary>
    /// The least distance between a closing place and the others: the rows' gap where they rise
    /// less, as they come closer near the spine; but as far as keeps two stones off their places no
    /// nearer than <see cref="LeastApart"/>, and at most the rows' own gap.
    /// </summary>
    // Off their places by the default irregularity at most: past it, the player asked for disorder,
    // and the spine would show the ground where a closing place is refused.
    private readonly float ClosingGap(float rise) {
      var offPlace = this.Settings.ClosingIrregularity * this.StoneSpacing;

      var apart = (Builder<THeights>.LeastApart * math.min(this.StoneSpacing, this.RowSpacing)) +
        (2f * math.SQRT2 * offPlace);

      return math.max(this.Gap(rise), math.min(apart, this.Gap(this.RowSpacing)));
    }

    /// <summary>
    /// Lays a stone on each laid place, and returns the mean cosine of their slope, 1 for none.
    /// </summary>
    private float Emit(int layer) {
      if (this.laid.Length == 0) {
        return 1f;
      }

      var kept = this.work.kept;
      var rowShape = kept[this.random.NextInt(kept.Length)];
      var cosines = 0f;

      foreach (var (place, direction) in this.laid) {
        var shape = this.random.NextFloat() < this.Settings.Mixing
          ? kept[this.random.NextInt(kept.Length)]
          : rowShape;

        var xz = place +
          (this.random.NextFloat2(-1f, 1f) *
            this.Settings.Irregularity *
            this.StoneSpacing);

        var floor = this.heights.HeightAt(xz);
        var normal = this.Normal(xz);

        cosines += normal.y;

        var along = new float3(direction.x, 0f, direction.y);

        var up = math.normalize(
          math.lerp(new float3(0f, 1f, 0f), normal, this.Settings.FollowSlope)
        );

        var x = math.normalizesafe(along - (math.dot(along, up) * up), new float3(1f, 0f, 0f));
        var frame = quaternion.LookRotationSafe(math.cross(x, up), up);

        // Half the stones turned round, for variety without breaking the row.
        var turn = this.random.NextFloat(-this.Settings.TurnJitter, this.Settings.TurnJitter);

        var yaw = math.radians(turn) +
          (this.random.NextBool() ? math.PI : 0f) +
          (this.Settings.IsLongAxisAcross ? math.PI / 2f : 0f);

        var laidFrame = math.mul(frame, quaternion.RotateY(yaw));

        // The footprint's centre on the place, not the prefab's pivot.
        var stone = this.work.shapes[shape];
        var offset = math.rotate(laidFrame, new float3(stone.Centre.x, 0f, stone.Centre.y));
        var byBottom = floor - (this.Settings.Embed * stone.Height) - stone.MinY;
        var byTop = floor + ((1f - this.Settings.Embed) * this.Settings.MeanHeight) - stone.MaxY;

        var position = new float3(
          xz.x - offset.x,
          math.lerp(byBottom, byTop, this.Settings.LevelTops) -
          (layer * this.Settings.UnderLayerDepth * this.Settings.MeanHeight),
          xz.y - offset.z
        );

        var rotation = math.mul(laidFrame, quaternion.RotateY(stone.Angle));

        if (this.Settings.Tumble > 0f) {
          // About a random axis through the place on the ground, drawn only when tumbling, so that
          // a laid breakwater's stones do not depend on this parameter.
          var tumble = quaternion.AxisAngle(
            this.random.NextFloat3Direction(),
            this.random.NextFloat(-1f, 1f) * this.Settings.Tumble * math.PI
          );

          var pivot = new float3(xz.x, floor, xz.y);

          position = pivot + math.rotate(tumble, position - pivot);
          rotation = math.mul(tumble, rotation);
        }

        this.work.stones.Add(new LaidStone(shape, position, rotation));
      }

      return cosines / this.laid.Length;
    }

    /// <summary>
    /// The terrain's unit normal at a point, read over <see cref="TiltReach"/> each way.
    /// </summary>
    private float3 Normal(float2 xz) {
      var dx = new float2(Builder<THeights>.TiltReach, 0f);
      var dz = new float2(0f, Builder<THeights>.TiltReach);

      return math.normalize(
        new float3(
          (this.heights.HeightAt(xz - dx) - this.heights.HeightAt(xz + dx)) /
          (2f * Builder<THeights>.TiltReach),
          1f,
          (this.heights.HeightAt(xz - dz) - this.heights.HeightAt(xz + dz)) /
          (2f * Builder<THeights>.TiltReach)
        )
      );
    }
  }
}
