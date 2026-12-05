import { viewerCss, viewerHtml, viewerJs } from './generated/viewerAssets';

const ASSETS: Record<string, { body: string; type: string }> = {
  '/assets/viewer.js': { body: viewerJs, type: 'text/javascript; charset=utf-8' },
  '/assets/viewer.css': { body: viewerCss, type: 'text/css; charset=utf-8' },
};

export function assetResponse(pathname: string): Response | null {
  const asset = Object.hasOwn(ASSETS, pathname) ? ASSETS[pathname] : undefined;
  return asset ? new Response(asset.body, { headers: { 'content-type': asset.type } }) : null;
}

/** The same page for every well-formed code. It never asks the Durable Object, so link previews create nothing. */
export function viewerPageResponse(url: URL): Response {
  return new Response(viewerHtml, {
    headers: {
      'content-type': 'text/html; charset=utf-8',
      'content-security-policy': contentSecurityPolicy(url),
      'x-robots-tag': 'noindex',
    },
  });
}

function contentSecurityPolicy(url: URL): string {
  const socketOrigin = url.origin.replace(/^http/, 'ws');
  return [
    "default-src 'none'",
    "script-src 'self'",
    "style-src 'self'",
    `connect-src 'self' ${socketOrigin}`,
    "media-src 'self' blob:",
    "img-src 'self' data:",
    "base-uri 'none'",
    "form-action 'none'",
    "frame-ancestors 'none'",
  ].join('; ');
}
