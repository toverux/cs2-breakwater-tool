---
date: 2026-11-23
area: BreakwaterTool/Layout
symptoms:
  - 'stones out of the brick bond at the seams where rows meet past a crease of the toe'
  - "a few stones turned against each other past a toe run's free end"
  - 'a few stones stacked out of the bond where three or more toe runs meet'
  - 'notches where rows end at an edge off the toe'
  - 'joints stacked in a column behind the end stones of rows that end flush'
  - "ground showing where a flushed row's eased stones meet its plain ones"
  - 'a whole site redrawn by a rule that adds or drops one stone'
  - 'a column of closing stones across the courses where a spine steps down a row'
  - 'a smooth outline on a slope taken as toe all round, its crest included'
tags: [layout, brick-bond, toe, rows, fans, flush-ends, closing, random-draw, judging]
---

# Layout defects whose obvious fix fails

## Problem

Rows are contours of the toe's distance field: they bend at the toe's creases and wrap round the free end of a toe run. Both places invite a local fix; the fixes below were measured or weighed, and left.
A row that ends square on an edge off the toe ends flush with it, its bond eased over its last `RowSampler.Ease` stones, and the judges read faults there too.

## What didn't work

- **Cutting rows where they turn past 35°**, so each arm of a crease starts in bond. Its theory reads right from `RowSampler.Along`, that the phase carried round the corner breaks the bond, and measures wrong: seam breaks over the sweep went only from 1914 to 1862, and the cuts left holes of 1.45 to 1.52 rooms, past the bare-ground bound.
- **A minimum turning radius for the toe field at free ends.** It reshapes the field at every free end, moves every picture that has one, and opens a new hole case. It waits for a design shown better first.
- **Retuning the sampler's constants**: Stretch 0.2 cut picked-toe failures from 36 to 27 and raised automatic toes to 11.4 % of their stones off the bond.
- **Stretching joints in fans**, which buys the bond with wider joints that show the ground, for little: a stone steps at most 1 + `RowSampler.Stretch` spacings ahead, so the stones a fan forces fall only to 1/(1 + stretch) of their count.
- **`Gap(RowSpacing)` for closing stones**, which reopens the spine `Lay_Strip_LaysNoTwoRowsFarApart` pins.
- **A closing margin past the default irregularity**, which opens ridges to 1.46 rooms.
- **Easing a flush over 8 stones in place of 4**, against the stacked joints behind a flush end: it lapped less at noise's edge, and added 24 to 27 stones on jetty and bend through the bond of the rows above (before the plain bond). It leaves the end stone where it stands and moves the stone behind it by 7/8 of the end's correction in place of 3/4, so the joint between them stacks tighter.
- **Flushing only the ends that meet their edge at more than 60°** (`Outline.IsSquareEnd`, kept to spare aslant ends): it decides which ends flush, not where the joint behind the end stone falls, so every square end still stacks.
- **Alternating a long and a short closer**, the engineers' fix from n7 to h1: the props hold no stone half as long. Weighed, untried.
- **Chinking**, small rocks (`RockRandom01`) laid into every spot farther than a share of a room from any boulder (rock armour, n3): 1000 to 3500 stones more a site, for at most 0.22 % of a close view's pixels, the rocks hidden under the boulders.
- **Denser placement**, `Density` 2.3 over the bare-ground default of 1.905 (n1, n2): the judges read it as a cluttered carpet.
- **Random placement**, any prop at any turn (`Mixing` 1, `TurnJitter` 45), then tilted with unlevelled tops (n4): every site read cluttered, ground showing through windows and stones on edge riding each other, while every judge ranked the courses first.
- **Quoins**, a stone on each corner of a row, along the other side than the row below's, against the open joint down a crest (n5): no gain past the judges' noise, and a guard failed on `jetty`.
- **Carrying the toe 60° in place of 30°** (`ToeCarry` 60, n7): `user-hook`'s high inner side joins the toe and its rows cross the slope, read as pell-mell (the engineer 1.5 down), and `lympia` loses 1.0 and 0.5.
- **A fillet**, the toe field blurred over a row spacing so rows round where two sides meet (n8): it opens a hole to the grass on `level` that the off-engine bare-ground bound passes, and over two spacings leaves ground on `lympia` and `level`.

