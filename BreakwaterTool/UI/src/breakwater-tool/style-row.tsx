import { Dropdown, DropdownItem, DropdownToggle } from 'cs2/ui';
import type { ReactElement } from 'react';
import { useTranslate } from '../utils';
import * as bindings from '../utils/bindings';
import {
  editorDropdownTheme,
  gameDropdownTheme,
  toolOptionsClasses
} from '../vanilla-modules/game-ui/game/components/tool-options/mouse-tool-options/mouse-tool-options';
import { Row } from './row';
import * as styles from './style-row.module.scss';

export interface StyleRowProps {
  readonly choices: readonly bindings.Style[];

  /**
   * The look's style among the choices, undefined when this version of the mod does not know it.
   */
  readonly chosen: bindings.Style | undefined;
}

/**
 * The style choice, the panel's first row: each style by its name and a line saying what it is.
 * A style this version of the mod does not know shows as unknown, with every style to choose from.
 */
export function StyleRow({ choices, chosen }: Readonly<StyleRowProps>): ReactElement {
  const translate = useTranslate();

  // The editor's dropdowns have their own look, and the editor is where stones need a hint.
  const dropdownTheme = bindings.useStonesHint() ? editorDropdownTheme : gameDropdownTheme;

  return (
    <Row
      title={translate('BreakwaterTool.Tool.STYLE')}
      description={translate('BreakwaterTool.Tool.ROW_DESCRIPTION[Style]')}>
      <Dropdown
        theme={dropdownTheme}
        content={choices.map(({ id }) => (
          <DropdownItem
            key={id}
            className={styles.styleRowItem}
            focusKey={id}
            value={id}
            selected={id == chosen?.id}
            onChange={bindings.setStyle}>
            <div className={styles.styleRowText}>
              <div className={styles.styleRowName}>
                {translate(`BreakwaterTool.Style.NAME[${id}]`, id)}
              </div>

              <div className={styles.styleRowDescription}>
                {translate(`BreakwaterTool.Style.DESCRIPTION[${id}]`)}
              </div>
            </div>
          </DropdownItem>
        ))}>
        <DropdownToggle
          className={`${dropdownTheme.dropdownToggle} ${toolOptionsClasses.dropdownToggle} ${styles.styleRowToggle}`}>
          {chosen
            ? translate(`BreakwaterTool.Style.NAME[${chosen.id}]`, chosen.id)
            : translate('BreakwaterTool.Tool.STYLE_UNKNOWN')}
        </DropdownToggle>
      </Dropdown>
    </Row>
  );
}
