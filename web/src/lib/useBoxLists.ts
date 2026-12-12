import { useEffect, useState } from "react";
import type { Outcome } from "@/api/settle";
import type { BoxLists } from "@/components/AdvancedSearchForm";

/**
 * Loads the lists of an advanced search's list boxes when the form opens
 * (brief 025, part 2, step 6). `tryAgain` loads them again after a failure.
 * `load` must be the same on every render.
 */
export function useBoxLists<Lists>(
  load: (signal: AbortSignal) => Promise<Outcome<Lists>>,
): { lists: BoxLists<Lists>; tryAgain: () => void } {
  const [lists, setLists] = useState<BoxLists<Lists>>({ kind: "loading" });
  // Each "Try again" has its own number, which loads the lists again.
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    void load(controller.signal).then((outcome) => {
      if (!controller.signal.aborted) {
        setLists(
          outcome.ok
            ? { kind: "loaded", lists: outcome.data }
            : { kind: "failed", failure: outcome.failure },
        );
      }
    });
    return () => {
      controller.abort();
    };
  }, [load, attempt]);

  return {
    lists,
    tryAgain: () => {
      setLists({ kind: "loading" });
      setAttempt((count) => count + 1);
    },
  };
}
