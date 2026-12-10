import { useEffect, useRef, useState } from "react";
import {
  preparePhotoInBrowser,
  type Preparation,
  type PhotoKind,
  type PreparedPhoto,
} from "./preparePhoto";

/**
 * A photo that staff chose on a form that adds a record, and how far its
 * preparation is. Nothing is stored until the form saves the record.
 */
export type PhotoChoice =
  | { kind: "none" }
  | { kind: "preparing"; preparation: Promise<Preparation> }
  | { kind: "ready"; photo: PreparedPhoto }
  | { kind: "failed"; message: string };

/**
 * The optional photo of a form that adds a record: the Add title form's cover
 * (brief 012, decision "The Add a title form") and the Add patron form's
 * portrait (brief 018, part 2, steps 1 to 4). Only the latest choice counts:
 * the result of an older preparation is ignored.
 */
export function usePhotoChoice(kind: PhotoKind) {
  const [choice, setChoice] = useState<PhotoChoice>({ kind: "none" });
  // The number of the latest photo that staff chose.
  const latest = useRef(0);
  const mounted = useRef(false);

  useEffect(() => {
    mounted.current = true;
    return () => {
      mounted.current = false;
    };
  }, []);

  function choose(file: File) {
    latest.current += 1;
    const number = latest.current;
    const preparation = preparePhotoInBrowser(file, kind);
    setChoice({ kind: "preparing", preparation });
    void preparation.then((prepared) => {
      if (mounted.current && latest.current === number) {
        setChoice(
          prepared.ok
            ? { kind: "ready", photo: prepared.photo }
            : { kind: "failed", message: prepared.message },
        );
      }
    });
  }

  function clear() {
    latest.current += 1;
    setChoice({ kind: "none" });
  }

  return { choice, choose, clear, toSend: () => photoToSend(choice) };
}

/** The photo to send with the record: one that is ready, or one whose preparation still runs. */
export function photoToSend(
  choice: PhotoChoice,
): Promise<Preparation> | undefined {
  switch (choice.kind) {
    case "preparing":
      return choice.preparation;
    case "ready":
      return Promise.resolve({ ok: true, photo: choice.photo });
    default:
      return undefined;
  }
}
