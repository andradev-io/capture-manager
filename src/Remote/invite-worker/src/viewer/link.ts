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

// Control, bidi-control and zero-width characters. The app strips the same set, so both sides agree on what is left.
const INVISIBLE_CHARACTERS = /[\p{Cc}‪-‮⁦-⁩‎‏؜​-‍⁠﻿]/gu;

/** The name the presenter will see: invisible characters stripped, trimmed, 1..maxChars. Null when nothing readable is left. */
export function cleanName(input: string, maxChars: number): string | null {
  const name = input.replace(INVISIBLE_CHARACTERS, '').trim();
  return name === '' || name.length > maxChars ? null : name;
}
