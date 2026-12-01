import { trigger, useValue } from 'cs2/api';
import { type Entity, tool, toolbar } from 'cs2/bindings';
import type { LocElement } from 'cs2/l10n';
import { entityEquals } from 'cs2/utils';
import { lazyBindValue } from './lazy-value-binding';

const GROUP = 'breakwaterTool.tool';

/**
 * C# `BreakwaterToolSystem.Id`, the id the game's active tool binding carries for the tool.
 */
export const BREAKWATER_TOOL_ID = 'BreakwaterTool';

const isPicked$ = lazyBindValue<boolean>(GROUP, 'isPicked', false);

const canRevert$ = lazyBindValue<boolean>(GROUP, 'canRevert', false);

const editorOptionOff$ = lazyBindValue<string>(GROUP, 'editorOptionOff', '');

/**
 * The unit a slider shows its value in, C# `ControlUnit`; a percentage shows a value of 1 as 100 %.
 */
export type ControlUnit = 'Percent' | 'Degrees' | 'Metres';

/**
 * A value a choice takes, under the id its locale keys carry.
 */
export interface ControlOption {
  readonly id: string;

  readonly value: number;
}

/**
 * A control a style declares, C# `StyleControl`: a slider, or a choice where it lists options. Its
 * value travels as a number, a flag as 0 or 1.
 */
export interface StyleControl {
  /**
   * Its id within its style, which its locale keys carry.
   */
  readonly id: string;

  readonly isAdvanced: boolean;

  /**
   * The range its slider shows, and what a move of the slider snaps to.
   */
  readonly from: number;

  readonly to: number;

  readonly step: number;

  readonly unit: ControlUnit;

  readonly options: readonly ControlOption[];

  /**
   * The control of the same style whose value must be above `needsAbove` for this one to show;
   * empty when it always shows.
   */
  readonly needs: string;

  readonly needsAbove: number;
}

/**
 * A style as it declares itself, C# `StyleDefinition`: the panel draws any style from it.
 */
export interface Style {
  /**
   * Its id, which its locale keys carry.
   */
  readonly id: string;

  /**
   * Whether its player chooses its stones, as in Custom; a curated style names its own.
   */
  readonly hasStoneChoice: boolean;

  readonly controls: readonly StyleControl[];
}

export interface ControlValue {
  readonly id: string;

  readonly value: number;
}

/**
 * A chosen prefab as the Stones row shows it, C# `StoneVerdict`.
 */
export interface Stone {
  readonly prefab: Entity;

  /**
   * The prefab's name, which its `Assets.NAME[…]` locale key carries.
   */
  readonly name: string;

  readonly thumbnail: string;

  /**
   * The image to show where the thumbnail fails to load: the game draws none of the small props.
   */
  readonly fallback: string;

  /**
   * The stones the prefab lists, itself when it is one, and how many of them are laid.
   */
  readonly stones: number;

  readonly laid: number;

  /**
   * Why none of its stones are laid, C# `StoneLeftOut`: their size, the stone limit, which the
   * larger stones alone keep under, or Anarchy, which cannot protect them.
   */
  readonly leftOut: 'size' | 'limit' | 'unprotectable' | null;
}

/**
 * The look the panel shows, C# `LookView`: the picked breakwater's, or what the next one takes.
 */
export interface Look {
  /**
   * The id of its style, which the styles may not list: a breakwater saved by another version of
   * the mod can hold one this version does not know.
   */
  readonly style: string;

  /**
   * A value for each control its style declares.
   */
  readonly values: readonly ControlValue[];

  /**
   * The chosen stones, none for a style that names its own.
   */
  readonly stones: readonly Stone[];
}

/**
 * The null entity, which the game's bindings send for none.
 */
export const NO_ENTITY: Entity = { index: 0, version: 0 };

const look$ = lazyBindValue<Look | null>(GROUP, 'look', null);

const styles$ = lazyBindValue<readonly Style[]>(GROUP, 'styles', []);

const isOutdated$ = lazyBindValue<boolean>(GROUP, 'isOutdated', false);

const refusal$ = lazyBindValue<LocElement | null>(GROUP, 'refusal', null);

const nothingLaid$ = lazyBindValue<LocElement | null>(GROUP, 'nothingLaid', null);

const stone$ = lazyBindValue<Entity>(GROUP, 'stone', NO_ENTITY);

const stoneCategory$ = lazyBindValue<Entity>(GROUP, 'stoneCategory', NO_ENTITY);

const item$ = lazyBindValue<Entity>(GROUP, 'item', NO_ENTITY);

const hasFindIt$ = lazyBindValue<boolean>(GROUP, 'hasFindIt', false);

/**
 * Whether Breakwater Tool is the game's active tool.
 */
export function useIsToolActive(): boolean {
  return useValue(tool.activeTool$).id == BREAKWATER_TOOL_ID;
}

/**
 * Whether the game runs the editor, whose tool options panel hangs from the top of the screen.
 */
export function useIsEditor(): boolean {
  return useValue(tool.isEditor$);
}

/**
 * Whether a breakwater is picked, which Fit to terrain and Delete act on.
 */
