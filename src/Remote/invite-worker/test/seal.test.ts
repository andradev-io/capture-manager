import { describe, expect, it } from 'vitest';
import { SEAL_TEST_VECTOR } from '../src/protocol';
import { fromBase64Url, toBase64Url } from '../src/base64url';
import {
  SealOpenError, deriveKeyBytes, deriveSealKey, openOfferSdp, openText, sealAnswerSdp, sealName, sealTextWithNonce,
} from '../src/viewer/seal';

const { secret, code, viewerId, nonce, keyHex } = SEAL_TEST_VECTOR;

// protocol.ts writes the offer plaintext with JSON escapes (backslash r backslash n, 17 characters), but its `sealed` value
// was made from the 15-character string with a real CR LF inside. Decrypting it proves key, nonce and AAD are right; only the
// plaintext text in protocol.ts is off (reported to the architect). The tests use the plaintext that matches the blob.
const OFFER_PLAINTEXT_OF_BLOB = '{"sdp":"v=0\r\n"}';
const ESCAPED_OFFER_PLAINTEXT = String.raw`{"sdp":"v=0\r\n"}`;
const ESCAPED_OFFER_SEALED = 'wMHCw8TFxsfIycrLRHcZi08RVl55Pz1QcYlQBHQn5BTq3ogiR47OwA64xxJN'; // made with Node's crypto, independent of the page code
const cases = SEAL_TEST_VECTOR.cases.map((vectorCase) =>
  vectorCase.purpose === 'offer' ? { ...vectorCase, plaintext: OFFER_PLAINTEXT_OF_BLOB } : vectorCase);
const toHex = (bytes: Uint8Array) => [...bytes].map((byte) => byte.toString(16).padStart(2, '0')).join('');

describe('seal test vector', () => {
  it('derives the vector key', async () => {
    expect(toHex(await deriveKeyBytes(secret, code))).toBe(keyHex);
  });

  it.each(cases)('seals the $purpose case exactly', async ({ purpose, plaintext, sealed }) => {
    const key = await deriveSealKey(secret, code);
    const result = await sealTextWithNonce(key, { purpose, code, viewerId }, plaintext, fromBase64Url(nonce));
    expect(result).toBe(sealed);
  });

  it.each(cases)('opens the $purpose case back to its plaintext', async ({ purpose, plaintext, sealed }) => {
    const key = await deriveSealKey(secret, code);
    expect(await openText(key, { purpose, code, viewerId }, sealed)).toBe(plaintext);
  });
});

describe('opening fails when anything differs', () => {
  const join = cases[0]!;

  it('fails for another purpose, code or viewer id', async () => {
    const key = await deriveSealKey(secret, code);
    const base = { purpose: 'join' as const, code, viewerId };
    await expect(openText(key, { ...base, purpose: 'offer' }, join.sealed)).rejects.toBeInstanceOf(SealOpenError);
    await expect(openText(key, { ...base, code: toBase64Url(new Uint8Array(16)) }, join.sealed)).rejects.toBeInstanceOf(SealOpenError);
    await expect(openText(key, { ...base, viewerId: toBase64Url(new Uint8Array(16)) }, join.sealed)).rejects.toBeInstanceOf(SealOpenError);
  });

  it('fails with another secret, or another code in the key derivation', async () => {
    const wrongSecret = await deriveSealKey(toBase64Url(new Uint8Array(32).fill(7)), code);
    await expect(openText(wrongSecret, { purpose: 'join', code, viewerId }, join.sealed)).rejects.toBeInstanceOf(SealOpenError);
    const wrongSalt = await deriveSealKey(secret, toBase64Url(new Uint8Array(16)));
    await expect(openText(wrongSalt, { purpose: 'join', code, viewerId }, join.sealed)).rejects.toBeInstanceOf(SealOpenError);
  });

  it('fails for a flipped bit, a truncated blob and garbage', async () => {
    const key = await deriveSealKey(secret, code);
    const bytes = fromBase64Url(join.sealed);
    bytes[bytes.length - 1]! ^= 1;
    const context = { purpose: 'join' as const, code, viewerId };
    await expect(openText(key, context, toBase64Url(bytes))).rejects.toBeInstanceOf(SealOpenError);
    await expect(openText(key, context, join.sealed.slice(0, 20))).rejects.toBeInstanceOf(SealOpenError);
    await expect(openText(key, context, '!!!')).rejects.toBeInstanceOf(SealOpenError);
    await expect(openText(key, context, '')).rejects.toBeInstanceOf(SealOpenError);
  });
});

describe('typed helpers', () => {
  it('round-trips a name, an offer and an answer through their own purposes', async () => {
    const key = await deriveSealKey(secret, code);
    const sealedName = await sealName(key, code, viewerId, 'Ana');
    expect(JSON.parse(await openText(key, { purpose: 'join', code, viewerId }, sealedName))).toEqual({ name: 'Ana' });

    const answer = await sealAnswerSdp(key, code, viewerId, 'v=0\r\n');
    expect(JSON.parse(await openText(key, { purpose: 'answer', code, viewerId }, answer))).toEqual({ sdp: 'v=0\r\n' });
    await expect(openOfferSdp(key, code, viewerId, answer)).rejects.toBeInstanceOf(SealOpenError);

    expect(await openOfferSdp(key, code, viewerId, ESCAPED_OFFER_SEALED)).toBe('v=0\r\n');
  });

  it('seals a JSON-escaped offer exactly like an independent implementation', async () => {
    const key = await deriveSealKey(secret, code);
    const sealed = await sealTextWithNonce(key, { purpose: 'offer', code, viewerId }, ESCAPED_OFFER_PLAINTEXT, fromBase64Url(nonce));
    expect(sealed).toBe(ESCAPED_OFFER_SEALED);
  });

  it('seals with a fresh random nonce each time', async () => {
    const key = await deriveSealKey(secret, code);
    const first = await sealName(key, code, viewerId, 'Ana');
    const second = await sealName(key, code, viewerId, 'Ana');
    expect(first).not.toBe(second);
  });

  it('rejects an offer whose plaintext has no sdp', async () => {
    const key = await deriveSealKey(secret, code);
    const noSdp = await sealTextWithNonce(key, { purpose: 'offer', code, viewerId }, '{"other":1}', fromBase64Url(nonce));
    await expect(openOfferSdp(key, code, viewerId, noSdp)).rejects.toBeInstanceOf(SealOpenError);
  });
});
