/**
 * When a message panel that staff closed shows again (brief 040, part 2,
 * steps 2 and 5). `closed` holds the message that the panel showed when staff
 * pressed its cross, or is undefined while they have not. The panel stays
 * closed while it shows that same message, and shows again for a new one: a
 * new object, even with the same text, or a different text.
 *
 * A panel whose page gives it no message (`undefined`) stays closed until the
 * page draws it anew, as it does when the page clears the last outcome while
 * a request runs.
 */
export function panelShows(
  closed: { message: unknown } | undefined,
  message: unknown,
): boolean {
  return closed === undefined || !Object.is(closed.message, message);
}
