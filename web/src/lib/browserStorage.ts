/**
 * Web Storage with every access wrapped. A browser can refuse storage, for
 * example in a private window or when site data is blocked, and then even
 * reading `window.sessionStorage` throws. Nothing here throws, so the app keeps
 * working without storage.
 */

/** Returns the storage to use. It may throw. */
export type StorageSource = () => Storage;

/** The stored value, `null` when there is none, or `undefined` when the storage cannot be read. */
export function readItem(
  source: StorageSource,
  key: string,
): string | null | undefined {
  try {
    return source().getItem(key);
  } catch {
    return undefined;
  }
}

/** Stores the value, and returns whether that worked. */
export function writeItem(
  source: StorageSource,
  key: string,
  value: string,
): boolean {
  try {
    source().setItem(key, value);
    return true;
  } catch {
    return false;
  }
}

/** Removes the value, and returns whether that worked. */
export function removeItem(source: StorageSource, key: string): boolean {
  try {
    source().removeItem(key);
    return true;
  } catch {
    return false;
  }
}
