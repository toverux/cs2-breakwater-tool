import { afterEach, describe, expect, it } from 'bun:test';
import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { resetBindings } from '../testing/game-setup';
import { button } from '../testing/queries';
import { Advanced } from './advanced';

const OPEN_SRC = 'Media/Glyphs/ThickStrokeArrowDown.svg';

const CLOSE_SRC = 'Media/Glyphs/ThickStrokeArrowUp.svg';

// What stands for a style's advanced rows.
const ROWS = 'the rows';

afterEach(() => {
  cleanup();
  resetBindings();
});

describe(`the Advanced section`, () => {
  it(`is closed until asked for`, () => {
    render(<Advanced>{ROWS}</Advanced>);

    expect(screen.queryByText('BreakwaterTool.Tool.ADVANCED')).not.toBeNull();
    expect(screen.queryByText(ROWS)).toBeNull();
  });

  it(`shows its rows once opened, and folds them again`, () => {
    render(<Advanced>{ROWS}</Advanced>);

    fireEvent.click(button(OPEN_SRC));

    expect(screen.queryByText(ROWS)).not.toBeNull();

    fireEvent.click(button(CLOSE_SRC));

    expect(screen.queryByText(ROWS)).toBeNull();
  });

  it(`opens and folds at a click anywhere on its row`, () => {
    render(<Advanced>{ROWS}</Advanced>);

    fireEvent.click(screen.getByText('BreakwaterTool.Tool.ADVANCED'));

    expect(screen.queryByText(ROWS)).not.toBeNull();

    fireEvent.click(screen.getByText('BreakwaterTool.Tool.ADVANCED'));

    expect(screen.queryByText(ROWS)).toBeNull();
  });
});
