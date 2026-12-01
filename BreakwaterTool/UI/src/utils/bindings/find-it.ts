import { useValue } from 'cs2/api';
import { lazyBindValue } from './lazy-value-binding';

// Find It's own bindings, read by name with no reference to the mod, and only where `useHasFindIt`
// holds. A rename on Find It's side hides what reads them, which must stay a hint and nothing more.
const GROUP = 'FindIt';

const showFindItPanel$ = lazyBindValue<boolean>(GROUP, 'ShowFindItPanel', false);

const isWindowLocked$ = lazyBindValue<boolean>(GROUP, 'IsWindowLocked', false);

/**
 * Whether Find It's panel is on screen, shown or kept open by its lock, as Find It tests it before
 * it moves the tool options panel aside.
 */
export function useIsFindItOnScreen(): boolean {
  const isShown = useValue(showFindItPanel$());
  const isLocked = useValue(isWindowLocked$());

  return isShown || isLocked;
}
