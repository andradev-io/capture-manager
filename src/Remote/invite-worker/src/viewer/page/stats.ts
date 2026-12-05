const INTERVAL_MS = 1000;

type Sample = { timestamp: number; framesDecoded: number; bytesReceived: number };

/** Debug line (`?debug=1`): what this browser measures about the incoming video. */
export function watchStats(connection: RTCPeerConnection, line: HTMLElement): void {
  let previous: Sample | null = null;
  line.hidden = false;
  setInterval(async () => {
    const inbound = await findInboundVideo(connection);
    if (!inbound) return;
    line.textContent = describe(inbound, previous);
    previous = { timestamp: inbound.timestamp ?? 0, framesDecoded: inbound.framesDecoded ?? 0, bytesReceived: inbound.bytesReceived ?? 0 };
  }, INTERVAL_MS);
}

async function findInboundVideo(connection: RTCPeerConnection): Promise<Record<string, number> | null> {
  const report = await connection.getStats();
  let inbound: Record<string, number> | null = null;
  report.forEach((entry) => {
    if (entry.type === 'inbound-rtp' && entry.kind === 'video') inbound = entry as Record<string, number>;
  });
  return inbound;
}

function describe(inbound: Record<string, number>, previous: Sample | null): string {
  const seconds = previous ? (inbound.timestamp! - previous.timestamp) / 1000 : 0;
  const framesPerSecond = seconds > 0 ? Math.round((inbound.framesDecoded! - previous!.framesDecoded) / seconds) : 0;
  const megabitsPerSecond = seconds > 0 ? ((inbound.bytesReceived! - previous!.bytesReceived) * 8) / seconds / 1e6 : 0;
  return [
    `size ${inbound.frameWidth ?? 0}x${inbound.frameHeight ?? 0}`,
    `fps ${framesPerSecond}`,
    `mbps ${megabitsPerSecond.toFixed(2)}`,
    `lost ${inbound.packetsLost ?? 0}`,
    `jitter ${Math.round((inbound.jitter ?? 0) * 1000)} ms`,
    `dropped ${inbound.framesDropped ?? 0}`,
  ].join(' | ');
}
