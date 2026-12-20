import { Link } from "react-router";
import type { LinkCell } from "@/history/history";

/** A table cell's text, which opens a page when the record is known, and is plain text otherwise. */
export function LinkedText({ cell }: { cell: LinkCell }) {
  return cell.link === undefined ? (
    cell.text
  ) : (
    <Link
      to={cell.link}
      className="font-medium text-brand underline-offset-4 hover:underline"
    >
      {cell.text}
    </Link>
  );
}
