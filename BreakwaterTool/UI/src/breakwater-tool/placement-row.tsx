import { preloadImages } from 'cs2/utils';
import type { ReactElement } from 'react';
import dumpedSrc from '../icons/breakwater-dumped.svg';
import laidSrc from '../icons/breakwater-laid.svg';
import { useTranslate } from '../utils';
import * as bindings from '../utils/bindings';
import { AutoNavigationScope } from '../vanilla-modules/game-ui/common/focus/auto-navigation-scope';
import { TooltipLayout } from '../vanilla-modules/game-ui/common/tooltip/description-tooltip/description-tooltip';
import { OptionButton } from './option-button';
import { Row } from './row';
import * as styles from './placement-row.module.scss';

preloadImages([dumpedSrc, laidSrc]);

/**
 * The control the placement reads and sets, C# `BreakwaterParameters.Tumble`: none for stones laid
 * in rows, some for stones dumped.
 */
const TUMBLE = 'Tumble';

/**
 * The tumble a look takes as its placement turns to Dumped.
 */
const DUMPED_TUMBLE = 0.35;

export interface PlacementRowProps {
  /**
   * The look, of a style whose player chooses the stones.
   */
  readonly look: bindings.Look;
}

/**
 * The placement of the stones a player chooses: laid in rows, or dumped at every angle, whose
 * tumble then shows among the style's controls.
 */
export function PlacementRow({ look }: Readonly<PlacementRowProps>): ReactElement {
  const translate = useTranslate();

  const isDumped = (bindings.valueOf(look, TUMBLE) ?? 0) > 0;

  return (
    <Row
      title={translate('BreakwaterTool.Tool.PLACEMENT')}
      description={translate('BreakwaterTool.Tool.ROW_DESCRIPTION[Placement]')}>
      <AutoNavigationScope>
        <OptionButton
          className={styles.placementRowLaid}
          focusKey='laid'
          src={laidSrc}
          selected={!isDumped}
          tooltip={
            <TooltipLayout
              title={translate('BreakwaterTool.Tool.PLACEMENT_VALUE[Laid]')}
              description={translate('BreakwaterTool.Tool.PLACEMENT_DESCRIPTION[Laid]')}
            />
          }
          onSelect={() => {
            bindings.setControl(TUMBLE, 0);
          }}
        />

        <OptionButton
          className={styles.placementRowDumped}
          focusKey='dumped'
          src={dumpedSrc}
          selected={isDumped}
          tooltip={
            <TooltipLayout
              title={translate('BreakwaterTool.Tool.PLACEMENT_VALUE[Dumped]')}
              description={translate('BreakwaterTool.Tool.PLACEMENT_DESCRIPTION[Dumped]')}
            />
          }
          onSelect={() => {
            if (!isDumped) {
              bindings.setControl(TUMBLE, DUMPED_TUMBLE);
            }
          }}
        />
      </AutoNavigationScope>
    </Row>
  );
}
