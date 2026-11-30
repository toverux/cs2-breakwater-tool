import { preloadImages } from 'cs2/utils';
import type { ReactElement } from 'react';
import acrossSrc from '../icons/breakwater-axis-across.svg';
import alongSrc from '../icons/breakwater-axis-along.svg';
import flushOffSrc from '../icons/breakwater-flush-off.svg';
import flushOnSrc from '../icons/breakwater-flush-on.svg';
import oneLayerSrc from '../icons/breakwater-layers-one.svg';
import twoLayersSrc from '../icons/breakwater-layers-two.svg';
import { useTranslate } from '../utils';
import * as bindings from '../utils/bindings';
import { AutoNavigationScope } from '../vanilla-modules/game-ui/common/focus/auto-navigation-scope';
import { TooltipLayout } from '../vanilla-modules/game-ui/common/tooltip/description-tooltip/description-tooltip';
import { OptionButton } from './option-button';
import { Row } from './row';
import * as styles from './choice-row.module.scss';

/**
 * The icon of each option of each choice a style declares, by style, control, and option.
 */
const ICONS: Readonly<Record<string, string>> = {
  'Custom/HasFlushEnds/Off': flushOffSrc,
  'Custom/HasFlushEnds/On': flushOnSrc,
  'Custom/IsLongAxisAcross/Across': acrossSrc,
  'Custom/IsLongAxisAcross/Along': alongSrc,
  'Custom/Layers/One': oneLayerSrc,
  'Custom/Layers/Two': twoLayersSrc
};

/**
 * The game's image for what has none: the map's lookup may miss, though C# `LookContractTests`
 * holds an icon here for each option the styles declare.
 */
const PLACEHOLDER_SRC = 'Media/Placeholder.svg';

// Loaded with the game's UI and held for the session, so the icons show at once.
preloadImages(Object.values(ICONS));

export interface ChoiceRowProps {
  /**
   * The id of the style that declares the control, which its locale keys carry.
   */
  readonly styleId: string;

  readonly control: bindings.StyleControl;

  /**
   * The control's value as the look holds it.
   */
  readonly value: number;
}

/**
 * A style's control of a few values as a row of buttons, the current one lit.
 */
export function ChoiceRow({ styleId, control, value }: Readonly<ChoiceRowProps>): ReactElement {
  const translate = useTranslate();

  const key = `[${styleId}][${control.id}]`;

  return (
    <Row
      title={translate(`BreakwaterTool.Style.CONTROL${key}`)}
      description={translate(`BreakwaterTool.Style.CONTROL_DESCRIPTION${key}`)}>
      <AutoNavigationScope>
        {control.options.map(option => (
          <OptionButton
            key={option.id}
            className={styles.choiceRowOption}
            focusKey={`control-${control.id}-${option.id}`}
            src={ICONS[`${styleId}/${control.id}/${option.id}`] ?? PLACEHOLDER_SRC}
            selected={option.value == value}
            tooltip={
              <TooltipLayout
                title={translate(`BreakwaterTool.Style.CONTROL_VALUE${key}[${option.id}]`)}
                description={translate(
                  `BreakwaterTool.Style.CONTROL_VALUE_DESCRIPTION${key}[${option.id}]`
                )}
              />
            }
            onSelect={() => {
              bindings.setControl(control.id, option.value);
            }}
          />
        ))}
      </AutoNavigationScope>
    </Row>
  );
}
