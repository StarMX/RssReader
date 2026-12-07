interface CacheEntry<T> {
  value: T
  expiresAt: number
}

/**
 * Lightweight in-memory TTL cache with stale-while-revalidate semantics.
 *
 * - get(key) returns the cached value if it's still fresh.
 * - fetch(key, loader, ttlMs) returns cached value if fresh; otherwise calls loader(),
 *   caches its result, and returns it. While a network call is in flight, subsequent
 *   callers receive the stale value (if any) and no extra request is made.
 */
export class TtlCache<T = unknown> {
  private entries = new Map<string, CacheEntry<T>>()
  private inflight = new Map<string, Promise<T>>()
  private readonly clock: () => number

  constructor(clock: () => number = () => Date.now()) {
    this.clock = clock
  }

  get(key: string): T | undefined {
    const entry = this.entries.get(key)
    if (!entry) return undefined
    if (entry.expiresAt <= this.clock()) {
      this.entries.delete(key)
      return undefined
    }
    return entry.value
  }

  peek(key: string): T | undefined {
    return this.entries.get(key)?.value
  }

  has(key: string): boolean {
    const entry = this.entries.get(key)
    if (!entry) return false
    if (entry.expiresAt <= this.clock()) {
      this.entries.delete(key)
      return false
    }
    return true
  }

  set(key: string, value: T, ttlMs: number): void {
    this.entries.set(key, { value, expiresAt: this.clock() + ttlMs })
  }

  invalidate(key: string): void {
    this.entries.delete(key)
  }

  invalidateMatching(predicate: (key: string) => boolean): void {
    for (const key of this.entries.keys()) {
      if (predicate(key)) this.entries.delete(key)
    }
  }

  clear(): void {
    this.entries.clear()
    this.inflight.clear()
  }

  async fetch(key: string, loader: () => Promise<T>, ttlMs: number, timeoutMs?: number): Promise<T> {
    const fresh = this.get(key)
    if (fresh !== undefined) return fresh

    const pending = this.inflight.get(key)
    if (pending) return pending

    const stale = this.peek(key)
    const promise = (async () => {
      try {
        const value = await loader()
        this.set(key, value, ttlMs)
        return value
      } catch (err) {
        if (stale !== undefined) return stale
        throw err
      } finally {
        this.inflight.delete(key)
      }
    })()
    
    if (timeoutMs) {
      const timeout = new Promise<never>((_, reject) => {
        setTimeout(() => reject(new Error('TtlCache fetch timeout for key: ' + key)), timeoutMs)
      })
      this.inflight.set(key, Promise.race([promise, timeout]) as Promise<T>)
    } else {
      this.inflight.set(key, promise)
    }
    return this.inflight.get(key)!
  }
}
