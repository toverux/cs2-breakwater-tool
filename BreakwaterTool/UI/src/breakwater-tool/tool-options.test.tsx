import { afterEach, describe, expect, it } from 'bun:test';
import { act, cleanup, fireEvent, render, screen } from '@testing-library/react';
import acrossSrc from '../icons/breakwater-axis-across.svg';
import clearVegetationSrc from '../icons/breakwater-clear-vegetation.svg';
import deleteSrc from '../icons/breakwater-delete.svg';
import dumpedSrc from '../icons/breakwater-dumped.svg';
import fitSrc from '../icons/breakwater-fit.svg';
import laidSrc from '../icons/breakwater-laid.svg';
import twoLayersSrc from '../icons/breakwater-layers-two.svg';
import reshuffleSrc from '../icons/breakwater-reshuffle.svg';
import revertSrc from '../icons/breakwater-revert.svg';
import {
  getTriggers,
  type RecordedTrigger,
  resetBindings,
  setBinding,
  setTranslations
} from '../testing/game-setup';
import { button } from '../testing/queries';
import type { Look } from '../utils/bindings';
import {
  CUSTOM,
  controlsShown,
  controlTitle,
  customLook,
  lookOf,
  ROCK_ARMOUR,
  rockArmourLook,
  shownValue,
  stoneOf
} from './look-fixture';
import { ToolOptions } from './tool-options';

const GROUP = 'breakwaterTool.tool';

// The tumble a breakwater takes as its placement turns to Dumped, and one set under Advanced.
const DUMPED_TUMBLE = 0.35;
const OWN_TUMBLE = 0.6;

const OPEN_SRC = 'Media/Glyphs/ThickStrokeArrowDown.svg';

// What Anarchy's settings name its editor option, as the C# side binds it.
const OPTION_ID = 'Options.OPTION[Anarchy.AnarchyModSettings.AnarchyComponentsInEditor]';

afterEach(() => {
  cleanup();
  resetBindings();
});

interface ToolState {
  readonly isPicked: boolean;

  readonly canRevert: boolean;

  readonly editorOptionOff?: string;

  readonly isOutdated?: boolean;

  /**
   * The look the tool wrote; null as before a city gave the tool its prefabs.
   */
  readonly look?: Look | null;
}

/**
 * Sets the bindings the panel reads, before it renders.
 */
function setState({
  isPicked,
  canRevert,
  editorOptionOff = '',
  isOutdated = false,
  look = rockArmourLook()
}: ToolState): void {
  setBinding(GROUP, 'isPicked', isPicked);
  setBinding(GROUP, 'canRevert', canRevert);
  setBinding(GROUP, 'editorOptionOff', editorOptionOff);
  setBinding(GROUP, 'isOutdated', isOutdated);
  setBinding(GROUP, 'refusal', null);
  setBinding(GROUP, 'nothingLaid', null);
  setBinding(GROUP, 'look', look);
  setBinding(GROUP, 'styles', [ROCK_ARMOUR, CUSTOM]);
  setBinding(GROUP, 'hasFindIt', false);
  setBinding('toolbar', 'selectedAssetCategory', { index: 0, version: 0 });
}

function isEnabled(icon: string): boolean {
  return !button(icon).hasAttribute('disabled');
}

function isLit(icon: string): boolean {
  return button(icon).classList.contains('selected');
}

// The commands the panel sent the tool, apart from the sounds vanilla buttons play.
function toolTriggers(): readonly RecordedTrigger[] {
  return getTriggers().filter(({ event }) => event.startsWith(`${GROUP}.`));
}

/**
 * The titles on screen that the panel's own sections and a style's controls carry, in the
 * document's order: the look's rows and notes, then the actions.
 */
