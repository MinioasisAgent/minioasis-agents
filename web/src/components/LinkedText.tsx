import { Link } from "react-router";
import { recordLinkClassName, type LinkCell } from "@/lib/links";

/**
 * A text that opens a record's page when the record is known, and is plain
 * text otherwise (brief 052, part 2, steps 1 to 3).
 */
export function LinkedText({ cell }: { cell: LinkCell }) {
  return cell.link === undefined ? (
    cell.text
  ) : (
    <Link to={cell.link} className={recordLinkClassName}>
      {cell.text}
    </Link>
  );
}
