import { trigger, useValue } from 'cs2/api';
import { type Entity, tool, toolbar } from 'cs2/bindings';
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

  readonly isUnprotectable: boolean;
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
 * How stones are added in the editor, which has no asset menu: through Find It, or not at all
 * without it; empty in a game.
 */
export type StonesHint = '' | 'FindIt' | 'NoFindIt';

const NO_ENTITY: Entity = { index: 0, version: 0 };

const look$ = lazyBindValue<Look | null>(GROUP, 'look', null);

const styles$ = lazyBindValue<readonly Style[]>(GROUP, 'styles', []);

const isOutdated$ = lazyBindValue<boolean>(GROUP, 'isOutdated', false);

const stoneCategory$ = lazyBindValue<Entity>(GROUP, 'stoneCategory', NO_ENTITY);

const stonesHint$ = lazyBindValue<StonesHint>(GROUP, 'stonesHint', '');

/**
 * Whether Breakwater Tool is the game's active tool.
 */
export function useIsToolActive(): boolean {
  return useValue(tool.activeTool$).id == BREAKWATER_TOOL_ID;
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
 * The asset menu's category of stones, or undefined where there is none to open.
 */
export function useStoneCategory(): Entity | undefined {
  const category = useValue(stoneCategory$());

  return category.index == 0 ? undefined : category;
}

export function useStonesHint(): StonesHint {
  return useValue(stonesHint$());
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
 * Whether the asset menu shows a category.
 */
export function useIsCategoryShown(category: Entity | undefined): boolean {
  const shown = useValue(toolbar.selectedAssetCategory$);

  return category != null && shown.index == category.index && shown.version == category.version;
}

/**
 * Opens the asset menu on a category with the tool kept: the tool is told first, so that it takes
 * the asset the menu then offers, the one last selected there, as shown and not as chosen.
 * Call it only while the menu shows another category: selecting the one it shows offers the tool
 * its selected asset again, as a click on that asset does, which adds it.
 */
export function openStoneCategory(category: Entity): void {
  trigger(GROUP, 'expectOffer');
  toolbar.selectAssetCategory(category);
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
