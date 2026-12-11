import { useId } from "react";
import { Link, useLocation } from "react-router";
import { UserPlusIcon } from "lucide-react";
import { FailureAlert } from "@/components/FailureAlert";
import { PagingLine } from "@/components/PagingLine";
import { Button, buttonVariants } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import { TableBody, TableCell, TableRow } from "@/components/ui/table";
import { rowNumber } from "@/lib/paging";
import type { Search } from "@/lib/searchList";
import { useSearchList } from "@/lib/useSearchList";
import { cn } from "@/lib/utils";
import { dash } from "@/patrons/display";
import { searchPatrons } from "@/patrons/patronApi";
import {
  listsEveryPatron,
  noMatchMessage,
  noPatronsMessage,
  orderLine,
  patronsMemory,
  patronsView,
  totalText,
  type PatronsPage as ListPage,
} from "@/patrons/patronsList";
import { thumbnailRowHeight } from "@/photos/thumbnailSize";
import { PortraitThumbnail } from "@/portraits/PortraitThumbnail";
import { StatusMark } from "@/patrons/StatusMark";

/** Every row holds a portrait thumbnail, the row's tallest cell (brief 020, part 2, step 8). */
const rowHeight = thumbnailRowHeight;

/** The columns of the list (step 4), with their normal widths (FE-009). */
const columns: TableColumn[] = [
  { key: "number", header: "#", width: 56, className: "text-right" },
  { key: "portrait", header: "Portrait", width: 114 },
  { key: "name", header: "Name, gender and IC", width: 240 },
  { key: "mobile", header: "Mobile", width: 124 },
  { key: "patronType", header: "Patron type", width: 140 },
  { key: "membership", header: "Membership", width: 200 },
  { key: "note", header: "Note", width: 220 },
  { key: "status", header: "Status", width: 96 },
];

/** Reads one page of patrons and turns the answer into what the list shows. */
async function loadPatronsPage(search: Search, signal: AbortSignal) {
  return patronsView(search, await searchPatrons(search, signal));
}

/**
 * The patrons list, `/patrons` (brief 016, part 2). Each history entry gets
 * its own page: choosing "Patrons" in the sidebar while the page shows makes
 * a new entry at the same address, which starts the list over, and Back to an
 * older entry shows that entry's remembered list (step 9).
 */
export function PatronsPage() {
  const entry = useLocation().key;
  return <PatronsList key={entry} entry={entry} />;
}

function PatronsList({ entry }: { entry: string }) {
  const inputId = useId();
  const messageId = `${inputId}-message`;
  // The list follows the typing (step 3), "Try again" repeats the last
  // request (step 8), and Back shows the same text, page, and rows (step 9).
  const { text, setText, setPage, tryAgain, state, listArea } = useSearchList({
    entry,
    memory: patronsMemory,
    rowHeight,
    load: loadPatronsPage,
  });

  const { view, loading } = state;
  const list = view.kind === "list" ? view.list : undefined;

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
    content = <PatronsTable list={undefined} busy />;
  } else if (list?.total === 0) {
    content = (
      <p className="text-body">
        {listsEveryPatron(list.text) ? noPatronsMessage : noMatchMessage}
      </p>
    );
  } else if (list !== undefined) {
    content = (
      <div className="flex flex-col gap-3">
        <PatronsTable list={list} busy={loading} />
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
        <h1 className="text-page-title">Patrons</h1>
        <Link to="/patrons/new" className={buttonVariants()}>
          <UserPlusIcon aria-hidden="true" />
          Add patron
        </Link>
      </div>

      <div
        role="search"
        aria-label="Find patrons"
        className="flex flex-col gap-1.5"
      >
        <Label htmlFor={inputId}>Card number, name, IC or mobile</Label>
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
          {list !== undefined && (
            <p className="flex flex-wrap gap-x-3 text-body">
              <span className="font-medium tabular-nums">
                {totalText(list.total)}
              </span>
              <span className="text-muted-foreground">
                {orderLine(list.text)}
              </span>
            </p>
          )}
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

/**
 * One page of patrons (step 4). The name is the link to the patron's page.
 * Nothing covers the row, so that staff can select a row's text, and a cut
 * text, such as a long note, shows whole when the pointer rests on it.
 */
function PatronsTable({
  list,
  busy,
}: {
  list: ListPage | undefined;
  busy: boolean;
}) {
  return (
    <ResizableTable
      storageKey="patrons"
      columns={columns}
      aria-busy={busy || undefined}
    >
      <TableBody>
        {list?.rows.map((row, index) => (
          <TableRow
            key={row.id}
            className={cn(
              // Every cell of an expired patron's row is light red.
              row.expired && "bg-destructive/10 hover:bg-destructive/15",
            )}
          >
            <TableCell className="text-right text-muted-foreground tabular-nums">
              {rowNumber(list, index)}
            </TableCell>
            <TableCell>
              <PortraitThumbnail patronId={row.id} />
            </TableCell>
            <TableCell>
              <div className="truncate">
                <Link
                  to={`/patrons/${encodeURIComponent(row.id)}`}
                  className="font-medium text-brand underline-offset-4 hover:underline"
                >
                  {row.name}
                </Link>
              </div>
              <div className="truncate text-small text-muted-foreground">
                {row.genderAndIc}
              </div>
            </TableCell>
            <TableCell>{row.mobile}</TableCell>
            <TableCell>{row.patronType}</TableCell>
            <TableCell className="tabular-nums">{row.membership}</TableCell>
            <TableCell>{row.note ?? dash}</TableCell>
            <TableCell>
              <StatusMark expired={row.expired} />
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </ResizableTable>
  );
}
