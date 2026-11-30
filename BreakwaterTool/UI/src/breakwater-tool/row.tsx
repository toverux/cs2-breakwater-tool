import { type ReactElement, type ReactNode, useRef } from 'react';
import { Tooltip } from '../components/tooltip';
import * as bindings from '../utils/bindings';
import { Section } from '../vanilla-modules/game-ui/game/components/tool-options/mouse-tool-options/mouse-tool-options';
import { RowAnchor } from './row-anchor';
import * as styles from './row.module.scss';

export interface DescribedProps {
  /**
   * What the part is for, in a sentence, shown beside the panel while the pointer is on it.
   */
  readonly description: string | null;

  readonly children: ReactElement;
}

/**
 * A part of the tool options panel that says what it is for in a tooltip on the panel's left,
 * clear of the part's controls and of their own tooltips, which open on the panel's right.
 * It opens as soon as the pointer is on the part, as theirs do.
 */
export function Described({ description, children }: Readonly<DescribedProps>): ReactElement {
  return (
    <Tooltip
      tooltip={description}
      direction='left'
      alignment='center'
      delayTime={0}
      className={styles.rowBalloon}>
      {children}
    </Tooltip>
  );
}

export interface RowProps {
  readonly title: string | null;

  readonly description: string | null;

  /**
   * Run by a click anywhere on the row, which then lights up under the pointer.
   * A button of the row stops its own click, so the click runs only the button's action.
   */
  readonly onSelect?: (() => void) | undefined;

  readonly children: ReactNode;
}

/**
 * A row of the tool options panel, the game's own, that says what it is for beside the panel.
 */
export function Row({ title, description, onSelect, children }: Readonly<RowProps>): ReactElement {
  const rowElRef = useRef<HTMLDivElement | null>(null);

  return (
    <Described description={description}>
      <div
        ref={rowElRef}
        className={onSelect ? `${styles.row} ${styles.rowSelectable}` : styles.row}
        onClick={
          onSelect &&
          (() => {
            onSelect();
            bindings.playSound('select-item');
          })
        }>
        <RowAnchor.Provider value={rowElRef}>
          <Section title={title}>{children}</Section>
        </RowAnchor.Provider>
      </div>
    </Described>
  );
}
