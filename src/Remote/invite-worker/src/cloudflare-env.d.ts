declare namespace Cloudflare {
  interface Env {
    SHARE_ROOM: DurableObjectNamespace<import('./room/shareRoom').ShareRoom>;
    /** Development and test knob: multiplies every timeout (0 < x <= 1). Never set in production. */
    TIMEOUT_SCALE?: string;
  }
}
