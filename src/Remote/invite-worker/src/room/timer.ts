/** One restartable timeout. `scale` shortens every delay in development and tests only. */
export class Timer {
  private handle: ReturnType<typeof setTimeout> | null = null;

  constructor(private readonly scale: number) {}

  start(delayMs: number, action: () => void): void {
    this.clear();
    this.handle = setTimeout(() => {
      this.handle = null;
      action();
    }, Math.max(1, delayMs * this.scale));
  }

  clear(): void {
    if (this.handle !== null) clearTimeout(this.handle);
    this.handle = null;
  }
}

export function parseTimeoutScale(text: string | undefined): number {
  const scale = Number(text);
  return scale > 0 && scale <= 1 ? scale : 1;
}
