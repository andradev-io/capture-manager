export interface PageElements {
  video: HTMLVideoElement;
  status: HTMLElement;
  title: HTMLElement;
  body: HTMLElement;
  form: HTMLFormElement;
  nameInput: HTMLInputElement;
  nameError: HTMLElement;
  submit: HTMLButtonElement;
  stats: HTMLElement;
  notice: HTMLElement;
  retry: HTMLButtonElement;
}

export function readElements(): PageElements {
  return {
    video: byId('video', HTMLVideoElement),
    status: byId('status', HTMLElement),
    title: byId('view-title', HTMLElement),
    body: byId('view-body', HTMLElement),
    form: byId('name-form', HTMLFormElement),
    nameInput: byId('name', HTMLInputElement),
    nameError: byId('name-error', HTMLElement),
    submit: byId('submit', HTMLButtonElement),
    stats: byId('stats', HTMLElement),
    notice: byId('notice', HTMLElement),
    retry: byId('retry', HTMLButtonElement),
  };
}

function byId<T extends HTMLElement>(id: string, type: new () => T): T {
  const element = document.getElementById(id);
  if (!(element instanceof type)) throw new Error(`page is missing #${id}`);
  return element;
}
