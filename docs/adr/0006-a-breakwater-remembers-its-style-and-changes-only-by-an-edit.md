---
date: 2026-11-30
status: accepted
area: breakwater tool
---

# A breakwater remembers its style, and changes only by an edit

## Context

This record replaces ADR 0002, whose record held the layout's parameters and never a style's name. Breakwater styles made the style the player's choice: curated styles that name their stones and declare a few controls, and Custom, whose controls are every layout parameter and which alone takes a choice of stones. The forces 0002 weighed still hold:

- A preview state with an Apply step, as vanilla tools have: a breakwater would exist only once applied, and its preview would be lost to another tool, as the prototype's was.
- A live preview of the stones during a drag: placing tens of thousands of protected stones takes the game many frames, so a re-lay on each pointer move stalls it. The user dropped it.
- A breakwater laid again on its own, at a load, a pick or a terrain change: a mod update would reshuffle every city's breakwaters, and a terrain edit would move stones the player had accepted.

The record's content was the live choice: the parameters a style resolves to, as 0002 kept them, or the style's id and the control values the player set.

## Decision

Closing the outline creates the breakwater, and each finished gesture, control change or stone change lays it again for real, with no preview state and no `Temp` pipeline. The record holds the style's id and that style's control values, and Custom's stones beside them. A lay the player asks for, an edit, Reshuffle or Fit to terrain, lays in this build's tuning of the style; nothing else lays a breakwater: not a load, not a pick, not a terrain change.

The mod improves a style's tuning across releases with no change to the save format, and a player reaches it by editing. A player who wants a breakwater's look fixed switches it to Custom, which writes out the parameters and stones the style resolves to, and pins them.

## Consequences

- A city keeps its breakwaters exactly as laid across mod updates; a new tuning reaches a breakwater only when its player edits it.
- A style's id and its controls' ids never change once released: the saves hold them.
- A breakwater of a style the build does not know, or one written by a later build, loads with its look as saved and its stones, and refuses a lay until the player chooses a style this build lists.
- Every edit is real, so Revert is the way back: it restores the look and stones a breakwater had when picked.
- A drag shows the outline only; the stones follow on release.
- Stones stay where they were laid when the ground moves under them, until the player fits the breakwater again.