function titlesInOrder(): readonly string[] {
  return [...document.querySelectorAll('*')]
    .map(element =>
      // An element's own text, without its children's: the toe's legend holds its line beside it.
      [...element.childNodes]
        .filter(node => node.nodeType == Node.TEXT_NODE)
        .map(node => node.textContent)
        .join('')
    )
    .filter(text => /^BreakwaterTool\.(?:Tool\.[A-Z_]+|Style\.CONTROL\[\w+\]\[\w+\])$/u.test(text));
}

function clickAll(): void {
  for (const icon of [fitSrc, revertSrc, deleteSrc]) {
    fireEvent.click(button(icon));
  }
}

describe(`the tool's options`, () => {
  it(`fit, revert and delete the picked breakwater from their buttons`, () => {
    setState({ isPicked: true, canRevert: true });

    render(<ToolOptions />);

    clickAll();

    expect(toolTriggers()).toEqual([
      { event: `${GROUP}.fit`, args: [] },
      { event: `${GROUP}.revert`, args: [] },
      { event: `${GROUP}.delete`, args: [] }
    ]);
  });

  it(`disable every button while nothing is picked`, () => {
    setState({ isPicked: false, canRevert: false });

    render(<ToolOptions />);

    clickAll();

    expect([isEnabled(fitSrc), isEnabled(revertSrc), isEnabled(deleteSrc)]).toEqual([
      false,
      false,
      false
    ]);
    expect(toolTriggers()).toEqual([]);
  });

  it(`enable Revert once the picked breakwater changed`, () => {
    setState({ isPicked: true, canRevert: false });

    render(<ToolOptions />);

    expect([isEnabled(fitSrc), isEnabled(revertSrc), isEnabled(deleteSrc)]).toEqual([
      true,
      false,
      true
    ]);

    act(() => setBinding(GROUP, 'canRevert', true));

    expect(isEnabled(revertSrc)).toBe(true);
  });

  it(`warn that Anarchy's editor option is off, naming it`, () => {
    setTranslations({
      'BreakwaterTool.Tool.EDITOR_OPTION_OFF': `Turn on "{OPTION}".`,
      [OPTION_ID]: 'Anarchy Components In Editor'
    });
    setState({ isPicked: false, canRevert: false, editorOptionOff: OPTION_ID });

    render(<ToolOptions />);

    expect(screen.queryByText(`Turn on "Anarchy Components In Editor".`)).not.toBeNull();
  });

  it(`show the section and the toe's legend, with no warning while Anarchy's option is on`, () => {
    setState({ isPicked: false, canRevert: false });

    render(<ToolOptions />);

    expect(screen.queryByText('BreakwaterTool.Tool.BREAKWATER')).not.toBeNull();
    expect(screen.queryByText('BreakwaterTool.Tool.TOE_LEGEND')).not.toBeNull();
    expect(screen.queryByText('BreakwaterTool.Tool.EDITOR_OPTION_OFF')).toBeNull();
  });

  it(`show the Breakwater section alone until the tool wrote its look`, () => {
    setState({ isPicked: false, canRevert: false, look: null });

    render(<ToolOptions />);

    expect(screen.queryByText('BreakwaterTool.Tool.BREAKWATER')).not.toBeNull();
    expect(screen.queryByText('BreakwaterTool.Tool.STYLE')).toBeNull();
    expect(screen.queryByText('BreakwaterTool.Tool.TOE_LEGEND')).toBeNull();
  });

  it(`show a curated style's own controls and no others, the rest under Advanced, then the actions`, () => {
    setState({ isPicked: true, canRevert: false });

    render(<ToolOptions />);

    expect(titlesInOrder()).toEqual([
      'BreakwaterTool.Tool.STYLE',
      controlTitle('RockArmour', 'Density'),
      controlTitle('RockArmour', 'Roughness'),
      controlTitle('RockArmour', 'Variety'),
      controlTitle('RockArmour', 'Depth'),
      'BreakwaterTool.Tool.TOE_LEGEND',
      'BreakwaterTool.Tool.ADVANCED',
      'BreakwaterTool.Tool.BREAKWATER'
    ]);
  });

  it(`show Custom's note, stones and placement, then its controls, the rest under Advanced`, () => {
    setState({ isPicked: true, canRevert: false, look: customLook({}, [stoneOf(1)]) });

    render(<ToolOptions />);

    expect(titlesInOrder()).toEqual([
      'BreakwaterTool.Tool.STYLE',
      'BreakwaterTool.Tool.CUSTOM_NOTE',
      'BreakwaterTool.Tool.STONES',
      'BreakwaterTool.Tool.PLACEMENT',
      controlTitle('Custom', 'Density'),
      controlTitle('Custom', 'Embed'),
      controlTitle('Custom', 'Irregularity'),
      'BreakwaterTool.Tool.TOE_LEGEND',
      'BreakwaterTool.Tool.ADVANCED',
      'BreakwaterTool.Tool.BREAKWATER'
    ]);
  });

  it(`show, under Advanced, Custom's other controls but those of a choice not taken`, () => {
    setState({ isPicked: false, canRevert: false, look: customLook() });

    render(<ToolOptions />);

    fireEvent.click(button(OPEN_SRC));

    const advanced = CUSTOM.controls
      .filter(control => control.isAdvanced)
      .map(control => control.id);

    const shown = controlsShown();

    // The tumble shows with stones dumped, and the under layer's depth with two layers.
    expect(advanced.filter(id => !shown.includes(controlTitle('Custom', id)))).toEqual([
      'Tumble',
      'UnderLayerDepth'
    ]);

    act(() => setBinding(GROUP, 'look', customLook({ Tumble: DUMPED_TUMBLE, Layers: 2 })));

    expect(controlsShown()).toEqual(CUSTOM.controls.map(({ id }) => controlTitle('Custom', id)));
  });

  it(`set a control of a few values from its buttons, the current one lit`, () => {
    setState({ isPicked: false, canRevert: false, look: customLook({ Layers: 2 }) });

    render(<ToolOptions />);

    fireEvent.click(button(OPEN_SRC));

    expect([isLit(twoLayersSrc), isLit(acrossSrc)]).toEqual([true, false]);

    fireEvent.click(button(acrossSrc));

    expect(toolTriggers()).toEqual([
      { event: `${GROUP}.setControl`, args: ['IsLongAxisAcross', 1] }
    ]);
  });

  it(`reshuffle and clear the vegetation of the picked breakwater only`, () => {
    setState({ isPicked: false, canRevert: false });

    render(<ToolOptions />);

    expect([isEnabled(reshuffleSrc), isEnabled(clearVegetationSrc)]).toEqual([false, false]);

    act(() => setBinding(GROUP, 'isPicked', true));

    fireEvent.click(button(reshuffleSrc));
    fireEvent.click(button(clearVegetationSrc));

    expect(toolTriggers()).toEqual([
      { event: `${GROUP}.reshuffle`, args: [] },
      { event: `${GROUP}.clearVegetation`, args: [] }
    ]);
  });

  // The game draws the tool's own tooltip only over the city, never over a panel, where a change
  // made in the panel, the asset menu or Find It leaves the cursor.
  it(`say why the tool refused a change, or laid none, with the values the reason holds`, () => {
    setTranslations({ 'BreakwaterTool.Tool.OVER_LIMIT': 'More stones than the limit of {LIMIT}' });

    const said: boolean[] = [];

    for (const binding of ['refusal', 'nothingLaid']) {
      setState({ isPicked: true, canRevert: false });

      // As the game writes a LocalizedString, its type named in each element.
      setBinding(GROUP, binding, {
        __Type: 'Game.UI.Localization.LocalizedString',
        id: 'BreakwaterTool.Tool.OVER_LIMIT',
        value: null,
        args: {
          LIMIT: { __Type: 'Game.UI.Localization.LocalizedNumber', value: 400, signed: false }
        }
      });

      render(<ToolOptions />);
      said.push(screen.queryByText(`More stones than the limit of 400`) != null);

      act(() => setBinding(GROUP, binding, null));
      said.push(screen.queryByText(`More stones than the limit of 400`) != null);

      cleanup();
    }

    expect(said).toEqual([true, false, true, false]);
  });

  it(`say that the terrain changed under the picked breakwater, Fit left as any button`, () => {
    setState({ isPicked: true, canRevert: false });

    render(<ToolOptions />);

    expect(screen.queryByText('BreakwaterTool.Tool.OUTDATED')).toBeNull();

    act(() => setBinding(GROUP, 'isOutdated', true));

    expect(screen.queryByText('BreakwaterTool.Tool.OUTDATED')).not.toBeNull();

    // Lit, the button would read as a mode that is on.
    expect(isLit(fitSrc)).toBe(false);
  });

  it(`name the look's style, and say one this version does not know with no control`, () => {
    setTranslations({ 'BreakwaterTool.Style.NAME[RockArmour]': 'Rock Armour' });
    setState({ isPicked: true, canRevert: false });

    render(<ToolOptions />);

    expect(screen.queryByText('Rock Armour')).not.toBeNull();

    act(() => setBinding(GROUP, 'look', lookOf('FromALaterBuild', { Later: 1 })));

    expect(screen.queryByText('Rock Armour')).toBeNull();

    expect(titlesInOrder()).toEqual([
      'BreakwaterTool.Tool.STYLE',
      'BreakwaterTool.Tool.STYLE_UNKNOWN',
      'BreakwaterTool.Tool.STYLE_UNKNOWN_NOTE',
      'BreakwaterTool.Tool.TOE_LEGEND',
      'BreakwaterTool.Tool.BREAKWATER'
    ]);
  });

  it(`offer each style by its name and its description, and set the one chosen`, async () => {
    setState({ isPicked: false, canRevert: false });

    render(<ToolOptions />);

    // A style's name shows as its locale key gives it, its id without one.
    fireEvent.click(screen.getByText('RockArmour'));

    expect(await screen.findByText('BreakwaterTool.Style.DESCRIPTION[RockArmour]')).not.toBeNull();

    fireEvent.click(screen.getByText('BreakwaterTool.Style.DESCRIPTION[Custom]'));

    expect(toolTriggers()).toEqual([{ event: `${GROUP}.setStyle`, args: ['Custom'] }]);
  });

  it(`choose between stones laid and dumped, which is the tumble`, () => {
    setState({ isPicked: true, canRevert: false, look: customLook() });

    render(<ToolOptions />);

    expect([isLit(laidSrc), isLit(dumpedSrc)]).toEqual([true, false]);

    // Laid already: a click on it changes nothing a re-lay would show.
    fireEvent.click(button(dumpedSrc));

    expect(toolTriggers()).toEqual([
      { event: `${GROUP}.setControl`, args: ['Tumble', DUMPED_TUMBLE] }
    ]);

    act(() => setBinding(GROUP, 'look', customLook({ Tumble: OWN_TUMBLE })));

    expect([isLit(laidSrc), isLit(dumpedSrc)]).toEqual([false, true]);

    // Dumped already: its tumble, set under Advanced, is kept.
    fireEvent.click(button(dumpedSrc));
    fireEvent.click(button(laidSrc));

    expect(toolTriggers().slice(1)).toEqual([
      { event: `${GROUP}.setControl`, args: ['Tumble', 0] }
    ]);
  });

  it(`show a control's value in its unit`, () => {
    setState({ isPicked: false, canRevert: false, look: customLook() });

    render(<ToolOptions />);

    fireEvent.click(button(OPEN_SRC));

    expect(
      ['Density', 'Irregularity', 'TurnJitter', 'LevelHeight'].map(id => shownValue('Custom', id))
    ).toEqual(['190 %', '3 %', '6°', '2.0 m']);
  });
});
