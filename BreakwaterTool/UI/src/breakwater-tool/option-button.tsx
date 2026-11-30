import { type ReactElement, useContext } from 'react';
import { Tooltip } from '../components/tooltip';
import {
  ToolButton,
  type ToolButtonProps
} from '../vanilla-modules/game-ui/game/components/tool-options/tool-button/tool-button';
import { RowAnchor } from './row-anchor';

/**
 * The panel's icon button, the game's own, its tooltip on the panel's right beside its row, open as
 * soon as the pointer is on the button: the player reads what a button does before choosing, where
 * the game's tooltip waits and opens over the panel.
 * The button gets no tooltip of its own, which would open a second balloon above it.
 */
export function OptionButton({ tooltip, ...button }: Readonly<ToolButtonProps>): ReactElement {
  const rowElRef = useContext(RowAnchor);

  return (
    <Tooltip
      tooltip={tooltip}
      direction='right'
      alignment='center'
      delayTime={0}
      anchorRef={rowElRef}>
      <ToolButton {...button} />
    </Tooltip>
  );
}
