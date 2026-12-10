import { useId } from "react";
import { Link, useLocation } from "react-router";
import { UserPlusIcon } from "lucide-react";
import { FailureAlert } from "@/components/FailureAlert";
import { PagingLine } from "@/components/PagingLine";
import { Button, buttonVariants } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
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
import { PortraitThumbnail } from "@/portraits/PortraitThumbnail";

/**
 * The height of one row: two lines of text, or a 40px thumbnail, with 6px
 * above and below, and the row's line (brief 015, part 2, step 2).
 */
const rowHeight = 53;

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
 * Nothing covers the row, so that staff can select a row's text and the whole
 * note shows when the pointer rests on it.
 */
function PatronsTable({
  list,
  busy,
}: {
  list: ListPage | undefined;
  busy: boolean;
}) {
  return (
    <Table aria-busy={busy || undefined}>
      <TableHeader>
        <TableRow>
          <TableHead className="text-right">#</TableHead>
          <TableHead>Portrait</TableHead>
          <TableHead>Name, gender and IC</TableHead>
          <TableHead>Mobile</TableHead>
          <TableHead>Patron type</TableHead>
          <TableHead>Membership</TableHead>
          <TableHead>Note</TableHead>
          <TableHead>Status</TableHead>
        </TableRow>
      </TableHeader>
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
              <Link
                to={`/patrons/${encodeURIComponent(row.id)}`}
                className="font-medium text-brand underline-offset-4 hover:underline"
              >
                {row.name}
              </Link>
              <div className="text-small text-muted-foreground">
                {row.genderAndIc}
              </div>
            </TableCell>
            <TableCell>{row.mobile}</TableCell>
            <TableCell>{row.patronType}</TableCell>
            <TableCell className="tabular-nums">{row.membership}</TableCell>
            <TableCell>
              {/* One line, cut with "…"; the whole note shows on hover. */}
              <div className="max-w-64 truncate" title={row.note}>
                {row.note ?? dash}
              </div>
            </TableCell>
            <TableCell>
              <StatusMark expired={row.expired} />
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}

/** A dot and "Active" in green, or "Expired" in red (step 4). */
function StatusMark({ expired }: { expired: boolean }) {
  return (
    <span
      className={cn(
        "inline-flex items-center gap-1.5 font-medium",
        expired ? "text-destructive" : "text-success",
      )}
    >
      <span
        aria-hidden="true"
        className={cn(
          "size-2 rounded-full",
          expired ? "bg-destructive" : "bg-success",
        )}
      />
      {expired ? "Expired" : "Active"}
    </span>
  );
}
