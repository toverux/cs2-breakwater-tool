/**
 * A button of the panel, found by the icon it shows: its label shows in a tooltip only.
 */
export function button(src: string): HTMLButtonElement {
  const found = document.querySelector(`button img[src="${src}"]`)?.closest('button');

  if (!found) {
    throw new Error(`No button shows ${src}.`);
  }

  return found;
}
