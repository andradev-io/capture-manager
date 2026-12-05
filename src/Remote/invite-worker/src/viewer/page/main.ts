import { LIMITS } from '../../protocol';
import { cleanName, readInviteLink, type InviteLink } from '../link';
import { initialState, isTerminal, reduce, type ViewerEvent, type ViewerState } from '../state';
import { readElements, type PageElements } from './elements';
import { render } from './render';
import { Session } from './session';

const page = readElements();
const link = readInviteLink(location.pathname, location.hash);
const debugging = new URLSearchParams(location.search).get('debug') === '1';

let state: ViewerState = initialState(link !== null);
let session: Session | null = null;

function emit(event: ViewerEvent): void {
  const previous = state;
  state = reduce(state, event, Date.now());
  render(page, state);
  if (previous.view === 'name' && state.view !== 'name') page.title.focus();
  if (isTerminal(state.view)) session?.close();
}

function tryAgain(): void {
  emit({ type: 'try-again' });
  page.video.srcObject = null;
  page.submit.disabled = false;
  page.nameInput.focus();
}

function submitName(link: InviteLink): void {
  const name = cleanName(page.nameInput.value, LIMITS.NAME_MAX_CHARS);
  if (name === null) return showNameError(page);
  page.nameError.textContent = '';
  page.nameInput.removeAttribute('aria-invalid');
  page.submit.disabled = true;
  emit({ type: 'name-submitted' });
  session = new Session({ link, name, video: page.video, statsLine: debugging ? page.stats : null, emit });
}

function showNameError(elements: PageElements): void {
  elements.nameError.textContent = `Type a name of 1 to ${LIMITS.NAME_MAX_CHARS} characters.`;
  elements.nameInput.setAttribute('aria-invalid', 'true');
  elements.nameInput.focus();
}

render(page, state);
page.retry.addEventListener('click', tryAgain);
if (link) {
  page.form.addEventListener('submit', (event) => {
    event.preventDefault();
    submitName(link);
  });
  page.nameInput.focus();
}
