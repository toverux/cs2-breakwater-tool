import { afterEach, describe, expect, it } from 'bun:test';
import { act, cleanup, fireEvent, render, waitFor } from '@testing-library/react';
import type { Entity } from 'cs2/bindings';
import { getModule, type ModuleRegistry, type ModuleRegistryExtend } from 'cs2/modding';
import type { ComponentType, ReactElement } from 'react';
import { getTriggers, resetBindings, setBinding, setMapBinding } from '../testing/game-setup';
import { button } from '../testing/queries';
import { registerAssetMenu } from './asset-menu';
import { CUSTOM, customLook, ROCK_ARMOUR, rockArmourLook, stoneOf } from './look-fixture';

const GROUP = 'breakwaterTool.tool';

const ASSET_GRID_MODULE = 'game-ui/game/components/asset-menu/asset-grid/asset-grid.tsx';

const ITEM_GRID_MODULE = 'game-ui/game/components/item-grid/item-grid.tsx';

const TOOL_ITEM = 900;

const CATEGORY = 365;

// The asset the toolbar selected, the chosen stones, and an asset neither.
const SELECTED = 3;
const FIRST_CHOSEN = 2;
const SECOND_CHOSEN = 5;
const CHOSEN = [FIRST_CHOSEN, SECOND_CHOSEN];
const OTHER = 7;

const MONEY = 1_000_000;

// The game's `ControlScheme.keyboardAndMouse`.
const KEYBOARD_AND_MOUSE = 0;

// Two pages of the game's grid, which shows two rows of nine: the tool's item, then 23 assets.
const ASSET_COUNT = 23;
const ON_PAGE_TWO = 20;

// One array for every render, as the toolbar's binding gives: the grid goes back to the page of its
// selected asset whenever its items change.
const ASSETS = [TOOL_ITEM, ...Array.from({ length: ASSET_COUNT }, (_, i) => i + 1)].map(index =>
  assetOf(index)
);

afterEach(() => {
  cleanup();
  resetBindings();

  // A notch holds every tooltip of the mod until the mouse moves, a later test file's included.
  fireEvent.mouseMove(document.body);
});

function entityOf(index: number): Entity {
  return { index, version: 1 };
}

/**
 * An asset as the toolbar binds one.
 */
function assetOf(index: number): object {
  return {
    entity: entityOf(index),
    name: `Asset${index}`,
    icon: thumbnailOf(index),
    uiTag: '',
    locked: false,
    placed: false,
    unique: false,
    constructionCost: 0,
    requirements: []
  };
}

function thumbnailOf(index: number): string {
  return `thumbnail://asset/${index}`;
}

/**
 * The extension the registrar gives a module of the game's.
 */
function extensionOf(module: string): ModuleRegistryExtend {
  let found: ModuleRegistryExtend | undefined;

  const registry: Pick<ModuleRegistry, 'extend'> = {
    extend: (path: string, _: unknown, extension?: ModuleRegistryExtend) => {
      found = path == module ? extension : found;
    }
  };

  // A recording stand-in: the game hands its registry to mods' registrars alone.
  registerAssetMenu(registry as unknown as ModuleRegistry);

  if (!found) {
    throw new Error(`The registrar extends no ${module}.`);
  }

  return found;
}

/**
 * The game's asset grid with the registrar's extensions: the game's item grid, extended, which the
 * asset grid renders with its own selection and click, then the props it is given over them.
 */
function renderGrid(onSelectItem: (entity: Entity) => void = noSelect): Element {
  const ItemGrid = extensionOf(ITEM_GRID_MODULE)(
    getModule(ITEM_GRID_MODULE, 'ItemGrid') as ComponentType<object>
  );

  function GameAssetGrid(props: object): ReactElement {
    return (
      <ItemGrid
        items={ASSETS}
        selectedItem={entityOf(SELECTED)}
        onSelectItem={onSelectItem}
        {...props}
      />
    );
  }

  const AssetGrid = extensionOf(ASSET_GRID_MODULE)(GameAssetGrid);

  return render(<AssetGrid />).container;
}

function noSelect(): void {
  // The game's click, which the tests that read it replace.
}

/**
 * The indexes of the assets the grid shows selected.
 */
function selectedIn(grid: Element): number[] {
  return [...grid.querySelectorAll('button.selected img')].map(image =>
    Number(image.getAttribute('src')?.split('/').pop())
  );
}

function sentToTool(): unknown[] {
  return getTriggers().filter(({ event }) => event.startsWith(GROUP));
}

