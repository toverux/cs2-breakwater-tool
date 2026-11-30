import { type ReactElement, type ReactNode, useCallback, useState } from 'react';
import { useTranslate } from '../utils';
import { ToolButton } from '../vanilla-modules/game-ui/game/components/tool-options/tool-button/tool-button';
import { Row } from './row';
import * as styles from './advanced.module.scss';

const OPEN_SRC = 'Media/Glyphs/ThickStrokeArrowDown.svg';

const CLOSE_SRC = 'Media/Glyphs/ThickStrokeArrowUp.svg';

export interface AdvancedProps {
  /**
   * The rows of the controls a style declares as advanced.
   */
  readonly children: ReactNode;
}

/**
 * The controls a style keeps out of its first rows, in a section that folds, closed until asked
 * for.
 */
export function Advanced({ children }: Readonly<AdvancedProps>): ReactElement {
  const translate = useTranslate();

  const [isOpen, setIsOpen] = useState(false);

  // The whole row folds the section, its button too, which keeps it for focus by gamepad.
  const toggle = useCallback(() => {
    setIsOpen(open => !open);
  }, []);

  return (
    <>
      <Row title={translate('BreakwaterTool.Tool.ADVANCED')} description={null} onSelect={toggle}>
        <ToolButton
          className={styles.advancedToggle}
          focusKey='advanced'
          src={isOpen ? CLOSE_SRC : OPEN_SRC}
          selected={isOpen}
          onSelect={toggle}
        />
      </Row>

      {isOpen && <div className={styles.advancedRows}>{children}</div>}
    </>
  );
}
