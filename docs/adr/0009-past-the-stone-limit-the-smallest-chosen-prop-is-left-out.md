---
date: 2026-12-01
status: accepted
area: breakwater tool
---

# Past the stone limit, the smallest chosen prop is left out

## Context

The size tolerance keeps the stones whose footprint is close to the median footprint of every chosen stone. A Custom choice of Rock Random and Boulder Random kept stones small enough that their estimate passed the 20,000-stone limit, so nothing was laid, where removing Rock Random laid the boulders. The ways weighed:

- Keep the rules, the Stones tiles explaining why: the player's choice still lays nothing.
- Centre the tolerance on the largest stones, or on the chosen prop whose stones are largest: a choice made in Find It or the asset menu holds single stones, each its own prop, so the centre moves for the common choice and looks that lay today change.
- Centre it on the middle of the props' own medians, each prop counting once: Custom switched to from Rock armour starts from Boulder Random, and two single rocks added beside it move the centre to a rock, so a breakwater laying boulders turns to rocks; two rocks and a boulder still lay nothing.
- Lay the size window, among every window of the tolerance, that fits under the limit with the most stones: it slices a single prop, so Rock armour just past the limit lays some of its boulders with no tile to say why, and Rock Random alone lays its largest rocks.

## Decision

The tolerance keeps its centre. While the layout's estimate passes the limit, the chosen prop whose own median footprint is smallest is left out, and the tolerance applied again to the rest: what the player gets by removing that prop's tile. Where the last prop alone still passes, every prop stays and nothing is laid, the edit kept as ADR 0008 says. Drawing takes the same choice, and refuses an outline past the limit only where nothing is laid.

## Consequences

- Every look that lays under the limit lays as before, and a single prop is never sliced: Rock armour or Rock Random alone past the limit lays nothing.
- The Stones tiles read the picked breakwater's outline, and a prop left out for the limit says so in its tile.
- A drag across the limit swaps the stones for the next larger prop's, where before they vanished.
