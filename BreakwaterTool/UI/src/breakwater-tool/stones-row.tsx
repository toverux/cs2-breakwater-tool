import { type ReactElement, useCallback, useState } from 'react';
import addSrc from '../icons/breakwater-add-stone.svg';
import { useTranslate } from '../utils';
import * as bindings from '../utils/bindings';
import { AutoNavigationScope } from '../vanilla-modules/game-ui/common/focus/auto-navigation-scope';
import { TooltipLayout } from '../vanilla-modules/game-ui/common/tooltip/description-tooltip/description-tooltip';
import { OptionButton } from './option-button';
import { Row } from './row';
import * as styles from './stones-row.module.scss';

// The locale key of each reason a stone is not laid.
const LEFT_OUT_KEYS = {
  size: 'STONE_LEFT_OUT',
  limit: 'STONE_OVER_LIMIT',
  unprotectable: 'STONE_UNPROTECTABLE'
} as const satisfies Record<NonNullable<bindings.Stone['leftOut']>, string>;

export interface StonesRowProps {
  readonly stones: readonly bindings.Stone[];
}

/**
 * The chosen stones as thumbnails in one group of buttons, each removed by a click, a stone that
 * is not laid dimmed with the reason in its tooltip, or a line saying there is none; then the tile
 * that opens the asset menu's stones, or in the editor, which has no asset menu, how stones are
 * added there.
 */
export function StonesRow({ stones }: Readonly<StonesRowProps>): ReactElement {
  const translate = useTranslate();

  const shown = bindings.useStoneToShow();

  const isCategoryShown = bindings.useIsCategoryShown(shown?.category);

  const isEditor = bindings.useIsEditor();

  const hasFindIt = bindings.useHasFindIt();

  // The thumbnails that failed to load: the game draws none of the smallest props.
  const [failed, setFailed] = useState<readonly string[]>([]);

  const onError = useCallback((thumbnail: string) => {
    setFailed(known => (known.includes(thumbnail) ? known : [...known, thumbnail]));
  }, []);

  return (
    <>
      <Row
        title={translate('BreakwaterTool.Tool.STONES')}
        description={translate('BreakwaterTool.Tool.ROW_DESCRIPTION[Stones]')}>
        <AutoNavigationScope>
          {stones.length == 0 && (
            <div className={styles.stonesRowNone}>
              {translate('BreakwaterTool.Tool.STONES_NONE')}
            </div>
          )}

          {stones.map(stone => (
            <StoneTile
              key={`${stone.prefab.index}:${stone.prefab.version}`}
              stone={stone}
              hasFailed={failed.includes(stone.thumbnail)}
            />
          ))}

          {shown && (
            <OptionButton
              className={styles.stonesRowAdd}
              focusKey='stone-add'
              src={addSrc}
              selected={isCategoryShown}
              tooltip={
                <TooltipLayout
                  title={translate('BreakwaterTool.Tool.STONE_ADD')}
                  description={translate('BreakwaterTool.Tool.STONE_ADD_DESCRIPTION')}
                />
              }
              onSelect={() => {
                bindings.showStone(shown.stone);
              }}
            />
          )}
        </AutoNavigationScope>
      </Row>

      {/* A button's own image reports nothing: these, never shown, tell of a failed load. They
          stand outside the row, whose buttons the game spaces as neighbours. */}
      <div className={styles.stonesRowProbes}>
        {stones
          .filter(stone => stone.thumbnail)
          .map(stone => (
            <img
              key={stone.thumbnail}
              src={stone.thumbnail}
              onError={() => {
                onError(stone.thumbnail);
              }}
            />
          ))}
      </div>

      {isEditor && hasFindIt && <FindItLine />}

      {isEditor && !hasFindIt && (
        <div className={styles.stonesRowHint}>
          {translate('BreakwaterTool.Tool.STONES_HINT[NoFindIt]')}
        </div>
      )}
    </>
  );
}

/**
 * How Find It adds stones in the editor, which has no asset menu; hidden while Find It's panel is
 * on screen, where the box of `PickerHint` says it.
 */
function FindItLine(): ReactElement | null {
  const translate = useTranslate();

  const isFindItOnScreen = bindings.useIsFindItOnScreen();

  return isFindItOnScreen ? null : (
    <div className={styles.stonesRowHint}>
      {translate('BreakwaterTool.Tool.STONES_HINT[FindIt]')}
    </div>
  );
}

interface StoneTileProps {
  readonly stone: bindings.Stone;

  readonly hasFailed: boolean;
}

function StoneTile({ stone, hasFailed }: Readonly<StoneTileProps>): ReactElement {
  const translate = useTranslate();

  const onSelect = useCallback(() => {
    bindings.removeStone(stone.prefab);
  }, [stone.prefab]);

  // A breakwater past the stone limit lays none of them, those the size tolerance keeps included.
  const isNothingLaid = bindings.useNothingLaid() != null;

  const status = describe(stone, isNothingLaid);

  return (
    <OptionButton
      className={stone.laid == 0 || isNothingLaid ? styles.stonesRowLeftOut : styles.stonesRowLaid}
      focusKey={`stone-${stone.prefab.index}`}
      src={hasFailed || !stone.thumbnail ? stone.fallback : stone.thumbnail}
      tooltip={
        <TooltipLayout
          title={translate(`Assets.NAME[${stone.name}]`, stone.name)}
          description={translate('BreakwaterTool.Tool.STONE_REMOVE')}
          // In the game's warning colour, which the plain text of a tooltip is too easy to miss in.
          content={
            status && (
              <div className={styles.stonesRowWarning}>
                {translate(`BreakwaterTool.Tool.${status}`)
                  ?.replace('{LAID}', `${stone.laid}`)
                  .replace('{STONES}', `${stone.stones}`)}
              </div>
            )
          }
        />
      }
      onSelect={onSelect}
    />
  );
}

/**
 * The locale key of what the tooltip says of a stone that is not laid whole, or undefined: a reason
 * of the stone's own first, which still holds once the breakwater lays stones again.
 */
function describe(stone: bindings.Stone, isNothingLaid: boolean): string | undefined {
  if (stone.leftOut) {
    return LEFT_OUT_KEYS[stone.leftOut];
  }

  if (isNothingLaid) {
    return 'STONE_NOTHING_LAID';
  }

  return stone.laid < stone.stones ? 'STONE_PARTLY' : undefined;
}
