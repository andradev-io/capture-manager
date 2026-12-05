const POLL_MS = 1000;
const STALL_MS = 5000;

/** Calls `onStalled` once when the decoded frame count has not moved for 5 s. Returns the stop function. */
export function watchStalledFrames(connection: RTCPeerConnection, onStalled: () => void): () => void {
  let lastCount = -1;
  let lastChange = Date.now();
  const timer = setInterval(async () => {
    const count = await decodedFrames(connection);
    if (count !== lastCount) {
      lastCount = count;
      lastChange = Date.now();
    } else if (Date.now() - lastChange >= STALL_MS) {
      clearInterval(timer);
      onStalled();
    }
  }, POLL_MS);
  return () => clearInterval(timer);
}

async function decodedFrames(connection: RTCPeerConnection): Promise<number> {
  let frames = 0;
  (await connection.getStats()).forEach((entry) => {
    if (entry.type === 'inbound-rtp' && entry.kind === 'video') frames = entry.framesDecoded ?? 0;
  });
  return frames;
}