export function useIsPicked(): boolean {
  return useValue(isPicked$());
}

/**
 * Whether the picked breakwater changed since it was picked, which Revert undoes.
 */
export function useCanRevert(): boolean {
  return useValue(canRevert$());
}

/**
 * The locale id of Anarchy's editor option while it is off in the editor, where it leaves the
 * stones unprotected; empty otherwise.
 */
export function useEditorOptionOff(): string {
  return useValue(editorOptionOff$());
}

/**
 * The look, or null until the tool wrote it.
 */
export function useLook(): Look | null {
  return useValue(look$());
}

/**
 * The styles the tool offers, in the order it lists them.
 */
export function useStyles(): readonly Style[] {
  return useValue(styles$());
}

/**
 * Whether the look's style takes a choice of stones, which the player makes.
 */
export function useHasStoneChoice(): boolean {
  const look = useLook();
  const styles = useStyles();

  return look != null && styles.some(style => style.id == look.style && style.hasStoneChoice);
}

/**
 * The value a look holds of a control, or undefined where it holds none.
 */
export function valueOf(look: Look, control: string): number | undefined {
  return look.values.find(held => held.id == control)?.value;
}

/**
 * Whether the ground under the picked breakwater changed since its stones were laid.
 */
export function useIsOutdated(): boolean {
  return useValue(isOutdated$());
}

/**
 * Why the tool refused the player's last action, until the next one; null when it did not.
 */
export function useRefusal(): LocElement | null {
  return useValue(refusal$());
}

/**
 * Why the picked breakwater holds no stone, while what it was given passes the stone limit; null
 * otherwise.
 */
export function useNothingLaid(): LocElement | null {
  return useValue(nothingLaid$());
}

/**
 * The stone the Stones row's add tile shows in the asset menu and the category it opens there, or
 * undefined where there is none to open.
 */
export function useStoneToShow():
  | { readonly stone: Entity; readonly category: Entity }
  | undefined {
  const stone = useValue(stone$());
  const category = useValue(stoneCategory$());

  return stone.index == 0 ? undefined : { stone, category };
}

/**
 * The tool's item in the Landscaping menu, which the asset menu keeps selected while it picks
 * stones.
 */
export function useToolItem(): Entity {
  return useValue(item$());
}

/**
 * Whether Find It is loaded: Find It's own bindings are read only where it is, since a binding no
 * mod serves logs a warning at each subscription.
 */
export function useHasFindIt(): boolean {
  return useValue(hasFindIt$());
}

/**
 * Sets one control of the look's style, which lays the picked breakwater again.
 */
export function setControl(id: string, value: number): void {
  trigger(GROUP, 'setControl', id, value);
}

/**
 * Switches the look to a style: a curated one comes with its stones and its defaults and lays the
 * picked breakwater again, and Custom keeps every stone where it is.
 */
export function setStyle(id: string): void {
  trigger(GROUP, 'setStyle', id);
}

export function removeStone(prefab: Entity): void {
  trigger(GROUP, 'removeStone', prefab);
}

/**
 * A click on an asset of the asset menu while the tool picks stones: a stone leaves the choice, and
 * a prop the tool can lay joins it. The toolbar selects it as on the game's own click, which gives
 * anything else to its own tool and marks the asset there once the tool is left.
 */
export function toggleStone(prefab: Entity): void {
  trigger(GROUP, 'toggleStone', prefab);
  toolbar.selectAsset(prefab, true);
}

/**
 * Draws another arrangement of the same look.
 */
export function reshuffle(): void {
  trigger(GROUP, 'reshuffle');
}

/**
 * Clears the plants inside the picked breakwater's outline.
 */
export function clearVegetation(): void {
  trigger(GROUP, 'clearVegetation');
}

/**
 * Whether the toolbar is on a category, whose menu another mod may hide, as Find It does under its
 * panel.
 */
export function useIsCategoryShown(category: Entity | undefined): boolean {
  const shown = useValue(toolbar.selectedAssetCategory$);

  return category != null && entityEquals(shown, category);
}

/**
 * Whether the asset menu is open, on any category; the tool's own button opens the tool without it.
 */
export function useIsAssetMenuShown(): boolean {
  return useValue(toolbar.selectedAssetCategory$).index != 0;
}

/**
 * Opens the asset menu on a stone's category with the tool kept: the toolbar offers the stone,
 * which the tool takes as the asset the menu shows, adding no stone.
 */
export function showStone(stone: Entity): void {
  toolbar.selectAsset(stone, true);
}

/**
 * Activates the tool, or leaves it for the default tool when it is active.
 */
export function toggleTool(): void {
  trigger(GROUP, 'toggleTool');
}

/**
 * Lays the picked breakwater again on the terrain as it now is.
 */
export function fitPicked(): void {
  trigger(GROUP, 'fit');
}

/**
 * Puts the picked breakwater back as it stood when picked.
 */
export function revertPicked(): void {
  trigger(GROUP, 'revert');
}

/**
 * Deletes the picked breakwater and its stones.
 */
export function deletePicked(): void {
  trigger(GROUP, 'delete');
}
