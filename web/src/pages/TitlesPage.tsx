import { useId } from "react";
import { Link, useLocation } from "react-router";
import { BookPlusIcon } from "lucide-react";
import { LinkedText } from "@/components/LinkedText";
import { LoadFailure } from "@/components/LoadFailure";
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
import { TitleAdvancedSearch } from "@/titles/TitleAdvancedSearch";
import { titleSearchRequest } from "@/titles/titleSearch";
import { useTitleCount } from "@/titles/useTitleCount";
import {
  emptyListMessage,
  orderLine,
  titleSearchLabel,
  titlesMemory,
  titlesView,
  totalText,
  type TitlesPage as ListPage,
} from "@/titles/titlesList";

/** Every row holds a cover thumbnail, the row's tallest cell (brief 020, part 2, step 8). */
const rowHeight = thumbnailRowHeight;

/**
 * The columns of the list (step 4, and brief 027, part 2, step 3), each as
 * wide as its content (FE-009).
 */
const columns: TableColumn[] = [
  { key: "number", header: "#", className: "text-right" },
  { key: "cover", header: "Cover" },
  { key: "title", header: "Title, author and ISBN" },
  { key: "materialType", header: "Material type" },
  { key: "copies", header: "Copies", className: "text-right" },
  {
    key: "checkouts",
    header: "Checkouts",
    className: "text-right",
  },
  { key: "lastCheckout", header: "Last checkout" },
  { key: "lastModified", header: "Last modified" },
];

/** Reads one page of titles and turns the answer into what the list shows. */
async function loadTitlesPage(search: Search, signal: AbortSignal) {
  return titlesView(
    search,
    await searchTitles(titleSearchRequest(search), signal),
  );
}

/**
 * The titles list, `/titles` (brief 010, part 2). Each history entry gets its
 * own page, as on the patrons list: choosing "Titles" in the sidebar while the
 * page shows starts the list over, and Back to an older entry shows that
 * entry's remembered list (step 7).
 */
export function TitlesPage() {
  const location = useLocation();
  // The navigation state is the browser's, so its type is not known.
  const navigationState: unknown = location.state;
  return (
    <TitlesList
      key={location.key}
      entry={location.key}
      navigationState={navigationState}
    />
  );
}

function TitlesList({
  entry,
  navigationState,
}: {
  entry: string;
  navigationState: unknown;
}) {
  const inputId = useId();
  const messageId = `${inputId}-message`;
  // The list follows the typing in the field (step 3) or the form's "Search"
  // (brief 025, step 5), "Try again" repeats the last request, and Back shows
  // the same field or form, page, and rows (step 7, and brief 025, step 8).
  const { query, change, setPage, tryAgain, state, listArea } = useSearchList({
    entry,
    navigationState,
    memory: titlesMemory,
    rowHeight,
    load: loadTitlesPage,
  });

  const { view, loading } = state;
  const list = view.kind === "list" ? view.list : undefined;
  const emptyMessage = list === undefined ? undefined : emptyListMessage(list);
  // The total arrives after the rows, and only when the rows do not tell it
  // (step 6). "Try again" counts again.
  const { total, recount } = useTitleCount(entry, list);

  let content;
  if (view.kind === "failed") {
    content = (
      <LoadFailure
        failure={view.failure}
        onTryAgain={() => {
          recount();
          tryAgain();
        }}
      />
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
          list={
            total === undefined
              ? { ...list, rowCount: list.rows.length }
              : { ...list, rowCount: list.rows.length, total }
          }
          onPage={setPage}
        />
      </div>
    );
  }

  // The total, once known, and the order of the list, beside the field or
  // the form's buttons (step 2), as on the patrons list.
  const summary = (
    <p className="flex flex-wrap gap-x-3 text-body">
      {total !== undefined && (
        <span className="font-medium tabular-nums">{totalText(total)}</span>
      )}
      <span className="text-muted-foreground">{orderLine}</span>
    </p>
  );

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
        {query.advancedOpen ? (
          <TitleAdvancedSearch
            query={query}
            change={change}
            refusal={view.kind === "invalid" ? view.failure : undefined}
            beside={summary}
          />
        ) : (
          <>
            <Label htmlFor={inputId}>{titleSearchLabel}</Label>
            <div className="flex flex-wrap items-center gap-x-4 gap-y-1">
              <div className="flex gap-2">
                <Input
                  id={inputId}
                  className="w-80"
                  type="text"
                  autoFocus
                  autoComplete="off"
                  value={query.text}
                  onChange={(event) => {
                    change({ kind: "typed", text: event.target.value });
                  }}
                  aria-invalid={view.kind === "invalid" || undefined}
                  aria-describedby={
                    view.kind === "invalid" ? messageId : undefined
                  }
                />
                <Button
                  variant="outline"
                  onClick={() => {
                    change({ kind: "advanced-opened" });
                  }}
                >
                  Advanced search
                </Button>
              </div>
              {summary}
            </div>
            {view.kind === "invalid" && (
              <p id={messageId} className="text-small text-destructive">
                <span className="font-medium">{view.failure.title}</span>
                {view.failure.detail !== undefined && ` ${view.failure.detail}`}
              </p>
            )}
          </>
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
              <CoverThumbnail titleId={row.id} title={row.title.text} />
            </TableCell>
            <TableCell>
              <div className="truncate">
                <LinkedText cell={row.title} />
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
