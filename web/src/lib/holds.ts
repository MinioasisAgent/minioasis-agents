import { useEffect, useRef, useState } from "react";

/**
 * How long a button stays hidden after a server failure or no usable answer,
 * and when the page loads its data a second time (brief 022, part 2, step 7,
 * and brief 039, part 2, step 6). Koha may still be working on the request
 * during that time.
 */
export const holdAfterFailureMs = 60_000;

/**
 * The keys held for one minute after a failure, each with its own timer. `ms`
 * shortens that time when a part of the minute has already passed.
 * Holding a key that is already held starts its minute again. When a key's
 * minute ends, it is released, `onChange` is told the new set, and the
 * `onEnd` given with that hold runs. `clear` stops every timer, for a page
 * that has gone.
 */
export function createHolds<Key>(onChange: (held: ReadonlySet<Key>) => void): {
  hold: (key: Key, onEnd: () => void, ms?: number) => void;
  clear: () => void;
} {
  const timers = new Map<Key, ReturnType<typeof setTimeout>>();

  function changed() {
    onChange(new Set(timers.keys()));
  }

  return {
    hold(key, onEnd, ms = holdAfterFailureMs) {
      clearTimeout(timers.get(key));
      timers.set(
        key,
        setTimeout(() => {
          timers.delete(key);
          changed();
          onEnd();
        }, ms),
      );
      changed();
    },
    clear() {
      for (const timer of timers.values()) {
        clearTimeout(timer);
      }
      timers.clear();
    },
  };
}

/** `createHolds` for a part of a screen: the held keys are its state, and leaving the page stops every timer. */
export function useHolds<Key>(): {
  held: ReadonlySet<Key>;
  hold: (key: Key, onEnd: () => void, ms?: number) => void;
} {
  const [held, setHeld] = useState<ReadonlySet<Key>>(() => new Set());
  const holds = useRef<ReturnType<typeof createHolds<Key>> | undefined>(
    undefined,
  );
  holds.current ??= createHolds(setHeld);

  useEffect(() => {
    const current = holds.current;
    return () => {
      current?.clear();
    };
  }, []);

  return {
    held,
    hold: (key, onEnd, ms) => {
      holds.current?.hold(key, onEnd, ms);
    },
  };
}
