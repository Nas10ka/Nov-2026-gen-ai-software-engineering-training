export type Clock = () => number;

/**
 * An in-memory cache with independent state per instance.
 * Inject a clock returning milliseconds to test expiration without real waits.
 */
export class ExpiringCache<T> {
  private readonly now: Clock;
  private readonly entries = new Map<
    string,
    { value: T; expiresAt: number }
  >();

  constructor(now: Clock = Date.now) {
    this.now = now;
  }

  /** Store or replace a value. TTL must be a finite, positive millisecond count. */
  set(key: string, value: T, ttlMs: number): void {
    if (!Number.isFinite(ttlMs) || ttlMs <= 0) {
      throw new RangeError("ttlMs must be a finite, positive number");
    }

    this.entries.set(key, {
      value,
      expiresAt: this.now() + ttlMs,
    });
  }

  /** Return undefined for missing values or values at or past their deadline. */
  get(key: string): T | undefined {
    const entry = this.entries.get(key);
    if (!entry) {
      return undefined;
    }

    if (this.now() >= entry.expiresAt) {
      this.entries.delete(key);
      return undefined;
    }

    return entry.value;
  }

  /** Remove a stored entry and report whether it existed, even if expired. */
  delete(key: string): boolean {
    return this.entries.delete(key);
  }
}
