/** Sliding window of attempt times. Counts every attempt, refused ones included. */
export class AttemptWindow {
  private readonly times: number[] = [];

  constructor(private readonly limit: number, private readonly windowMs: number) {}

  /** Records the attempt and tells whether it is within the limit. */
  record(now: number): boolean {
    this.discardOlderThan(now - this.windowMs);
    this.times.push(now);
    return this.times.length <= this.limit;
  }

  get isIdle(): boolean {
    return this.times.length === 0;
  }

  discardOlderThan(cutoff: number): void {
    while (this.times.length > 0 && this.times[0]! <= cutoff) this.times.shift();
  }
}

/** One AttemptWindow per key; keys with no recent attempt are forgotten, so memory stays bounded. */
export class KeyedAttemptLimiter {
  private readonly windows = new Map<string, AttemptWindow>();

  constructor(private readonly limit: number, private readonly windowMs: number) {}

  record(key: string, now = Date.now()): boolean {
    this.forgetIdleKeys(now);
    let window = this.windows.get(key);
    if (!window) {
      window = new AttemptWindow(this.limit, this.windowMs);
      this.windows.set(key, window);
    }
    return window.record(now);
  }

  private forgetIdleKeys(now: number): void {
    for (const [key, window] of this.windows) {
      window.discardOlderThan(now - this.windowMs);
      if (window.isIdle) this.windows.delete(key);
    }
  }
}
