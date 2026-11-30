import { useLayoutEffect, useState } from "react";
import { readItem, writeItem } from "@/lib/browserStorage";
import { chooseInitialTheme, themeKey, type Theme } from "./theme";

const storage = () => window.localStorage;

function systemPrefersDark(): boolean {
  return window.matchMedia("(prefers-color-scheme: dark)").matches;
}

/**
 * The current theme, and a function that switches it. The theme is set as
 * `data-theme` on the document's root element, the outermost wrapper, so that
 * it also reaches parts that render outside the app's own element, such as the
 * menu's panel.
 */
export function useTheme(): { theme: Theme; toggleTheme: () => void } {
  const [theme, setTheme] = useState<Theme>(() =>
    chooseInitialTheme(readItem(storage, themeKey), systemPrefersDark()),
  );

  useLayoutEffect(() => {
    document.documentElement.dataset.theme = theme;
  }, [theme]);

  function toggleTheme(): void {
    const next: Theme = theme === "dark" ? "light" : "dark";
    writeItem(storage, themeKey, next);
    setTheme(next);
  }

  return { theme, toggleTheme };
}
