import { useState } from "react";
import { readItem, writeItem } from "@/lib/browserStorage";
import {
  clampSidebarWidth,
  sidebarClosedKey,
  sidebarWidthKey,
  storedSidebarClosed,
  storedSidebarWidth,
} from "./sidebarLayout";

const storage = () => window.localStorage;

/**
 * The sidebar's width and whether it is closed, as the browser keeps them.
 * `resize` changes the width on screen; `storeWidth` keeps it, so that a drag
 * writes to localStorage once, when it ends.
 */
export function useSidebar(): {
  width: number;
  closed: boolean;
  toggle: () => void;
  resize: (width: number) => void;
  storeWidth: (width: number) => void;
} {
  const [width, setWidth] = useState(() =>
    storedSidebarWidth(readItem(storage, sidebarWidthKey)),
  );
  const [closed, setClosed] = useState(() =>
    storedSidebarClosed(readItem(storage, sidebarClosedKey)),
  );

  function toggle(): void {
    const next = !closed;
    writeItem(storage, sidebarClosedKey, String(next));
    setClosed(next);
  }

  function resize(next: number): void {
    setWidth(clampSidebarWidth(next));
  }

  function storeWidth(next: number): void {
    writeItem(storage, sidebarWidthKey, String(clampSidebarWidth(next)));
  }

  return { width, closed, toggle, resize, storeWidth };
}
