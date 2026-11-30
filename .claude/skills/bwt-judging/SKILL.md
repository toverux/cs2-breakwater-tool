---
name: bwt-judging
description: Judge a breakwater look by two agent judges, a player and an engineer, who score pictures shot in the game. Use when a curated style or a layout change must pass the finish line, when running a judging round or measuring the judges' noise, when showing the user looks or a control's ends side by side, or when a round's shots, reports or scores fail.
---

# Judging a look

A **look** is what a breakwater is laid with: a style and its control values, and in the Custom style its stones too.
A curated style ships when its look passes **the gate** below, then the user's own look in the game.
The judges are agents that open the pictures and nothing else; a **round** shoots every look it holds on the seven judged sites, from the same cameras, on two seeds, and has each judge score each look per site out of 10.

## The gate

- **The bar**: both judges' means over the seven sites at 8 or more.
- **The noise**: before a style's first candidate round, the baseline is judged in two rounds, with candidates beside it. Per judge, the noise is the larger of two gaps: between the baseline's means in the two rounds, and between the means of two looks of one round that the judge's reports name the same layout. A gain counts only when it exceeds it. Two means alone can agree by chance, and understate it. Write each judge's noise into the style's notes, where its later rounds read it.
- **Read within the round**: a score depends on the looks beside it, so read each look against its own round's baseline, never against another round's scores.
- **The guards**, which a look fails whatever its score: a site more than half a point under the baseline on that site, for either judge; a site that either judge reads as patched or cluttered where that judge reads the baseline clean. A fault the baseline shares is the baseline's: `scores.md` shows every reading, the baseline's too.
- **Held twice**: a look at the bar is judged once more, with the baseline, on two other seeds and under a new round name, which shuffles anew. It goes to the user only when it holds the bar both times. One that misses it the second time stays a candidate at the mean of its two rounds, and that round counts as one with no gain.
- **A stall**: after two rounds in a row with no gain past the noise, the loop stops and brings the user its best candidate with its scores.
- **A style with no baseline**, as Tetrapods: its noise comes from its first candidate judged twice, the half-point guard does not apply, a look fails the reads guard on any site a judge reads patched or cluttered, and its second round runs without a baseline.

## The baseline

The look as it was before the curated styles, by value: the Custom style on the vanilla boulders, each of its controls, the layout's parameters, at its value of then.
A round lists it as its first look, as it stands below; `score` reads a first look named `baseline` as the baseline, and a round whose first look has another name as all candidates.

```json
{
  "name": "baseline",
  "style": "Custom",
  "stones": "BoulderRandom01",
  "controls": "Density=1.9047620296478271;Embed=0.5;Irregularity=0.03;RowRatio=0.933333337;LevelTops=0.5;IsLongAxisAcross=0;FollowSlope=1;TurnJitter=6;SizeTolerance=0.15;Mixing=0.3;Layers=1;UnderLayerDepth=0.4;Tumble=0;ToeShare=0.4;LevelHeight=2;ToeCarry=0;HasFlushEnds=0"
}
```

A layout parameter added later joins this text at the value that lays the baseline as before: the round fails a look named `baseline` that leaves a control of its style out.

## A candidate

- Ask the user's taste before building on the judges' fault list: a fault the judges name can be the look the user wants.
- Try a geometry candidate off-engine first: a throwaway probe test lays the judged sites as a round lays them, by the round's look rather than each proving site's own, writes their pictures and checks the invariants. Only a candidate that changes the picture goes to a round.
- A candidate changes one setting against the reference, so that a gain names its cause.

## A round

1. Make the round's folder, `$CSII_USERDATAPATH/ModsData/BreakwaterTool/Judging/<round>/`, and write its `round.json`: `{"seeds": [...], "looks": [...]}`, the baseline first, then the candidates, three looks in all at most.
   A look names its `style` by id and gives its `controls` as `Control=value` pairs separated by semicolons, read over the style's defaults, `""` for the defaults themselves; a Custom look also lists its `stones`, prefab names separated by commas. The round fails a look whose `controls` hold a pair its style does not take as written: a name that is no control of the style, or a value outside its control's range. The seed of each take overrides the look's.
   Each round takes two seeds past the highest that any round under `Judging/` used.
2. Deploy a Debug build of the code the looks need: `stop` the game, then `mise build`.
3. Shoot: the `cs2-dev` `test` tool with `mod` `BreakwaterTool` and `category` `2097152`, the judging round's own (`ScenarioRegistry.JudgingCategory`).
   It shoots every pending round, a folder with a `round.json` and no `shots.json`, so several rounds go in one boot.
   A round is shot when its shoot passes every check: every look laid each site, and each shot's camera looked at its aim.
   A round that failed one stays pending, with no `shots.json`: fix its `round.json` or the cause, and shoot again.
   Rounds shoot dry, the sea set under the sea floor, since the game drew the water in some shots and not in others: a judge asking to see the stones in water names that limit, not a placement fault, and a move to wet shots means measuring the noise again (#18).
4. `mise judging:compose <round>` deals the pictures into the round's `judges/` folders, one per agent, and prints them with their site counts.
   It deals only the looks that change at least 1 % of one view's pixels against the baseline's, and prints each look it leaves out: the judges can only return noise on a look they cannot see.
   A look left out goes back to its author, never to the judges: a smaller change of the same rule shows no better.
   A look that changes the stone count redraws every stone after the change, so it passes however small its rule: before spawning judges, open its close views beside the baseline's on a site where its rule acts, and take it back to its author where they show the same placement there.
5. Spawn one judge agent per folder, as [judges.md](judges.md) says.
6. Save each agent's final message, as it stands, to the round's `reports/<agent>.md`, the agent being the folder's name, then `mise judging:score <round>`.
   It writes `scores.md`: each look's score per site and judge, the means, and what the guards found.
7. Write the round into the work's notes: its scores table, its reading against the gate, on the sites each look's rule changes as well as on the means, and what it kept and dropped, with why.

At the loop's end, a stall or a look that held the bar twice, show the user its last round: `mise judging:sheets <round> <look>=<label>...`, the baseline first, draws one sheet per site into the round's `sheets/`, the looks side by side in the judges' views, each judge's verdict under each; send them before the user's look in the game.

A round is six judge agents, three per judge, each with three pictures per look of each of its sites, and about two minutes of shooting per look at the game's capped frame rate.

## A taste round

A setting that is a matter of taste is a control candidate, and a fault every judge names becomes a rule.
Every control a style declares goes to the user at both of its ends, and so does every control candidate the work met, the weaker ones too: the user picks from all of them by their look, never from a list the agent filtered.

1. Write its `round.json` as a round's, on one seed, its looks the default then each end of each control over the default, as many as it takes: a taste round has no judges, so neither `compose` nor the three looks of a judged round apply.
2. Shoot it, then draw one sheet per control: `mise judging:sheets <round> --across <control> <look>=<label>...`, each end in turn. A sheet holds a row per site, and per look its whole and close views with its stone count.
3. Send the sheets to the user, each control with its range and why a weaker one looks weaker.
