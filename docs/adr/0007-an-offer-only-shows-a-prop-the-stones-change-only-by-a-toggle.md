---
date: 2026-12-01
status: accepted
area: breakwater tool
---

# An offer only shows a prop; the stones change only by a toggle

## Context

This record replaces ADR 0005, whose rule kept an asset menu offer only from the menu the tool shows. The game's `TrySetPrefab` does not say who offers, and inside the menu the tool shows, a wheel page flip and a category opened again arrive as a click does, so browsing added stones. The ways weighed:

- Keep guessing who offers: each guess breaks another source of offers.
- Have Find It's plain click toggle a stone when the tool declares Find It's event: the user rejected a plain click whose meaning changes with what a tool declares, and dropped the opt-in flag as not worth its contract.
- A stone picker of the mod's own, recommended until Find It's author agreed to a change of Find It's contract.

## Decision

An offer never changes the stones. In Custom the tool takes a prop it can lay as the asset the menu shows, and raises `EventPrefabChanged` so Find It closes and uncovers the menu; anything else goes to its own tool; a curated style takes the tool's own item alone. The stones change only by a toggle the player aims at a stone: a click in the game's asset menu, through the tool's `AssetGrid` extension, whose `ItemGrid` extension only marks the chosen stones; a Ctrl-click or a Shift-click range in Find It, through its multi-select contract; a tile of the Stones row. A curated style chooses its own stones, so it refuses Find It's select and says why.

The tool raises `SelectedPrefabsChanged` on every change to its stones, and Find It highlights exactly what `GetSelectedPrefabs()` returns. Find It's half is prepared as a pull request to Find It: the event, the highlight, and no prefab activated when its panel opens over a multi-select tool; its plain click is unchanged.

## Consequences

- Until Find It ships that pull request, its published version leaves the highlight stale after a change made outside Find It, and its reopen offers its last prefab: a prop the tool can lay is taken as shown, anything else leaves the tool.
- In either version, Find It treats this tool as any tool of its contract: a plain click on a prop the tool can lay adds nothing and is taken as shown; a Shift-click range drops the chosen stones outside it, those the search hides included; a Shift-click whose anchor the results don't hold, the arrow keys and Random act as a plain click; a plain click on anything the tool declines, or on a curated style, leaves for its own tool with no refusal.
- Each prop taken as shown moves up Find It's "last used" sort, as an asset the player browses to in the game's own tools does: Find It stamps every prefab an `EventPrefabChanged` names.
- The editor, which has no asset menu, keeps Find It as its only stone picker; no picker of the mod's own is planned.
