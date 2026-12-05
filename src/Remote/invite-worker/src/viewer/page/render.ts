import { canTryAgain, isTerminal, type ViewerState } from '../state';
import { textFor } from '../texts';
import type { PageElements } from './elements';

/** Shows exactly one view. The status text sits in an aria-live region, so state changes are announced. */
export function render(page: PageElements, state: ViewerState): void {
  const text = textFor(state.view, state.reason);
  page.title.textContent = text.title;
  page.body.textContent = text.body;
  document.title = `${text.title} - Capture Manager`;
  page.video.hidden = state.view !== 'picture';
  page.status.classList.toggle('visually-hidden', state.view === 'picture');
  page.form.hidden = state.view !== 'name';
  page.retry.hidden = !canTryAgain(state);
  page.notice.hidden = !state.serviceLost || isTerminal(state.view);
}
