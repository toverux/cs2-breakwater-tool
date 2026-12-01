import { Localized } from 'cs2/l10n';
import { preloadImages } from 'cs2/utils';
import type { ReactElement } from 'react';
import clearVegetationSrc from '../icons/breakwater-clear-vegetation.svg';
import deleteSrc from '../icons/breakwater-delete.svg';
import fitSrc from '../icons/breakwater-fit.svg';
import reshuffleSrc from '../icons/breakwater-reshuffle.svg';
import revertSrc from '../icons/breakwater-revert.svg';
import { useTranslate } from '../utils';
import * as bindings from '../utils/bindings';
import { AutoNavigationScope } from '../vanilla-modules/game-ui/common/focus/auto-navigation-scope';
import { TooltipLayout } from '../vanilla-modules/game-ui/common/tooltip/description-tooltip/description-tooltip';
import { Advanced } from './advanced';
import { ChoiceRow } from './choice-row';
import { ControlRow } from './control-row';
import { OptionButton } from './option-button';
import { PlacementRow } from './placement-row';
import { Described, Row } from './row';
import { StonesRow } from './stones-row';
import { StyleRow } from './style-row';
import * as styles from './tool-options.module.scss';

// Loaded with the game's UI and held for the session, so the panel's icons show at once.
preloadImages([clearVegetationSrc, deleteSrc, fitSrc, reshuffleSrc, revertSrc]);

/**
 * The tool's sections in the game's tool options panel, in a game and in the editor: the look of
 * the picked breakwater, which is also what the next one drawn takes, then what acts on the picked
 * one. The look is a style, then whatever that style declares: its controls, those it keeps under
 * Advanced, and its stones where its player chooses them.
 */
export function ToolOptions(): ReactElement {
  const translate = useTranslate();

  const isPicked = bindings.useIsPicked();

  const canRevert = bindings.useCanRevert();

  const isOutdated = bindings.useIsOutdated();

  const refusal = bindings.useRefusal();

  const nothingLaid = bindings.useNothingLaid();

  const editorOption = bindings.useEditorOptionOff();

  const look = bindings.useLook();

  return (
    <>
      {editorOption && (
        <div className={styles.toolOptionsWarning}>
          {translate('BreakwaterTool.Tool.EDITOR_OPTION_OFF')?.replace(
            '{OPTION}',
            translate(editorOption) ?? editorOption
          )}
        </div>
      )}

      {/* The tool's tooltip says it too, but the game draws it only over the city, never over a
          panel, where a change made in the panel, the asset menu or Find It leaves the cursor. */}
      {refusal && (
        <div className={styles.toolOptionsAlert}>
          <Localized value={refusal} />
        </div>
      )}

      {nothingLaid && (
        <div className={styles.toolOptionsAlert}>
          <Localized value={nothingLaid} />
        </div>
      )}

      {isOutdated && (
        <div className={styles.toolOptionsOutdated}>
          {translate('BreakwaterTool.Tool.OUTDATED')}
        </div>
      )}

      {look && <LookSections look={look} />}

      <Row
        title={translate('BreakwaterTool.Tool.BREAKWATER')}
        description={translate('BreakwaterTool.Tool.ROW_DESCRIPTION[Breakwater]')}>
        <AutoNavigationScope>
          <OptionButton
            className={styles.toolOptionsFit}
            focusKey='fit'
            src={fitSrc}
            disabled={!isPicked}
            tooltip={
              <TooltipLayout
                title={translate('BreakwaterTool.Tool.FIT')}
                description={translate('BreakwaterTool.Tool.FIT_DESCRIPTION')}
              />
            }
            onSelect={bindings.fitPicked}
          />

          <OptionButton
            className={styles.toolOptionsReshuffle}
            focusKey='reshuffle'
            src={reshuffleSrc}
            disabled={!isPicked}
            tooltip={
              <TooltipLayout
                title={translate('BreakwaterTool.Tool.RESHUFFLE')}
                description={translate('BreakwaterTool.Tool.RESHUFFLE_DESCRIPTION')}
              />
            }
            onSelect={bindings.reshuffle}
          />

          <OptionButton
            className={styles.toolOptionsClearVegetation}
            focusKey='clear-vegetation'
            src={clearVegetationSrc}
            disabled={!isPicked}
            tooltip={
              <TooltipLayout
                title={translate('BreakwaterTool.Tool.CLEAR_VEGETATION')}
                description={translate('BreakwaterTool.Tool.CLEAR_VEGETATION_DESCRIPTION')}
              />
            }
            onSelect={bindings.clearVegetation}
          />

          <OptionButton
            className={styles.toolOptionsRevert}
            focusKey='revert'
            src={revertSrc}
            disabled={!canRevert}
            tooltip={
              <TooltipLayout
                title={translate('BreakwaterTool.Tool.REVERT')}
                description={translate('BreakwaterTool.Tool.REVERT_DESCRIPTION')}
              />
            }
            onSelect={bindings.revertPicked}
          />

          <OptionButton
            className={styles.toolOptionsDelete}
            focusKey='delete'
            src={deleteSrc}
            disabled={!isPicked}
            tooltip={
              <TooltipLayout
                title={translate('BreakwaterTool.Tool.DELETE')}
                description={translate('BreakwaterTool.Tool.DELETE_DESCRIPTION')}
              />
            }
            onSelect={bindings.deletePicked}
          />
        </AutoNavigationScope>
      </Row>
    </>
  );
}

