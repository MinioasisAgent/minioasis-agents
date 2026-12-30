import { useId } from "react";
import { Link, useLocation } from "react-router";
import { UserPlusIcon } from "lucide-react";
import { PatronsIcon } from "@/components/ColourIcons";
import { PageHeading } from "@/components/IconHeading";
import { LinkedText } from "@/components/LinkedText";
import { LoadFailure } from "@/components/LoadFailure";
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
import { PatronAdvancedSearch } from "@/patrons/PatronAdvancedSearch";
import { patronSearchRequest } from "@/patrons/patronSearch";
import {
  listsEveryPatron,
  noMatchMessage,
  noPatronsMessage,
  orderLine,
  patronSearchLabel,
  patronsMemory,
  patronsView,
  totalText,
  type PatronsPage as ListPage,
} from "@/patrons/patronsList";
import { thumbnailRowHeight } from "@/photos/thumbnailSize";
import { PortraitThumbnail } from "@/portraits/PortraitThumbnail";
import { StatusMark } from "@/patrons/StatusMark";
import { stateLabel } from "@/patrons/status";

/** Every row holds a portrait thumbnail, and no cell is taller (brief 020, part 2, step 8). */
const rowHeight = thumbnailRowHeight;

/** The columns of the list (step 4), each as wide as its content (FE-009). */
const columns: TableColumn[] = [
  { key: "number", header: "#", className: "text-right" },
  { key: "portrait", header: "Portrait" },
  { key: "name", header: "Name, gender and ID" },
  { key: "mobile", header: "Mobile" },
  { key: "patronType", header: "Patron type" },
  { key: "membership", header: "Membership" },
  { key: "note", header: "Note" },
  { key: "status", header: "Status" },
];

/** Reads one page of patrons and turns the answer into what the list shows. */
async function loadPatronsPage(search: Search, signal: AbortSignal) {
  return patronsView(
    search,
    await searchPatrons(patronSearchRequest(search), signal),
  );
}

/**
 * The patrons list, `/patrons` (brief 016, part 2). Each history entry gets
 * its own page: choosing "Patrons" in the sidebar while the page shows makes
 * a new entry at the same address, which starts the list over, and Back to an
 * older entry shows that entry's remembered list (step 9).
 */
export function PatronsPage() {
  const location = useLocation();
  // The navigation state is the browser's, so its type is not known.
  const navigationState: unknown = location.state;
  return (
    <PatronsList
      key={location.key}
      entry={location.key}
      navigationState={navigationState}
    />
  );
}

function PatronsList({
  entry,
  navigationState,
}: {
  entry: string;
  navigationState: unknown;
}) {
  const inputId = useId();
  const messageId = `${inputId}-message`;
  // The list follows the typing in the field (step 3) or the form's "Search"
  // (brief 025, step 5), "Try again" repeats the last request (step 8), and
  // Back shows the same field or form, page, and rows (step 9, and brief 025,
  // step 8).
  const { query, change, setPage, tryAgain, state, listArea } = useSearchList({
    entry,
    navigationState,
    memory: patronsMemory,
    rowHeight,
    load: loadPatronsPage,
  });

  const { view, loading } = state;
  const list = view.kind === "list" ? view.list : undefined;

  let content;
  if (view.kind === "failed") {
    content = <LoadFailure failure={view.failure} onTryAgain={tryAgain} />;
  } else if (view.kind === "waiting") {
    // Before the first page arrives, the table shows its headings and no row.
    content = <PatronsTable list={undefined} busy />;
  } else if (list?.total === 0) {
    content = (
      <p className="text-body">
        {listsEveryPatron(list) ? noPatronsMessage : noMatchMessage}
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

  // The total and the order of the list, beside the field or the form's buttons (step 2).
  const summary = list !== undefined && (
    <p className="flex flex-wrap gap-x-3 text-body">
      <span className="font-medium tabular-nums">{totalText(list.total)}</span>
      <span className="text-muted-foreground">{orderLine(list)}</span>
    </p>
  );

  return (
    <div className="flex flex-col gap-4">
      <div className="flex items-center justify-between gap-4">
        <PageHeading icon={PatronsIcon}>Patrons</PageHeading>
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
        {query.advancedOpen ? (
          <PatronAdvancedSearch
            query={query}
            change={change}
            refusal={view.kind === "invalid" ? view.failure : undefined}
            beside={summary}
          />
        ) : (
          <>
            <Label htmlFor={inputId}>{patronSearchLabel}</Label>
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
              // Every cell of a suspended patron's row is light yellow, and
              // of a terminated patron's row light red (brief 030, step 6).
              row.state === "suspended" &&
                "bg-suspended-row hover:bg-suspended-row-hover",
              row.state === "terminated" &&
                "bg-destructive/10 hover:bg-destructive/15",
            )}
          >
            <TableCell className="text-right text-muted-foreground tabular-nums">
              {rowNumber(list, index)}
            </TableCell>
            <TableCell>
              <PortraitThumbnail patronId={row.id} name={row.portraitHeading} />
            </TableCell>
            <TableCell>
              <div className="truncate">
                <LinkedText cell={row.name} />
              </div>
              <div className="truncate text-small text-muted-foreground">
                {row.genderAndIdNumber}
              </div>
            </TableCell>
            <TableCell>{row.mobile}</TableCell>
            <TableCell>{row.patronType}</TableCell>
            <TableCell className="tabular-nums">{row.membership}</TableCell>
            <TableCell>
              {/* Six lines are as high as the portrait, so the row keeps its height. */}
              <div className="line-clamp-6 break-words whitespace-pre-wrap">
                {row.note ?? dash}
              </div>
            </TableCell>
            <TableCell>
              <StatusMark state={row.state} text={stateLabel(row.state)} />
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </ResizableTable>
  );
}
