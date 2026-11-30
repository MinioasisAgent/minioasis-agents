export type Theme = "light" | "dark";

/** The key in localStorage that keeps the staff member's choice of theme. */
export const themeKey = "minioasis.theme";

/** The stored choice when there is a valid one, otherwise the system's preference. */
export function chooseInitialTheme(
  stored: string | null | undefined,
  systemPrefersDark: boolean,
): Theme {
  if (stored === "light" || stored === "dark") {
    return stored;
  }
  return systemPrefersDark ? "dark" : "light";
}
