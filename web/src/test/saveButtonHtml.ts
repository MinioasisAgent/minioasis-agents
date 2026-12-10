import { expect } from "vitest";

/**
 * Checks of the HTML that the server renderer draws for a form that follows
 * FE-007: its save button is the only disabled control, and the line that the
 * button names says why.
 */
export function expectOnlySaveDisabled(
  html: string,
  text: string,
  reason: string,
) {
  const save =
    new RegExp(`(<button\\b[^>]*>)${text}</button>`).exec(html)?.[1] ?? "";
  expect(save).toMatch(/\sdisabled[=\s>]/);
  expect(html.match(/\sdisabled[=\s>]/g)).toHaveLength(1);
  const lineId = /aria-describedby="([^"]+)"/.exec(save)?.[1] ?? "";
  expect(html).toContain(
    `<p id="${lineId}" class="text-small text-muted-foreground">${reason}</p>`,
  );
}
