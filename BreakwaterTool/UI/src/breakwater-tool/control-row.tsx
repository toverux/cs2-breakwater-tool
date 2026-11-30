import { type ReactElement, useCallback, useEffect, useRef, useState } from 'react';
import { useTranslate } from '../utils';
import * as bindings from '../utils/bindings';
import { Slider } from '../vanilla-modules/game-ui/common/input/slider/slider';
import { toolOptionsClasses } from '../vanilla-modules/game-ui/game/components/tool-options/mouse-tool-options/mouse-tool-options';
import { Row } from './row';
import * as styles from './control-row.module.scss';

const PERCENT = 100;

/**
 * The least time between two values a drag sets, in milliseconds: each one lays the picked
 * breakwater again, which a large one takes a few frames to do.
 */
const RELAY_DELAY = 100;

export interface ControlRowProps {
  /**
   * The id of the style that declares the control, which its locale keys carry.
   */
  readonly styleId: string;

  readonly control: bindings.StyleControl;

  /**
   * The control's value as the look holds it.
   */
  readonly value: number;
}

/**
 * A style's control as a row of the tool options panel: its name, its value, and a slider that sets
 * it as it is dragged, at most once per `RELAY_DELAY`, so that the picked breakwater follows the
 * pointer; what it does shows beside the panel while the pointer is on the row.
 */
export function ControlRow({ styleId, control, value }: Readonly<ControlRowProps>): ReactElement {
  const translate = useTranslate();

  const { id, from, to, step, unit } = control;

  // The value under the pointer while it drags, which the row shows in place of the look's.
  const [dragged, setDragged] = useState<number>();

  const draggedRef = useRef<number>(undefined);

  const isDragging = useRef(false);

  // The value the drag set last, and the wait before it may set the next.
  const sent = useRef<number>(undefined);

  const wait = useRef<ReturnType<typeof setTimeout>>(undefined);

  // Sets the value under the pointer, unless the drag already set that one; whether it set one.
  const send = useCallback((): boolean => {
    if (draggedRef.current == null || draggedRef.current == sent.current) {
      return false;
    }

    sent.current = draggedRef.current;
    bindings.setControl(id, draggedRef.current);

    return true;
  }, [id]);

  useEffect(
    () => () => {
      if (wait.current != null) {
        clearTimeout(wait.current);
      }
    },
    []
  );

  // The game's slider gives its range and how far along it the pointer is, from 0 to 1.
  const snap = useCallback(
    (start: number, end: number, fraction: number) =>
      clamp(start + Math.round((fraction * (end - start)) / step) * step, start, end),
    [step]
  );

  const onChange = useCallback(
    (changed: number) => {
      // A change outside a drag, as a step from the keyboard, sets the control at once.
      if (!isDragging.current) {
        bindings.setControl(id, changed);

        return;
      }

      draggedRef.current = changed;
      setDragged(changed);

      // [PERF] The first value at once, then the one under the pointer each time the wait ends: a
      // wait that set a value starts another, so that a steady drag sets one value per wait, where
      // a one-shot wait let the next change set its value at once, two per wait.
      if (wait.current == null) {
        send();

        wait.current = setTimeout(function relay() {
          wait.current = send() ? setTimeout(relay, RELAY_DELAY) : undefined;
        }, RELAY_DELAY);
      }
    },
    [id, send]
  );

  const onDragStart = useCallback(() => {
    isDragging.current = true;
    sent.current = undefined;
  }, []);

  const onDragEnd = useCallback(() => {
    isDragging.current = false;

    if (wait.current != null) {
      clearTimeout(wait.current);
      wait.current = undefined;
    }

    send();

    draggedRef.current = undefined;
    setDragged(undefined);
  }, [send]);

  // A value past the slider's range, as another style's look or another mod can set, shows as it
  // is.
  const shown = dragged ?? value;

  return (
    <Row
      title={translate(`BreakwaterTool.Style.CONTROL[${styleId}][${id}]`)}
      description={translate(`BreakwaterTool.Style.CONTROL_DESCRIPTION[${styleId}][${id}]`)}>
      <div className={styles.controlRowValue}>{FORMATS[unit](shown)}</div>

      <Slider
        className={`${toolOptionsClasses.slider} ${styles.controlRowSlider}`}
        focusKey={`control-${id}`}
        start={from}
        end={to}
        value={clamp(shown, from, to)}
        gamepadStep={step}
        valueTransformer={snap}
        onChange={onChange}
        onDragStart={onDragStart}
        onDragEnd={onDragEnd}
      />
    </Row>
  );
}

/**
 * A control's value as the row shows it, by unit; metres to a tenth.
 */
const FORMATS: Readonly<Record<bindings.ControlUnit, (value: number) => string>> = {
  Percent: value => `${Math.round(value * PERCENT)} %`,
  Degrees: value => `${Math.round(value)}°`,
  Metres: value => `${value.toFixed(1)} m`
};

function clamp(value: number, min: number, max: number): number {
  return Math.min(max, Math.max(min, value));
}
