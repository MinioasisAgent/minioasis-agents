import { useId } from "react";
import { Link, useLocation } from "react-router";
import { BookPlusIcon } from "lucide-react";
import { FailureAlert } from "@/components/FailureAlert";
import { PagingLine } from "@/components/PagingLine";
import { Button, buttonVariants } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import { TableBody, TableCell, TableRow } from "@/components/ui/table";
import { CoverThumbnail } from "@/covers/CoverThumbnail";
import { rowNumber } from "@/lib/paging";
import { thumbnailRowHeight } from "@/photos/thumbnailSize";
import type { Search } from "@/lib/searchList";
import { useSearchList } from "@/lib/useSearchList";
import { searchTitles } from "@/titles/titleApi";
import {
  emptyListMessage,
  orderLine,
  titlesMemory,
  titlesView,
  type TitlesPage as ListPage,
} from "@/titles/titlesList";
import { titlePath } from "@/titles/saveTitle";

/** Every row holds a cover thumbnail, the row's tallest cell (brief 020, part 2, step 8). */
const rowHeight = thumbnailRowHeight;

/**
 * The columns of the list (step 4, and brief 027, part 2, step 3), with their
 * normal widths (FE-009).
 */
const columns: TableColumn[] = [
  { key: "number", header: "#", width: 56, className: "text-right" },
  { key: "cover", header: "Cover", width: 114 },
  { key: "title", header: "Title, author and ISBN", width: 420 },
  { key: "materialType", header: "Material type", width: 160 },
  { key: "copies", header: "Copies", width: 80, className: "text-right" },
  {
    key: "checkouts",
    header: "Checkouts",
    width: 100,
    className: "text-right",
  },
  { key: "lastCheckout", header: "Last checkout", width: 130 },
  { key: "lastModified", header: "Last modified", width: 130 },
];

/** Reads one page of titles and turns the answer into what the list shows. */
async function loadTitlesPage(search: Search, signal: AbortSignal) {
  return titlesView(search, await searchTitles(search, signal));
}

/**
 * The titles list, `/titles` (brief 010, part 2). Each history entry gets its
 * own page, as on the patrons list: choosing "Titles" in the sidebar while the
 * page shows starts the list over, and Back to an older entry shows that
 * entry's remembered list (step 7).
 */
export function TitlesPage() {
  const entry = useLocation().key;
  return <TitlesList key={entry} entry={entry} />;
}

function TitlesList({ entry }: { entry: string }) {
  const inputId = useId();
  const messageId = `${inputId}-message`;
  // The list follows the typing (step 3), "Try again" repeats the last
  // request, and Back shows the same text, page, and rows (step 7).
  const { text, setText, setPage, tryAgain, state, listArea } = useSearchList({
    entry,
    memory: titlesMemory,
    rowHeight,
    load: loadTitlesPage,
  });

  const { view, loading } = state;
  const list = view.kind === "list" ? view.list : undefined;
  const emptyMessage = list === undefined ? undefined : emptyListMessage(list);

  let content;
  if (view.kind === "failed") {
    content = (
      <div className="flex flex-col items-start gap-4">
        <FailureAlert failure={view.failure} />
        <Button variant="outline" onClick={tryAgain}>
          Try again
        </Button>
      </div>
    );
  } else if (view.kind === "waiting") {
    // Before the first page arrives, the table shows its headings and no row.
    content = <TitlesTable list={undefined} busy />;
  } else if (emptyMessage !== undefined) {
    content = <p className="text-body">{emptyMessage}</p>;
  } else if (list !== undefined) {
    content = (
      <div className="flex flex-col gap-3">
        <TitlesTable list={list} busy={loading} />
        <PagingLine
          list={{ ...list, rowCount: list.rows.length }}
          onPage={setPage}
        />
      </div>
    );
  }

  return (
    <div className="flex flex-col gap-4">
      <div className="flex items-center justify-between gap-4">
        <h1 className="text-page-title">Titles</h1>
        <Link to="/titles/new" className={buttonVariants()}>
          <BookPlusIcon aria-hidden="true" />
          Add title
        </Link>
      </div>

      <div
        role="search"
        aria-label="Find titles"
        className="flex flex-col gap-1.5"
      >
        <Label htmlFor={inputId}>Title, author or ISBN</Label>
        <div className="flex flex-wrap items-center gap-x-4 gap-y-1">
          <Input
            id={inputId}
            className="w-80"
            type="text"
            autoFocus
            autoComplete="off"
            value={text}
            onChange={(event) => {
              setText(event.target.value);
            }}
            aria-invalid={view.kind === "invalid" || undefined}
            aria-describedby={view.kind === "invalid" ? messageId : undefined}
          />
          <p className="text-body text-muted-foreground">{orderLine}</p>
        </div>
        {view.kind === "invalid" && (
          <p id={messageId} className="text-small text-destructive">
            <span className="font-medium">{view.failure.title}</span>
            {view.failure.detail !== undefined && ` ${view.failure.detail}`}
          </p>
        )}
      </div>

      <div ref={listArea}>{content}</div>
    </div>
  );
}

/** One page of titles (step 4). The title is the link to the title's page. */
function TitlesTable({
  list,
  busy,
}: {
  list: ListPage | undefined;
  busy: boolean;
}) {
  return (
    <ResizableTable
      storageKey="titles"
      columns={columns}
      aria-busy={busy || undefined}
    >
      <TableBody>
        {list?.rows.map((row, index) => (
          <TableRow key={row.id}>
            <TableCell className="text-right text-muted-foreground tabular-nums">
              {rowNumber(list, index)}
            </TableCell>
            <TableCell>
              <CoverThumbnail titleId={row.id} />
            </TableCell>
            <TableCell>
              <div className="truncate">
                <Link
                  to={titlePath(row.id)}
                  className="font-medium text-brand underline-offset-4 hover:underline"
                >
                  {row.title}
                </Link>
              </div>
              <div className="truncate text-small text-muted-foreground">
                {row.authorAndIsbn}
              </div>
            </TableCell>
            <TableCell>{row.materialType}</TableCell>
            <TableCell className="text-right tabular-nums">
              {row.copies}
            </TableCell>
            <TableCell className="text-right tabular-nums">
              {row.checkouts}
            </TableCell>
            <TableCell className="tabular-nums">{row.lastCheckout}</TableCell>
            <TableCell className="tabular-nums">{row.lastModified}</TableCell>
          </TableRow>
        ))}
      </TableBody>
    </ResizableTable>
  );
}
