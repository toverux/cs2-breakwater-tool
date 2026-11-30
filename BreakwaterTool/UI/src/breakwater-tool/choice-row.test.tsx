import { afterEach, describe, expect, it } from 'bun:test';
import { cleanup, fireEvent, render } from '@testing-library/react';
import oneLayerSrc from '../icons/breakwater-layers-one.svg';
import twoLayersSrc from '../icons/breakwater-layers-two.svg';
import { getTriggers, type RecordedTrigger, resetBindings } from '../testing/game-setup';
import { button } from '../testing/queries';
import { ChoiceRow } from './choice-row';
import { choiceOf } from './look-fixture';

const GROUP = 'breakwaterTool.tool';

const LAYERS = choiceOf('Layers', { One: 1, Two: 2 });

afterEach(() => {
  cleanup();
  resetBindings();
});

function toolTriggers(): readonly RecordedTrigger[] {
  return getTriggers().filter(({ event }) => event.startsWith(`${GROUP}.`));
}

describe(`a choice's row`, () => {
  it(`lights the option the look holds, and sets the one clicked`, () => {
    render(<ChoiceRow styleId='Custom' control={LAYERS} value={2} />);

    expect(button(oneLayerSrc).classList.contains('selected')).toBe(false);
    expect(button(twoLayersSrc).classList.contains('selected')).toBe(true);

    fireEvent.click(button(oneLayerSrc));

    expect(toolTriggers()).toEqual([{ event: `${GROUP}.setControl`, args: ['Layers', 1] }]);
  });
});
