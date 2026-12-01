import { afterEach, describe, expect, it } from 'bun:test';
import { act, cleanup, fireEvent, render, screen } from '@testing-library/react';
import addSrc from '../icons/breakwater-add-stone.svg';
import {
  getTriggers,
  type RecordedTrigger,
  resetBindings,
  setBinding,
  setTranslations
} from '../testing/game-setup';
import { button } from '../testing/queries';
import type { Stone } from '../utils/bindings';
import { stoneOf } from './look-fixture';
import { StonesRow } from './stones-row';

const GROUP = 'breakwaterTool.tool';

const STONE = { index: 1201, version: 1 };

const CATEGORY = { index: 365, version: 1 };

const OTHER_CATEGORY = { index: 366, version: 1 };

// Five stones: one laid in part, one left out for its size, one Anarchy cannot protect, one laid
// whole, one left out for the stone limit.
const PARTLY = 1;
const LEFT_OUT = 2;
const UNPROTECTABLE = 3;
const WHOLE = 4;
const OVER_LIMIT = 5;

afterEach(() => {
  cleanup();
  resetBindings();
});

/**
 * Renders the row as in a game, where the asset menu has a category of stones, or as in the
 * editor, which has none.
 */
function renderRow(
  stones: readonly Stone[],
  { shown = OTHER_CATEGORY, isEditor = false, hasFindIt = false } = {}
): void {
  setBinding(GROUP, 'stone', isEditor ? { index: 0, version: 0 } : STONE);
  setBinding(GROUP, 'stoneCategory', isEditor ? { index: 0, version: 0 } : CATEGORY);
  setBinding(GROUP, 'hasFindIt', hasFindIt);
  setBinding('tool', 'isEditor', isEditor);
  setBinding('toolbar', 'selectedAssetCategory', shown);

  render(<StonesRow stones={stones} />);
}

/**
 * The image beside the row that loads a thumbnail, which tells of the failure the button's own does
 * not report.
 */
function probe(src: string): Element {
  const found = [...document.querySelectorAll(`img[src="${src}"]`)].find(
    image => !image.closest('button')
  );

  if (!found) {
    throw new Error(`No image beside the row loads ${src}.`);
  }

  return found;
}

// What the row sent the tool and the asset menu, apart from the sounds vanilla buttons play.
function sent(): readonly RecordedTrigger[] {
  return getTriggers().filter(({ event }) => !event.startsWith('audio.'));
}

