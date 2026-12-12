import { useEffect, useReducer, useRef } from "react";
import type { Outcome } from "@/api/settle";
import {
  preparePhotoInBrowser,
  type PhotoKind,
  type PreparedPhoto,
} from "./preparePhoto";
import { loadingPhoto, nextStoredPhoto, type StoredImage } from "./storedPhoto";

/** The three calls of a stored photo, each for the record `id`. */
export interface StoredPhotoCalls {
  load: (id: string, signal: AbortSignal) => Promise<StoredImage>;
  put: (id: string, photo: PreparedPhoto) => Promise<Outcome<undefined>>;
  remove: (id: string) => Promise<Outcome<undefined>>;
}

/**
 * Loads the stored photo of the record `id` and runs what staff do with it:
 * prepare and save a chosen file, remove the photo, and try a failed save or
 * removal again. One press is one request: while a save or a removal runs, a
 * further press does nothing. The page gives each record a new instance, so
 * that nothing of another record stays.
 */
export function useStoredPhoto(
  id: string,
  kind: PhotoKind,
  calls: StoredPhotoCalls,
) {
  const [state, dispatch] = useReducer(nextStoredPhoto, loadingPhoto);
  // Set at once, before React renders, so that one press is one request.
  const busy = useRef(false);
  const { load, put, remove: removeCall } = calls;

  useEffect(() => {
    const controller = new AbortController();
    void load(id, controller.signal).then((image) => {
      if (!controller.signal.aborted) {
        dispatch({ kind: "loaded", image });
      }
    });
    return () => {
      controller.abort();
    };
  }, [id, load]);

  async function save(photo: PreparedPhoto) {
    busy.current = true;
    dispatch({ kind: "save-started" });
    const outcome = await put(id, photo);
    busy.current = false;
    dispatch({ kind: "save-ended", photo, outcome });
  }

  async function prepareAndSave(file: File) {
    if (busy.current) {
      return;
    }
    busy.current = true;
    dispatch({ kind: "save-started" });
    const preparation = await preparePhotoInBrowser(file, kind);
    if (!preparation.ok) {
      busy.current = false;
      dispatch({ kind: "prepare-failed", message: preparation.message });
      return;
    }
    await save(preparation.photo);
  }

  async function remove() {
    if (busy.current) {
      return;
    }
    busy.current = true;
    dispatch({ kind: "remove-started" });
    const outcome = await removeCall(id);
    busy.current = false;
    dispatch({ kind: "remove-ended", outcome });
  }

  function tryAgain() {
    if (busy.current) {
      return;
    }
    if (state.work.kind === "save-failed") {
      void save(state.work.photo);
    } else if (state.work.kind === "remove-failed") {
      void remove();
    }
  }

  return {
    state,
    /** Whether a press is ignored now, read at the moment of the press. */
    isBusy: () => busy.current,
    prepareAndSave: (file: File) => void prepareAndSave(file),
    remove: () => void remove(),
    tryAgain,
  };
}