## Root cause

The free-end jam is an accepted limit: past a toe run's free end the rows wrap the end point, and the first arcs are tighter than a stone is long, so their few stones turn against each other.

Where three or more toe runs meet, their rows collide from every side and a few stones stack out of the bond, with no hole: an accepted limit. Closing the rows at the junction, as `Close` does on a spine, was weighed and dropped untried.
Where rows end at an edge off the toe they leave notches, which a fill would straddle: left by eye.
A stone turned 45° at the foot of `jetty`'s spine is left by eye too; its cause is unknown.

The toe the tool picks is carried edge after edge (`ToeCarry`), with no bound on the turns it adds up nor on the height it reaches, so an outline whose every turn is within `ToeCarry` takes the toe all round: a circle of 13 points or more on a slope, at the defaults, is toe on every edge, its crest included, and its rows ring it across the slope. An accepted limit: the carry is the rule as judged and approved, and a bound on it is a new look for a judging round. The player picks the toe edges by hand, or lays such an outline with `ToeCarry` 0.

Behind a flush end the joints stack, an accepted limit while the stones are of one size. The flush parks every row's end stone half a step in from the edge and eases the bond to it over `RowSampler.Ease` stones, so the joint behind the end stone moves by a quarter of the end's correction from row to row, where a bond moves it half a step. Only a stone half as long, every other row, breaks the column, and the props hold none. A longer ease stacks the joint tighter; a shorter one widens the eased joints, which already show ground at the band's inner end (next paragraph).

The layout draws every stone from one random stream, so a rule that adds or drops one stone redraws every stone after it: a judged difference between two looks can be a draw. Check which stones a look moves and which it only redraws (the same place, another prop, offset and turn) before reading a cause into the judges' words.

On `user-hook` the judges read the shipped look patched where the baseline reads clean (n9, h1), from two causes, both the flush's (`ToeCarry` lays the baseline's stones there):

- The easing band shows ground where its eased stones meet the plain ones, 16 to 17 m in from the hook's edges off the toe. Laid without random offsets, the close view's window holds 40 spots over 1.05 rooms inside the band against the baseline's 29, and 12 outside it in both; its worst spot goes from 1.15 to 1.18 rooms. Over 24 seeds it holds 9.3 spots over 1.1 rooms against 4.3, more on 23 seeds of 24.
- The flush lays one closing stone fewer (1745 to 1744), so about 380 stones at the baseline's places are redrawn, 181 of the close view's 412.

Of the five holes the h1 engineer names, the two high in the view sit at the band's inner end and the three lower ones among redrawn stones. Two rules would hold on every outline, each moving every approved picture once, on the roadmap in this order: each row drawing from its own stream, keyed by the seed and the row, so a rule that adds or drops a stone redraws its own row only (#19); then the hole search watching each flushed line's first eased joint as it watches a row's corners, so a joint left over 1.1 rooms takes a stone (#20).

On `lympia` the column of round stones the judges name in the shipped look (h1, seed 21) is the spine's closing, a limit the baseline shares: a bounded look found no rule of the shipped look that makes it. Where the band narrows at its shoulder, the spine steps from row 5's closing stones to row 4's, which stand on either side of it there, and three of them line up in a file across the courses, a hole fill beside it. The baseline lays the same file there, since the toe and its field are the same in both looks near the shoulder. `ToeCarry` joins two edges at the root to the toe, the nearer 70 m off, which starts the toe row elsewhere, so every row's stones move along it and every draw changes. Seed 21 drew the file as Boulder06, Boulder06 and Boulder08, the one draw of four the judges read as a column. The new phase also leaves the spine a little more room: 1.13 rooms at worst against 1.10, laid without offsets, and over 24 seeds the close view's ground under no stone, each taken as the ellipse inscribed in its footprint, grows from 0.05 to 0.27 m² on average. Whether the round look comes from those props or from their turns needs the meshes, which the fixture lacks.
