/**
 * The size of a thumbnail in a table's row, and the height of that row
 * (brief 020, part 2, step 8, and FE-008).
 */

/** A thumbnail, and its stand-in tiles, are 90 × 120 pixels. */
export const thumbnailWidth = 90;
export const thumbnailHeight = 120;

/**
 * The height of a row with a thumbnail: the thumbnail, the cell's 6px above
 * and below it (brief 015, part 2, step 2), and the row's 1px line. The
 * thumbnail is the tallest cell of the row: every other cell holds one or
 * two lines of text, which are cut with "…" rather than wrapped (FE-009), or
 * a note of at most six lines of 20px, which are as high as the thumbnail.
 */
export const thumbnailRowHeight = thumbnailHeight + 2 * 6 + 1;
