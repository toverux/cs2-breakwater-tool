using System;
using System.Collections.Generic;
using Game.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace BreakwaterTool.Scenarios;

/// <summary>
/// Sends the game keys, pointer moves and mouse buttons through the Unity Input System, as the
/// player's keyboard and mouse do, whether or not the game's window has the focus; disposing it
/// releases what it holds and gives the window's focus rules and the real devices back.
/// An event takes effect on the input system's next update: wait a few frames before reading what
/// it changed, and between a press and its release.
/// While it lives, the scenario owns the mouse and the focus: a window focus change, which a load
/// or a hand on the machine makes, otherwise drops the presses that follow and lets go of a held
/// button.
/// </summary>
internal sealed class NativeInput : IDisposable {
  private readonly InputSettings.BackgroundBehavior backgroundBehavior =
    InputSystem.settings.backgroundBehavior;

  // The mouse states queued and not yet applied, in the order the input system applies them: a
  // mouse event that is none of them is the real mouse's.
  private readonly Queue<(Vector2 Position, ushort Buttons)> queuedMouse = new();

  // A mouse state event replaces the whole state, so each one carries the buttons held and the
  // pointer's position, both as last queued.
  private ushort buttons;

  private Vector2 position;

  /// <summary>
  /// Lets the input system read the devices with the window in the background, which disables them
  /// otherwise, and the game take the pointer as on its screen.
  /// </summary>
  internal NativeInput() {
    InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
    InputSystem.EnableDevice(Keyboard.current);
    InputSystem.EnableDevice(Mouse.current);

    this.position = Mouse.current.position.ReadValue();

    // Subscribed after the game's own handler, which it subscribes at boot, so it runs after it.
    Application.focusChanged += NativeInput.KeepFocus;
    InputSystem.onEvent += this.DropRealMouse;

    NativeInput.KeepFocus(true);
  }

  /// <summary>
  /// Holds the keys given down, and releases every other: no key releases them all.
  /// </summary>
  internal void HoldKeys(params Key[] keys) =>
    InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(keys));

  /// <summary>
  /// Moves the pointer to a point of the screen, in pixels from its bottom left corner, the buttons
  /// held staying held.
  /// </summary>
  internal void MovePointer(Vector2 to) {
    var delta = to - this.position;

    this.position = to;

    // Cohtml hit-tests the UI, and the game updates `mouseOverUI`, only on an event that moves the
    // pointer, which the delta tells and the position alone does not.
    this.QueueMouse(
      new MouseState {
        position = to,
        delta = delta == Vector2.zero ? Vector2.one : delta,
        buttons = this.buttons
      }
    );
  }

  /// <summary>
  /// Presses or releases a mouse button where the pointer is.
  /// </summary>
  internal void SetButton(MouseButton button, bool isDown) {
    var state = new MouseState {
      position = this.position,
      buttons = this.buttons
    }.WithButton(button, isDown);

    this.buttons = state.buttons;

    this.QueueMouse(state);
  }

  public void Dispose() {
    // Unsubscribed first, so that the releases below go through.
    Application.focusChanged -= NativeInput.KeepFocus;
    InputSystem.onEvent -= this.DropRealMouse;

    this.HoldKeys();

    if (this.buttons != 0) {
      this.buttons = 0;

      InputSystem.QueueStateEvent(
        Mouse.current,
        new MouseState {
          position = this.position
        }
      );
    }

    // The devices stay enabled: the input system disables them itself on the window's next loss of
    // focus, where a device disabled here would stay disabled once the window has the focus again.
    InputSystem.settings.backgroundBehavior = this.backgroundBehavior;

    InputManager.instance.OnFocusChanged(Application.isFocused);
  }

  /// <summary>
  /// Gives the game the focus again after any focus change: the game reads a window out of focus as
  /// a pointer off its screen, and the tools drop every press made there.
  /// </summary>
  private static void KeepFocus(bool _) => InputManager.instance.OnFocusChanged(true);

  /// <summary>
  /// Drops a mouse event the scenario did not queue: on a focus change, the window system sends the
  /// real mouse's state, which lets go of a button the scenario holds, and a press in the same
  /// frame can go unseen.
  /// A real state in the same update as a queued one can still take the queued move with it:
  /// docs/solutions/scripted-mouse-move-lost-to-input-merge.md.
  /// </summary>
  private void DropRealMouse(InputEventPtr eventPtr, InputDevice device) {
    if (device is not Mouse mouse ||
      !(eventPtr.IsA<StateEvent>() || eventPtr.IsA<DeltaStateEvent>())) {
      return;
    }

    eventPtr.handled = !(
      eventPtr.IsA<StateEvent>() &&
      NativeInput.Take(
        this.queuedMouse,
        (mouse.position.ReadValueFromEvent(eventPtr), NativeInput.Buttons(mouse, eventPtr))
      )
    );
  }

  private void QueueMouse(MouseState state) {
    this.queuedMouse.Enqueue((state.position, state.buttons));

    InputSystem.QueueStateEvent(Mouse.current, state);
  }

  /// <summary>
  /// Takes a state off the queue, with the states ahead of it, which the input system dropped:
  /// whether the queue held it.
  /// </summary>
  private static bool Take<T>(Queue<T> queue, T state) where T : IEquatable<T> {
    if (!queue.Contains(state)) {
      return false;
    }

    while (!queue.Dequeue().Equals(state)) {
    }

    return true;
  }

  /// <summary>
  /// The buttons a mouse state event holds down, as <see cref="MouseState.buttons"/> holds them.
  /// </summary>
  private static ushort Buttons(Mouse mouse, InputEventPtr eventPtr) {
    (MouseButton Button, ButtonControl Control)[] controls = [
      (MouseButton.Left, mouse.leftButton),
      (MouseButton.Right, mouse.rightButton),
      (MouseButton.Middle, mouse.middleButton),
      (MouseButton.Forward, mouse.forwardButton),
      (MouseButton.Back, mouse.backButton)
    ];

    var state = new MouseState();

    foreach (var (button, control) in controls) {
      state = state.WithButton(button, control.ReadValueFromEvent(eventPtr) > 0f);
    }

    return state.buttons;
  }
}