describe(`the Stones row`, () => {
  it(`shows each chosen prefab's thumbnail, as neighbours in one group of buttons`, () => {
    renderRow([stoneOf(1), stoneOf(2)]);

    const [first, second, add] = [
      button('thumbnail://stone/1'),
      button('thumbnail://stone/2'),
      button(addSrc)
    ];

    // The game spaces the buttons of a group as siblings, each next to the one before.
    expect(first.nextElementSibling).toBe(second);
    expect(second.nextElementSibling).toBe(add);
  });

  it(`removes a stone at a click on its tile`, () => {
    renderRow([stoneOf(1), stoneOf(2)]);

    fireEvent.click(button('thumbnail://stone/2'));

    expect(sent()).toEqual([{ event: `${GROUP}.removeStone`, args: [{ index: 2, version: 1 }] }]);
  });

  it(`shows a stone's fallback image once its thumbnail failed to load, the others kept`, () => {
    renderRow([stoneOf(1), stoneOf(2)]);

    act(() => {
      fireEvent.error(probe('thumbnail://stone/1'));
    });

    expect(button('Media/fallback/1.svg')).not.toBeNull();
    expect(button('thumbnail://stone/2')).not.toBeNull();
  });

  it(`shows the fallback image of a stone that has no thumbnail`, () => {
    renderRow([stoneOf(1, { thumbnail: '' })]);

    expect(button('Media/fallback/1.svg')).not.toBeNull();
  });

  it(`says in a stone's tooltip why it is not laid whole`, async () => {
    const stones = [
      stoneOf(PARTLY, { stones: 8, laid: 7 }),
      stoneOf(LEFT_OUT, { laid: 0, leftOut: 'size' }),
      stoneOf(UNPROTECTABLE, { laid: 0, leftOut: 'unprotectable' }),
      stoneOf(WHOLE),
      stoneOf(OVER_LIMIT, { laid: 0, leftOut: 'limit' })
    ];

    const statuses = ['7 of 8 laid', 'Left out', 'Unprotectable', 'Over the limit'];

    const tips: string[][] = [];

    for (const stone of stones) {
      setTranslations({
        'BreakwaterTool.Tool.STONE_PARTLY': '{LAID} of {STONES} laid',
        'BreakwaterTool.Tool.STONE_LEFT_OUT': 'Left out',
        'BreakwaterTool.Tool.STONE_UNPROTECTABLE': 'Unprotectable',
        'BreakwaterTool.Tool.STONE_OVER_LIMIT': 'Over the limit',
        'BreakwaterTool.Tool.STONE_REMOVE': 'Click to remove'
      });

      renderRow([stone]);

      fireEvent.mouseOver(button(stone.thumbnail));

      // The balloon renders after the hover.
      // oxlint-disable-next-line no-await-in-loop -- One tooltip shows at a time.
      await screen.findByText('Click to remove');

      tips.push(statuses.filter(status => screen.queryByText(status) != null));

      cleanup();
      resetBindings();
    }

    expect(tips).toEqual([
      ['7 of 8 laid'],
      ['Left out'],
      ['Unprotectable'],
      [],
      ['Over the limit']
    ]);
  });

  it(`says every stone is not laid while the breakwater lays none, a stone's own reason first`, async () => {
    const stones = [
      stoneOf(PARTLY, { stones: 8, laid: 7 }),
      stoneOf(LEFT_OUT, { laid: 0, leftOut: 'size' }),
      stoneOf(WHOLE)
    ];

    const statuses = ['Nothing laid', 'Left out'];

    const tips: string[][] = [];

    for (const stone of stones) {
      setTranslations({
        'BreakwaterTool.Tool.STONE_NOTHING_LAID': 'Nothing laid',
        'BreakwaterTool.Tool.STONE_LEFT_OUT': 'Left out',
        'BreakwaterTool.Tool.STONE_REMOVE': 'Click to remove'
      });

      // Any reason the panel gives: the row reads only that there is one.
      setBinding(GROUP, 'nothingLaid', { __Type: 'Game.UI.Localization.LocalizedString' });

      renderRow([stone]);

      fireEvent.mouseOver(button(stone.thumbnail));

      // oxlint-disable-next-line no-await-in-loop -- One tooltip shows at a time.
      await screen.findByText('Click to remove');

      tips.push(statuses.filter(status => screen.queryByText(status) != null));

      cleanup();
      resetBindings();
    }

    expect(tips).toEqual([['Nothing laid'], ['Left out'], ['Nothing laid']]);
  });

  it(`opens the asset menu's stones from the add tile, by selecting a stone there`, () => {
    renderRow([stoneOf(1)]);

    fireEvent.click(button(addSrc));

    expect(sent()).toEqual([{ event: 'toolbar.selectAsset', args: [STONE, true] }]);
  });

  it(`says no stone is chosen in place of the tiles, the add tile kept`, () => {
    renderRow([]);

    expect(screen.queryByText('BreakwaterTool.Tool.STONES_NONE')).not.toBeNull();
    expect(button(addSrc)).not.toBeNull();
  });

  // Find It's panel hides the asset menu with the toolbar left on its category: a click then offers
  // the stone again, which closes Find It's panel.
  it(`lights the add tile on the stones' category, and offers a stone again at a click`, () => {
    renderRow([stoneOf(1)], { shown: CATEGORY });

    fireEvent.click(button(addSrc));

    expect(button(addSrc).classList.contains('selected')).toBe(true);
    expect(sent()).toEqual([{ event: 'toolbar.selectAsset', args: [STONE, true] }]);
  });

  it(`leaves Find It's line to Find It's own box while Find It's panel is on screen`, () => {
    renderRow([stoneOf(1)], { isEditor: true, hasFindIt: true });

    expect(screen.queryByText('BreakwaterTool.Tool.STONES_HINT[FindIt]')).not.toBeNull();

    cleanup();
    setBinding('FindIt', 'ShowFindItPanel', true);
    renderRow([stoneOf(1)], { isEditor: true, hasFindIt: true });

    expect(screen.queryByText('BreakwaterTool.Tool.STONES_HINT[FindIt]')).toBeNull();
  });

  it(`says how stones are added in the editor, which has no add tile`, () => {
    renderRow([stoneOf(1)], { isEditor: true });

    expect(screen.queryByText('BreakwaterTool.Tool.STONES_HINT[NoFindIt]')).not.toBeNull();
    expect(document.querySelector(`img[src="${addSrc}"]`)).toBeNull();
  });
});
