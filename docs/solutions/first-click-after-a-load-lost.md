---
date: 2026-12-01
area: BreakwaterTool/Scenarios
symptoms:
  - 'The close created a breakwater and picked it: 0 created, picked Entity.Null.'
  - "a scenario's first draw after a city load fails, every later draw in the same city passes"
  - 'the camera rises or sinks by metres in one frame, a few frames after CameraOnAim returned'
tags: [scenarios, flake, loading-screen, mouse-over-ui, camera, water-readback]
---

# A scenario's first click after a city load is lost

## Problem

A draw right after a city load failed at random, about six loads in ten in a loop that loaded a city for each draw: its first press was dropped, or the camera moved mid-draw and a corner landed metres off.

## What didn't work

- Blaming the mouse-merge race of `scripted-mouse-move-lost-to-input-merge.md`: its symptom matches, but where the first press was dropped, per-frame logs showed `InputManager.mouseOverUI` true from the move to the press.
- Waiting for the camera to stand still: in one run it stood 280 m under the terrain for over 90 frames before it moved.
- Ruled out on the decompile, untried: holding the pivot with `MoveSmoothing = 1`, as `ProvingGroundTestScenario` does for its sea change.
  The controller also lifts the camera over the water surface under the camera's own position, and that lift on a stale surface comes to the common jump of about 5 m.
- Ruled out untried: checking each move against the camera of its frame, which leaves a frame or two per click for the jump.

## Root cause

- The UI fades the loading screen out over 400 ms after C# drops it, and the fading element takes the pointer: see `ToolScenario.MoveTo`.
- The camera's height follows the water's max-height surface, which the game can leave stale for seconds after a load: see `ModTestScenario.ReadWaterSurface` and `Reflection/WaterSystemAccessor.cs`.

## Fix

`MoveTo` sends the move again until the game reads the pointer over the world, and `EndLoad` forces a full readback of the water surface once the new map is computed; each wait throws on timeout.

## Prevention

- `CameraOnAim` cannot tell a camera at its final height: it admits a lift up to `MostLift` of the zoom over the pivot it reads when called.
- `EndLoad`'s readback covers a load only: after a change of the ground the camera stays on the old surface until the game reads it back, and after a change of the sea for good, since the game computes the surface again for the ground alone.
