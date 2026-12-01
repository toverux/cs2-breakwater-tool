---
date: 2026-12-01
status: accepted
area: breakwater tool
---

# An edit past the stone limit is kept and lays no stone

## Context

The layout lays nothing past 20,000 stones, a limit kept because a re-lay that large stalls the game and 128,000 small props crashed it in the prototype. An edit of a picked breakwater whose layout passed it was refused: the breakwater kept its stones and look, and the reason went to the cursor's tooltip, which the game draws only over the city. A stone chosen in Find It or the asset menu, or a slider moved in the panel, then seemed to do nothing. A small stone alone passes the limit where it would not beside a bigger one, so a choice the player was building stopped at its first stone. Removing the last stone already kept the change and left the breakwater with none.

## Decision

An edit of a picked breakwater whose layout passes the limit is kept, as any other: the record takes the look and the outline, the breakwater's stones are removed, and it lays none. While it holds none for that reason the panel says so, with the limit, after the edit and at each later pick, which reads the layout's estimate without laying. The fail sound marks the edit that passes the limit, not each slider value past it. The next edit under the limit lays the stones again.

Drawing a breakwater keeps the refusal: an outline over the limit stays drawn, unclosed, for the player to shrink.

## Consequences

- A breakwater kept past the limit is saved with its look and no stone, as one emptied of stones is.
- Edits refused for other reasons, a style this build does not know or Anarchy missing, still change nothing, their reason in the panel.
- An edit through `BreakwaterApi` past the limit is refused and changes nothing. So is the switch to Custom of a picked breakwater whose style this build does not know, which lays it again on Custom's defaults.
