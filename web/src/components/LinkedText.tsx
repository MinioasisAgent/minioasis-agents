import { Link } from "react-router";
import { newTab, recordLinkClassName, type LinkCell } from "@/lib/links";

/**
 * A text that opens a record's page when the record is known, and is plain
 * text otherwise (brief 052, part 2, steps 1 to 3). The page opens in a new
 * tab (step 10).
 */
export function LinkedText({ cell }: { cell: LinkCell }) {
  return cell.link === undefined ? (
    cell.text
  ) : (
    <Link to={cell.link} className={recordLinkClassName} {...newTab}>
      {cell.text}
    </Link>
  );
}
