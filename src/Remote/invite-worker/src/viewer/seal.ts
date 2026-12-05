import { fromBase64Url, toBase64Url } from '../base64url';
import {
  SEAL,
  type AnswerPlaintext, type JoinPlaintext, type OfferPlaintext, type SealPurpose,
} from '../protocol';

export interface SealContext {
  purpose: SealPurpose;
  code: string;
  viewerId: string;
}

export class SealOpenError extends Error {}

const encoder = new TextEncoder();
const KEY_BYTES = 32;

/** HKDF-SHA256(ikm = secret bytes, salt = UTF-8(code), info = UTF-8(HKDF_INFO)), 32 bytes. */
export async function deriveKeyBytes(secret: string, code: string): Promise<Uint8Array<ArrayBuffer>> {
  const material = await crypto.subtle.importKey('raw', fromBase64Url(secret), 'HKDF', false, ['deriveBits']);
  const parameters = { name: 'HKDF', hash: 'SHA-256', salt: encoder.encode(code), info: encoder.encode(SEAL.HKDF_INFO) };
  return new Uint8Array(await crypto.subtle.deriveBits(parameters, material, KEY_BYTES * 8));
}

export async function deriveSealKey(secret: string, code: string): Promise<CryptoKey> {
  const bytes = await deriveKeyBytes(secret, code);
  return crypto.subtle.importKey('raw', bytes, 'AES-GCM', false, ['encrypt', 'decrypt']);
}

export async function sealText(key: CryptoKey, context: SealContext, plaintext: string): Promise<string> {
  return sealTextWithNonce(key, context, plaintext, crypto.getRandomValues(new Uint8Array(SEAL.NONCE_BYTES)));
}

export async function sealTextWithNonce(
  key: CryptoKey, context: SealContext, plaintext: string, nonce: Uint8Array<ArrayBuffer>,
): Promise<string> {
  const encrypted = await crypto.subtle.encrypt(
    { name: 'AES-GCM', iv: nonce, additionalData: associatedData(context), tagLength: SEAL.TAG_BYTES * 8 },
    key, encoder.encode(plaintext));
  const sealed = new Uint8Array(nonce.byteLength + encrypted.byteLength);
  sealed.set(nonce);
  sealed.set(new Uint8Array(encrypted), nonce.byteLength);
  return toBase64Url(sealed);
}

export async function openText(key: CryptoKey, context: SealContext, sealed: string): Promise<string> {
  try {
    const bytes = fromBase64Url(sealed);
    if (bytes.byteLength < SEAL.NONCE_BYTES + SEAL.TAG_BYTES) throw new SealOpenError('sealed blob too short');
    const decrypted = await crypto.subtle.decrypt(
      { name: 'AES-GCM', iv: bytes.slice(0, SEAL.NONCE_BYTES), additionalData: associatedData(context), tagLength: SEAL.TAG_BYTES * 8 },
      key, bytes.slice(SEAL.NONCE_BYTES));
    return new TextDecoder('utf-8', { fatal: true, ignoreBOM: false }).decode(decrypted);
  } catch {
    throw new SealOpenError('sealed blob could not be opened');
  }
}

export function sealName(key: CryptoKey, code: string, viewerId: string, name: string): Promise<string> {
  const plaintext: JoinPlaintext = { name };
  return sealText(key, { purpose: 'join', code, viewerId }, JSON.stringify(plaintext));
}

export async function openOfferSdp(key: CryptoKey, code: string, viewerId: string, sealed: string): Promise<string> {
  const offer: Partial<OfferPlaintext> = parseJson(await openText(key, { purpose: 'offer', code, viewerId }, sealed));
  if (typeof offer.sdp !== 'string' || offer.sdp === '') throw new SealOpenError('offer has no SDP');
  return offer.sdp;
}

export function sealAnswerSdp(key: CryptoKey, code: string, viewerId: string, sdp: string): Promise<string> {
  const plaintext: AnswerPlaintext = { sdp };
  return sealText(key, { purpose: 'answer', code, viewerId }, JSON.stringify(plaintext));
}

function associatedData(context: SealContext): BufferSource {
  return encoder.encode(`${context.purpose}\n${context.code}\n${context.viewerId}`);
}

function parseJson(text: string): Record<string, unknown> {
  try {
    const value: unknown = JSON.parse(text);
    if (typeof value === 'object' && value !== null) return value as Record<string, unknown>;
  } catch {
    // Falls through to the error below.
  }
  throw new SealOpenError('sealed plaintext is not a JSON object');
}
