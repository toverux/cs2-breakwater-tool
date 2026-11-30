import { afterEach, describe, expect, it } from 'bun:test';
import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { resetBindings } from '../testing/game-setup';
import { button } from '../testing/queries';
import { OptionButton } from './option-button';

const SRC = 'Media/Glyphs/Option.svg';

const TOOLTIP = 'What the button does';

afterEach(() => {
  cleanup();
  resetBindings();
});

describe(`an option button`, () => {
  it(`opens its tooltip as soon as the pointer is on it, and only one`, () => {
    render(<OptionButton src={SRC} tooltip={TOOLTIP} />);

    fireEvent.mouseOver(button(SRC));

    expect(screen.queryAllByText(TOOLTIP)).toHaveLength(1);
  });
});