interface LookSectionsProps {
  readonly look: bindings.Look;
}

function LookSections({ look }: Readonly<LookSectionsProps>): ReactElement {
  const translate = useTranslate();

  const all = bindings.useStyles();

  const style = all.find(known => known.id == look.style);

  return (
    <>
      <StyleRow choices={all} chosen={style} />

      {!style && (
        <div className={styles.toolOptionsNote}>
          {translate('BreakwaterTool.Tool.STYLE_UNKNOWN_NOTE')}
        </div>
      )}

      {style?.hasStoneChoice && (
        <>
          <div className={styles.toolOptionsNote}>
            {translate('BreakwaterTool.Tool.CUSTOM_NOTE')}
          </div>

          <StonesRow stones={look.stones} />

          <PlacementRow look={look} />
        </>
      )}

      {style && <Controls style={style} look={look} isAdvanced={false} />}

      <Described description={translate('BreakwaterTool.Tool.ROW_DESCRIPTION[Toe]')}>
        <div className={styles.toolOptionsLegend}>
          <div className={styles.toolOptionsLegendToe} />
          {translate('BreakwaterTool.Tool.TOE_LEGEND')}
        </div>
      </Described>

      {style?.controls.some(control => control.isAdvanced) && (
        <Advanced>
          <Controls style={style} look={look} isAdvanced={true} />
        </Advanced>
      )}
    </>
  );
}

interface ControlsProps {
  readonly style: bindings.Style;

  readonly look: bindings.Look;

  /**
   * Whether to show the controls the style keeps under Advanced, or the others.
   */
  readonly isAdvanced: boolean;
}

/**
 * The rows of the controls a style declares, in its order: a slider each, or a choice for a control
 * that lists options. A control that needs another's value shows only while it has it.
 */
function Controls({ style, look, isAdvanced }: Readonly<ControlsProps>): ReactElement {
  const shown = style.controls.filter(
    control =>
      control.isAdvanced == isAdvanced &&
      (!control.needs || (bindings.valueOf(look, control.needs) ?? 0) > control.needsAbove)
  );

  return (
    <>
      {shown.map(control => {
        const value = bindings.valueOf(look, control.id);

        // Never for a look fitted to its style, which holds a value for each of its controls.
        if (value == null) {
          return null;
        }

        const ControlKind = control.options.length ? ChoiceRow : ControlRow;

        return <ControlKind key={control.id} styleId={style.id} control={control} value={value} />;
      })}
    </>
  );
}
