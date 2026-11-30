import type { Look, Stone, Style, StyleControl } from '../utils/bindings';

/**
 * A slider as the tool writes one, over 0 to 100 % unless changed.
 */
export function sliderOf(id: string, changes: Partial<StyleControl> = {}): StyleControl {
  return {
    id,
    isAdvanced: false,
    from: 0,
    to: 1,
    step: 0.05,
    unit: 'Percent',
    options: [],
    needs: '',
    needsAbove: 0,
    ...changes
  };
}

/**
 * A choice as the tool writes one: its options by id, each with its value.
 */
export function choiceOf(id: string, options: Readonly<Record<string, number>>): StyleControl {
  return sliderOf(id, {
    from: 0,
    to: 0,
    step: 0,
    options: Object.entries(options).map(([option, value]) => ({ id: option, value }))
  });
}

function advanced(control: StyleControl): StyleControl {
  return { ...control, isAdvanced: true };
}

/**
 * A curated style for the tests of the panel, which draws any declaration: its stones its own, a
 * few sliders, a slider under Advanced. It stands for Rock armour, whose ranges the C# side alone
 * holds.
 */
export const ROCK_ARMOUR: Style = {
  id: 'RockArmour',
  hasStoneChoice: false,
  controls: [
    sliderOf('Density', { from: 0.25 }),
    sliderOf('Roughness'),
    sliderOf('Variety'),
    sliderOf('Depth', { from: 0.25, to: 0.75 }),
    advanced(sliderOf('Slope'))
  ]
};

/**
 * A style whose player chooses the stones, for the tests of the panel: sliders in each unit,
 * choices, controls under Advanced, and controls that show only with another. It stands for Custom,
 * whose controls the C# side alone holds.
 */
export const CUSTOM: Style = {
  id: 'Custom',
  hasStoneChoice: true,
  controls: [
    sliderOf('Density', { from: 0.5, to: 4 }),
    sliderOf('Embed', { to: 0.9 }),
    sliderOf('Irregularity', { to: 0.5, step: 0.01 }),
    ...[
      sliderOf('RowRatio', { from: 0.5, to: 2, step: 0.01 }),
      sliderOf('TurnJitter', { to: 180, step: 1, unit: 'Degrees' }),
      sliderOf('Mixing'),
      sliderOf('SizeTolerance', { to: 5 }),
      sliderOf('LevelTops'),
      sliderOf('FollowSlope'),
      sliderOf('Tumble', { from: 0.05, needs: 'Tumble', needsAbove: 0 }),
      choiceOf('IsLongAxisAcross', { Along: 0, Across: 1 }),
      choiceOf('Layers', { One: 1, Two: 2 }),
      sliderOf('UnderLayerDepth', { needs: 'Layers', needsAbove: 1 }),
      sliderOf('ToeShare'),
      sliderOf('LevelHeight', { to: 20, step: 0.5, unit: 'Metres' }),
      sliderOf('ToeCarry', { to: 90, step: 5, unit: 'Degrees' }),
      choiceOf('HasFlushEnds', { Off: 0, On: 1 })
    ].map(control => advanced(control))
  ]
};

/**
 * A look of the curated fixture as the tool writes one, a value for each control.
 */
export function rockArmourLook(): Look {
  return lookOf(ROCK_ARMOUR.id, {
    Density: 1,
    Roughness: 0,
    Variety: 0.3,
    Depth: 0.5,
    Slope: 1
  });
}

/**
 * A look of the Custom fixture as the tool writes one, a value for each control.
 */
export function customLook(
  values: Readonly<Record<string, number>> = {},
  stones: readonly Stone[] = []
): Look {
  return lookOf(
    CUSTOM.id,
    {
      Density: 1.9047619,
      Embed: 0.5,
      Irregularity: 0.03,
      RowRatio: 0.9333333,
      TurnJitter: 6,
      Mixing: 0.3,
      SizeTolerance: 0.15,
      LevelTops: 0.5,
      FollowSlope: 1,
      Tumble: 0,
      IsLongAxisAcross: 0,
      Layers: 1,
      UnderLayerDepth: 0.4,
      ToeShare: 0.4,
      LevelHeight: 2,
      ToeCarry: 30,
      HasFlushEnds: 1,
      ...values
    },
    stones
  );
}

/**
 * A look as the tool writes one: a style's id, its control values, and the stones.
 */
export function lookOf(
  style: string,
  values: Readonly<Record<string, number>>,
  stones: readonly Stone[] = []
): Look {
  return {
    style,
    values: Object.entries(values).map(([id, value]) => ({ id, value })),
    stones
  };
}

/**
 * A chosen prefab that lays every stone it lists, for the tests of the panel.
 */
export function stoneOf(index: number, changes: Partial<Stone> = {}): Stone {
  return {
    prefab: { index, version: 1 },
    name: `Stone${index}`,
    thumbnail: `thumbnail://stone/${index}`,
    fallback: `Media/fallback/${index}.svg`,
    stones: 1,
    laid: 1,
    isUnprotectable: false,
    ...changes
  };
}

/**
 * The title of a control's row, which the tests render as its localization id.
 */
export function controlTitle(style: string, control: string): string {
  return `BreakwaterTool.Style.CONTROL[${style}][${control}]`;
}

/**
 * The titles of the rows on screen that are a style's controls, in order.
 */
export function controlsShown(): readonly string[] {
  return [...document.querySelectorAll('[class*="label_"]')]
    .map(element => element.textContent ?? '')
    .filter(title => title.startsWith('BreakwaterTool.Style.CONTROL['));
}

/**
 * The value a control's row shows, the row found by its title.
 */
export function shownValue(style: string, control: string): string | null | undefined {
  const title = controlTitle(style, control);
  const label = [...document.querySelectorAll('[class*="label_"]')].find(
    element => element.textContent == title
  );

  // The game's row holds its label, then its content, the value first.
  return label?.nextElementSibling?.firstElementChild?.textContent;
}
