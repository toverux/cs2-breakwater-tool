import type { Entity } from 'cs2/bindings';
import type { ModRegistrar } from 'cs2/modding';
import { entityEquals } from 'cs2/utils';
import {
  Component,
  type ComponentType,
  cloneElement,
  createContext,
  isValidElement,
  type ReactElement,
  type ReactNode,
  useContext,
  useMemo
} from 'react';
import * as bindings from '../utils/bindings';

const ASSET_GRID_MODULE = 'game-ui/game/components/asset-menu/asset-grid/asset-grid.tsx';

const ITEM_GRID_MODULE = 'game-ui/game/components/item-grid/item-grid.tsx';

/**
 * The assets an asset grid shows selected while the tool picks stones; undefined elsewhere, where
 * the game's grids select as they do.
 */
const Marks = createContext<readonly Entity[] | undefined>(undefined);

/**
 * The props an element the game's item grid draws an asset with may hold, its own or none.
 */
interface ItemProps {
  readonly item?: { readonly entity: Entity };
  readonly selected?: boolean;
  readonly onSelect?: unknown;
  readonly children?: ReactNode;
}

/**
 * The game's asset menu as a picker of the stones, while the tool is active on a style that takes a
 * choice of them: a click on an asset toggles it, and every chosen stone shows selected, the tool's
 * own item too.
 */
export const registerAssetMenu: ModRegistrar = moduleRegistry => {
  moduleRegistry.extend(ASSET_GRID_MODULE, 'AssetGrid', withStonePicking);
  moduleRegistry.extend(ITEM_GRID_MODULE, 'ItemGrid', withMarks);
};

/**
 * The asset grid, its clicks sent to the tool as toggles while it picks stones.
 * The game's grid selects its asset by offering it to the tools, which can't tell a click from the
 * asset the toolbar offers as the player browses: a toggle is a click alone.
 */
function withStonePicking(AssetGrid: ComponentType<object>): (props: object) => ReactElement {
  // oxlint-disable-next-line react/only-export-components - the game loads no fast refresh
  return function AssetGridPickingStones(props: object): ReactElement {
    const isActive = bindings.useIsToolActive();
    const look = bindings.useLook();
    const hasStoneChoice = bindings.useHasStoneChoice();
    const item = bindings.useToolItem();

    const isPicking = isActive && hasStoneChoice;

    const stones = isPicking ? look?.stones : undefined;

    const marks = useMemo(
      () => stones && [item, ...stones.map(stone => stone.prefab)],
      [item, stones]
    );

    // The grid selects an asset on a page flip unless its selected asset is the null entity: an
    // undefined one lets it select a neighbour.
    const picking = isPicking
      ? { selectedItem: bindings.NO_ENTITY, onSelectItem: bindings.toggleStone }
      : undefined;

    return (
      <Marks.Provider value={marks}>
        <AssetGrid {...props} {...picking} />
      </Marks.Provider>
    );
  };
}

/**
 * The item grid, each asset among the marks shown selected where an asset grid that picks stones
 * provides them.
 * It calls the game's grid as a function and marks the elements it returns, so that paging, the
 * wheel, gamepad focus and the details panel stay the game's. A grid another mod's extension made a
 * class or a memo can't be called so, and draws unmarked.
 */
function withMarks(ItemGrid: ComponentType<object>): (props: object) => ReactElement {
  if (typeof ItemGrid != 'function' || ItemGrid.prototype instanceof Component) {
    // oxlint-disable-next-line react/only-export-components - the game loads no fast refresh
    return function ItemGridUnmarked(props: object): ReactElement {
      return <ItemGrid {...props} />;
    };
  }

  const render = ItemGrid as (props: object) => ReactElement;

  // oxlint-disable-next-line react/only-export-components - the game loads no fast refresh
  return function ItemGridWithMarks(props: object): ReactElement {
    const marks = useContext(Marks);
    // The game's hooks run as this component's own, in the same order on every render.
    const grid = render(props);

    return marks ? remark(grid, marks) : grid;
  };
}

/**
 * A tree whose item elements, those holding the props `item`, `selected` and `onSelect`, are
 * selected where their asset is among the marks.
 */
function remark(node: ReactElement, marks: readonly Entity[]): ReactElement;
function remark(node: ReactNode, marks: readonly Entity[]): ReactNode;
function remark(node: ReactNode, marks: readonly Entity[]): ReactNode {
  if (Array.isArray(node)) {
    return node.map((child: ReactNode) => remark(child, marks));
  }

  if (!isValidElement<ItemProps>(node)) {
    return node;
  }

  const { item, selected, onSelect, children } = node.props;

  // Marking the game's own elements is the point: the grid draws them, and only its props differ.
  if (item && selected != null && onSelect) {
    // oxlint-disable-next-line react/no-clone-element - see above
    return cloneElement(node, {
      selected: marks.some(mark => entityEquals(mark, item.entity))
    });
  }

  if (children == null) {
    return node;
  }

  // As arguments, which React takes as an element's own children, where an array is a list it asks
  // keys of.
  const remarked = Array.isArray(children)
    ? children.map((child: ReactNode) => remark(child, marks))
    : [remark(children, marks)];

  // oxlint-disable-next-line react/no-clone-element - see above
  return cloneElement(node, undefined, ...remarked);
}
