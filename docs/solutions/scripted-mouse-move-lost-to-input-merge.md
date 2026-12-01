---
date: 2026-11-29
area: BreakwaterTool/Scenarios/NativeInput.cs
symptoms:
  - 'a scripted pointer move lost: the pointer at neither the scripted point nor the real one'
  - 'a click a scenario sends lands where the pointer was before its move'
tags: [scenarios, input-system, mouse, event-merging, flake]
---

# A scripted mouse move lost to the input system's event merging

## Problem

`NativeInput` queues mouse states and drops every mouse event it did not queue.
When a real mouse state lands in the same input update as a queued one, from a hand on the machine or a window focus change, the scripted move can be lost, and the click after it lands at the previous point.
The race stays open.
A press lost, or landing metres off, right after a city load has other causes: `first-click-after-a-load-lost.md`.

## What didn't work

- `InputSystem.settings.disableRedundantEventsMerging = true` while `NativeInput` lives: it keeps the scripted move, but `ToolScenario`'s clicks then miss in a full run, after Look and Proving ground, while `ToolScenario` alone passes.
  Why it breaks them is not known: do not read this fix as understood.

## Root cause

The input system merges a mouse state into the next one of the same update before `InputSystem.onEvent` runs, unless `disableRedundantEventsMerging` is set (`InputManager.cs:2471-2479` in the `Unity.InputSystem` decompile).
`FastMouse.MergeForward` merges two states with equal buttons and click count, the next one's position winning (`FastMouse.cs:842-848`).
The merged event matches no queued state, so the filter drops it and the scripted position is gone.
The tool reads the raycast of the frame before a press, so the press lands at the previous point.

## Prevention

A change to the input system's settings in `NativeInput` passes only on a full run of the default category, never on one scenario alone.