function setTool(
  isActive: boolean,
  look = customLook(
    {},
    CHOSEN.map(index => stoneOf(index))
  )
): void {
  setBinding('tool', 'activeTool', { id: isActive ? 'BreakwaterTool' : 'Default' });
  setBinding(GROUP, 'look', look);
  setBinding(GROUP, 'styles', [ROCK_ARMOUR, CUSTOM]);
  setBinding(GROUP, 'item', entityOf(TOOL_ITEM));
  // Read by each asset of the grid, which marks those the city can't pay for.
  setBinding('toolbarBottom', 'money', MONEY);
  // The mouse's scheme: the binding's default is the gamepad's, whose page flip moves the focus and
  // selects nothing.
  setBinding('input', 'controlScheme', KEYBOARD_AND_MOUSE);
}

describe(`the asset menu while the tool picks stones`, () => {
  it(`shows each chosen stone and the tool's item selected, the toolbar's asset not`, () => {
    setTool(true);

    expect(selectedIn(renderGrid())).toEqual([TOOL_ITEM, ...CHOSEN]);
  });

  it(`sends a click on an asset to the tool as a toggle`, () => {
    setTool(true);

    const clicked: Entity[] = [];

    renderGrid(entity => {
      clicked.push(entity);
    });
    fireEvent.click(button(thumbnailOf(OTHER)));

    expect(clicked).toEqual([]);
    expect(sentToTool()).toEqual([{ event: `${GROUP}.toggleStone`, args: [entityOf(OTHER)] }]);
  });

  it(`offers the clicked asset to the toolbar, which marks it once another tool takes it`, () => {
    setTool(true);
    renderGrid();
    fireEvent.click(button(thumbnailOf(OTHER)));

    expect(getTriggers()).toContainEqual({
      event: 'toolbar.selectAsset',
      args: [entityOf(OTHER), true]
    });
  });

  it(`turns a page at the wheel and selects nothing on it`, async () => {
    setTool(true);

    const grid = renderGrid();
    // Gameface has no `WheelEvent` constructor, and the grid reads `deltaY` alone.
    const wheel = new Event('wheel', { cancelable: true });

    Object.defineProperty(wheel, 'deltaY', { value: 1 });

    act(() => {
      grid.querySelector('[class*="content"]')?.dispatchEvent(wheel);
    });

    // The grid draws the page it turned to at the next frame.
    await waitFor(() => button(thumbnailOf(ON_PAGE_TWO)));

    expect(sentToTool()).toEqual([]);
  });
});

describe(`the game's asset grid`, () => {
  it(`takes the selection and the click the extension gives it over its own`, () => {
    setTool(true);
    setBinding('toolbar', 'selectedAssetCategory', entityOf(CATEGORY));
    setBinding('toolbar', 'selectedAsset', entityOf(SELECTED));
    setMapBinding('toolbar', 'assets', entityOf(CATEGORY), ASSETS);
    // The tutorials' tags, which the grid reads to point one at it; none here.
    setBinding('prefabs', 'manualUITags', {});

    const AssetGrid = extensionOf(ASSET_GRID_MODULE)(
      getModule(ASSET_GRID_MODULE, 'AssetGrid') as ComponentType<object>
    );

    // The game's own item grid, unmarked: the registry alone hands it the extended one.
    const grid = render(<AssetGrid />).container;

    fireEvent.click(button(thumbnailOf(OTHER)));

    // The game's own click would select the asset a second time.
    expect(selectedIn(grid)).toEqual([]);
    expect(getTriggers().filter(({ event }) => !event.startsWith('audio.'))).toEqual([
      { event: `${GROUP}.toggleStone`, args: [entityOf(OTHER)] },
      { event: 'toolbar.selectAsset', args: [entityOf(OTHER), true] }
    ]);
  });
});

describe(`the asset menu otherwise`, () => {
  it(`selects as the game does, on a curated style`, () => {
    setTool(true, rockArmourLook());

    const clicked: Entity[] = [];
    const grid = renderGrid(entity => {
      clicked.push(entity);
    });

    fireEvent.click(button(thumbnailOf(OTHER)));

    expect(selectedIn(grid)).toEqual([SELECTED]);
    expect(clicked).toEqual([entityOf(OTHER)]);
    expect(sentToTool()).toEqual([]);
  });

  it(`selects as the game does, with the tool off`, () => {
    setTool(false);

    expect(selectedIn(renderGrid())).toEqual([SELECTED]);
  });
});
