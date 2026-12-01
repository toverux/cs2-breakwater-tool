import { afterEach, describe, expect, it } from 'bun:test';
import { cleanup, render, screen } from '@testing-library/react';
import { getSubscribedBindings, resetBindings, setBinding } from '../testing/game-setup';
import { CUSTOM, customLook, ROCK_ARMOUR, rockArmourLook, stoneOf } from './look-fixture';
import { PickerHint } from './picker-hint';
import { StonesRow } from './stones-row';

const GROUP = 'breakwaterTool.tool';

// A category of the asset menu, which any open menu shows.
const CATEGORY = { index: 365, version: 1 };

const FIND_IT = 'BreakwaterTool.Tool.PICKER_HINT[FindIt]';

const ASSET_MENU = 'BreakwaterTool.Tool.PICKER_HINT[AssetMenu]';

afterEach(() => {
  cleanup();
  resetBindings();
});

interface Setup {
  readonly isActive?: boolean;
  readonly hasFindIt?: boolean;
  readonly isCustom?: boolean;
  readonly isShown?: boolean;
  readonly isLocked?: boolean;
  readonly isMenuShown?: boolean;
}

/**
 * The tool and Find It's panel as their bindings tell them, Find It's read by name.
 */
function setUp({
  isActive = true,
  hasFindIt = true,
  isCustom = true,
  isShown = false,
  isLocked = false,
  isMenuShown = true
}: Setup): void {
  setBinding('tool', 'activeTool', { id: isActive ? 'BreakwaterTool' : 'Default' });
  setBinding(GROUP, 'look', isCustom ? customLook() : rockArmourLook());
  setBinding(GROUP, 'styles', [ROCK_ARMOUR, CUSTOM]);
  setBinding(GROUP, 'hasFindIt', hasFindIt);
  setBinding('FindIt', 'ShowFindItPanel', isShown);
  setBinding('FindIt', 'IsWindowLocked', isLocked);
  setBinding('tool', 'isEditor', false);
  setBinding('toolbar', 'selectedAssetCategory', isMenuShown ? CATEGORY : { index: 0, version: 0 });
}

/**
 * The picker the box tells of, or undefined where it shows none.
 */
function shownHint(): string | undefined {
  return [FIND_IT, ASSET_MENU].find(hint => screen.queryByText(hint) != null);
}

describe(`the box telling how the picker on screen adds a stone`, () => {
  it(`tells Find It's Ctrl-click while Find It's panel is shown, on Custom`, () => {
    setUp({ isShown: true });
    render(<PickerHint />);

    expect(shownHint()).toBe(FIND_IT);
  });

  it(`tells Find It's Ctrl-click while Find It's window is locked open alone`, () => {
    setUp({ isLocked: true });
    render(<PickerHint />);

    expect(shownHint()).toBe(FIND_IT);
  });

  it(`tells the asset menu's click while Find It's panel is off screen, or without Find It`, () => {
    const shown: Array<string | undefined> = [];

    for (const hasFindIt of [true, false]) {
      setUp({ hasFindIt });
      render(<PickerHint />);
      shown.push(shownHint());
      cleanup();
    }

    expect(shown).toEqual([ASSET_MENU, ASSET_MENU]);
  });

  // The tool's own button opens the tool with the asset menu closed, and the editor has none.
  it(`tells the asset menu's click only while the asset menu is open`, () => {
    setUp({ isMenuShown: false });
    render(<PickerHint />);

    expect(shownHint()).toBeUndefined();
  });

  it(`hides on a curated style, which chooses its own stones`, () => {
    setUp({ isCustom: false, isShown: true });
    render(<PickerHint />);

    expect(shownHint()).toBeUndefined();
  });

  it(`hides with the tool off`, () => {
    setUp({ isActive: false, isShown: true });
    render(<PickerHint />);

    expect(shownHint()).toBeUndefined();
  });

  // A binding no mod serves logs a warning in the game's UI log at each subscription.
  it(`subscribes to none of Find It's bindings without Find It, nor does the Stones row`, () => {
    setUp({ hasFindIt: false, isShown: true });
    setBinding('tool', 'isEditor', true);
    setBinding(GROUP, 'stone', { index: 0, version: 0 });
    setBinding(GROUP, 'stoneCategory', { index: 0, version: 0 });
    setBinding('toolbar', 'selectedAssetCategory', { index: 0, version: 0 });

    render(
      <>
        <PickerHint />
        <StonesRow stones={[stoneOf(1)]} />
      </>
    );

    expect(shownHint()).toBeUndefined();
    expect(screen.queryByText('BreakwaterTool.Tool.STONES_HINT[NoFindIt]')).not.toBeNull();
    expect([...getSubscribedBindings()].filter(binding => binding.startsWith('FindIt.'))).toEqual(
      []
    );
  });
});
