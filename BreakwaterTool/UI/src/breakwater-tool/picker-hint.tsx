import { FormattedText } from 'cs2/ui';
import type { ReactElement } from 'react';
import { useTranslate } from '../utils';
import * as bindings from '../utils/bindings';
import * as styles from './picker-hint.module.scss';

/**
 * How the picker on screen adds or removes a stone, in a box of its own beside the tool's sections
 * while the tool is active and the look takes a choice of stones: Find It's Ctrl-click while its
 * panel is on screen, which hides the asset menu, or else the asset menu's click while it is open.
 */
export function PickerHint(): ReactElement | null {
  const isActive = bindings.useIsToolActive();

  const hasFindIt = bindings.useHasFindIt();

  const hasStoneChoice = bindings.useHasStoneChoice();

  if (!isActive || !hasStoneChoice) {
    return null;
  }

  // Find It's bindings are read only where Find It serves them.
  return hasFindIt ? <FindItOrAssetMenuHint /> : <HintBox picker='AssetMenu' />;
}

function FindItOrAssetMenuHint(): ReactElement | null {
  const isFindItOnScreen = bindings.useIsFindItOnScreen();

  return <HintBox picker={isFindItOnScreen ? 'FindIt' : 'AssetMenu'} />;
}

interface HintBoxProps {
  readonly picker: 'FindIt' | 'AssetMenu';
}

function HintBox({ picker }: Readonly<HintBoxProps>): ReactElement | null {
  const translate = useTranslate();

  const isEditor = bindings.useIsEditor();

  const isAssetMenuShown = bindings.useIsAssetMenuShown();

  if (picker == 'AssetMenu' && !isAssetMenuShown) {
    return null;
  }

  return (
    <div className={`${styles.pickerHint} ${isEditor ? styles.pickerHintEditor : ''}`}>
      <FormattedText text={translate(`BreakwaterTool.Tool.PICKER_HINT[${picker}]`) ?? ''} />
    </div>
  );
}
