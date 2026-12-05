import { ID_PATTERN, LINK_FRAGMENT_KEY, SECRET_PATTERN } from '../protocol';

export interface InviteLink {
  code: string;
  secret: string;
}

/** Reads `/s/{code}` and `#k={secret}`. Null when either is missing or malformed. */
export function readInviteLink(pathname: string, hash: string): InviteLink | null {
  const code = /^\/s\/([^/]+)\/?$/.exec(pathname)?.[1];
  const secret = new URLSearchParams(hash.replace(/^#/, '')).get(LINK_FRAGMENT_KEY);
  if (!code || !ID_PATTERN.test(code) || !secret || !SECRET_PATTERN.test(secret)) return null;
  return { code, secret };
}

const CONTROL_CHARACTERS = /\p{Cc}/u;

/** The name the presenter will see: trimmed, 1..maxChars, no control characters. Null when not acceptable. */
export function cleanName(input: string, maxChars: number): string | null {
  const name = input.trim();
  if (name === '' || name.length > maxChars || CONTROL_CHARACTERS.test(name)) return null;
  return name;
}
