import { useEffect, useId, useReducer, useRef, useState } from "react";
import { CircleCheckIcon } from "lucide-react";
import { FailureAlert } from "@/components/FailureAlert";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogClose,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { TableBody, TableCell, TableRow } from "@/components/ui/table";
import { emptySearchQuery } from "@/lib/searchQuery";
import { useSearchQuery } from "@/lib/useSearchQuery";
import { searchTitles } from "@/titles/titleApi";
import { TitleAdvancedSearch } from "@/titles/TitleAdvancedSearch";
import { titleSearchRequest } from "@/titles/titleSearch";
import {
  cancelReservation,
  loadPatronReservations,
  placeReservation,
} from "./reservationApi";
import {
  actionView,
  cancelledLine,
  cancelQuestion,
  checkReservationsSentence,
  findTitlesPageSize,
  foundTitlesLine,
  foundTitlesView,
  loadingReservations,
  nextFoundTitles,
  nextReservations,
  noFoundTitles,
  noReservationsMessage,
  reservationRows,
  reservationsHeading,
  reservedLine,
  searchesFor,
  type ActionView,
  type FoundTitle,
  type ReservationRow,
  type ReservationsList,
} from "./reservations";

/** The request that runs, which names the button that shows it (steps 3 and 4). */
type Pending =
  | { kind: "reserve"; titleId: string }
  | { kind: "cancel"; reservationId: string };

/**
 * The tab "Reservations" of the patron's page (brief 023, part 2, steps 1 to
 * 6): "Find a title" with "Reserve" on each title, the panel that says what
 * the last "Reserve" or "Cancel" did, and the table of the patron's
 * reservations. The page gives each patron a new instance.
 */
export function PatronReservations({ patronId }: { patronId: string }) {
  const [list, dispatch] = useReducer(nextReservations, loadingReservations);
  // Each load of the table has its own number; a new number loads again.
  const [load, setLoad] = useState(0);
  const [view, setView] = useState<ActionView>({ kind: "none" });
  const [pending, setPending] = useState<Pending>();
  // The row whose "Cancel" asks first (step 4). It stays set while the
  // dialog closes, so that the question keeps its title.
  const [toCancel, setToCancel] = useState<ReservationRow>();
  const [asking, setAsking] = useState(false);
  // Set at once, so that while one request runs every "Reserve" and
  // "Cancel" ignores a press (steps 3 and 4, FE-007).
  const running = useRef(false);

  useEffect(() => {
    // A new load, and leaving the page, abort the load that runs, so that
    // only the answer of the latest load is shown.
    const controller = new AbortController();
    void loadPatronReservations(patronId, controller.signal).then((outcome) => {
      if (!controller.signal.aborted) {
        dispatch({ kind: "load-ended", outcome });
      }
    });
    return () => {
      controller.abort();
    };
  }, [patronId, load]);

  function reload() {
    dispatch({ kind: "load-started" });
    setLoad((count) => count + 1);
  }

  /** Places the reservation, and says whether it was placed. */
  async function reserve(title: FoundTitle): Promise<boolean> {
    if (running.current) {
      return false;
    }
    running.current = true;
    setView({ kind: "none" });
    setPending({ kind: "reserve", titleId: title.id });
    const outcome = await placeReservation(patronId, title.id);
    running.current = false;
    setPending(undefined);
    const next = actionView(outcome, (reservation) =>
      reservedLine(reservation, title.title),
    );
    setView(next);
    reload();
    return next.kind === "done";
  }

  async function cancel(row: ReservationRow) {
    if (running.current) {
      return;
    }
    running.current = true;
    setView({ kind: "none" });
    setPending({ kind: "cancel", reservationId: row.id });
    const outcome = await cancelReservation(patronId, row.id);
    running.current = false;
    setPending(undefined);
    setView(actionView(outcome, () => cancelledLine(row.title)));
    reload();
  }

  return (
    <div className="flex flex-col gap-4">
      <FindTitle pending={pending} onReserve={reserve} />
      <ActionPanel view={view} />
      <ReservationsSection
        list={list}
        pending={pending}
        onTryAgain={reload}
        onCancel={(row) => {
          if (!running.current) {
            setToCancel(row);
            setAsking(true);
          }
        }}
      />
      <Dialog
        open={asking}
        onOpenChange={(open) => {
          if (!open) {
            setAsking(false);
          }
        }}
      >
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{cancelQuestion(toCancel?.title ?? "")}</DialogTitle>
          </DialogHeader>
          <DialogFooter>
            <DialogClose render={<Button variant="outline" />}>
              Keep
            </DialogClose>
            <Button
              variant="destructive"
              onClick={() => {
                setAsking(false);
                if (toCancel !== undefined) {
                  void cancel(toCancel);
                }
              }}
            >
              Cancel reservation
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
}

/** What the last "Reserve" or "Cancel" did (steps 3 to 6). */
function ActionPanel({ view }: { view: ActionView }) {
  switch (view.kind) {
    case "none":
      return null;
    case "done":
      return (
        <Alert role="status" variant="success" className="max-w-2xl">
          <CircleCheckIcon aria-hidden="true" />
          <AlertTitle>{view.line}</AlertTitle>
        </Alert>
      );
    case "refused":
      return <FailureAlert failure={view.failure} />;
    case "failed":
      return (
        <FailureAlert failure={view.failure}>
          <AlertDescription>{checkReservationsSentence}</AlertDescription>
        </FailureAlert>
      );
  }
}

/**
 * "Find a title" (step 2, and brief 025, part 2, step 9), with the search of
 * the titles list: the simple field, or its advanced search. While the field
 * is empty, or the form has no filled box, no titles are shown, and emptying
 * the field forgets the earlier titles. While staff type, it shows up to 50
 * titles that match: 300 milliseconds after the last key, it asks for the new
 * text, and a newer request aborts the older one. The form asks on "Search"
 * and Enter. Only a placed reservation empties the field or the form (steps
 * 3 and 5).
 */
function FindTitle({
  pending,
  onReserve,
}: {
  pending: Pending | undefined;
  onReserve: (title: FoundTitle) => Promise<boolean>;
}) {
  const inputId = useId();
  const messageId = `${inputId}-message`;
  // An emptied field takes effect at once. The change of the search aborts a
  // request that is still running, and then forgets the titles.
  const [query, change] = useSearchQuery(emptySearchQuery, {
    emptyAtOnce: true,
  });
  // Each "Try again" has its own number, which repeats the last request.
  const [attempt, setAttempt] = useState(0);
  const [state, dispatch] = useReducer(nextFoundTitles, noFoundTitles);
  const { applied } = query;

  useEffect(() => {
    if (!searchesFor(applied)) {
      // This runs after the cleanup has aborted the earlier request, so no
      // late answer can bring the earlier titles back.
      dispatch({ kind: "cleared" });
      return undefined;
    }
    const search = {
      text: applied.text,
      form: applied.form,
      page: 1,
      pageSize: findTitlesPageSize,
    };
    const controller = new AbortController();
    dispatch({ kind: "load-started" });
    void searchTitles(titleSearchRequest(search), controller.signal).then(
      (outcome) => {
        if (!controller.signal.aborted) {
          dispatch({
            kind: "load-ended",
            view: foundTitlesView(applied.text, outcome),
          });
        }
      },
    );
    return () => {
      controller.abort();
    };
  }, [applied, attempt]);

  // The field hides the titles as soon as it is emptied; the form shows what
  // its last search found.
  const searching = query.advancedOpen
    ? searchesFor(applied)
    : searchesFor({ text: query.text });
  const { view, loading } = state;
  const refusal =
    searching && view.kind === "invalid" ? view.failure : undefined;

  function reserve(title: FoundTitle) {
    void onReserve(title).then((placed) => {
      if (placed) {
        change({ kind: "emptied" });
      }
    });
  }

  let content;
  if (!searching) {
    content = null;
  } else if (view.kind === "failed") {
    content = (
      <div className="flex flex-col items-start gap-4">
        <FailureAlert failure={view.failure} />
        <Button
          variant="outline"
          onClick={() => {
            setAttempt((count) => count + 1);
          }}
        >
          Try again
        </Button>
      </div>
    );
  } else if (view.kind === "list") {
    const line = foundTitlesLine(view.list);
    content = (
      <div className="flex flex-col gap-3">
        {view.list.titles.length > 0 && (
          <FoundTitlesTable
            titles={view.list.titles}
            busy={loading}
            pending={pending}
            onReserve={reserve}
          />
        )}
        {line !== undefined && <p className="text-body">{line}</p>}
      </div>
    );
  } else if (view.kind === "waiting") {
    // Before the first answer arrives, the table shows its headings and no row.
    content = (
      <FoundTitlesTable
        titles={[]}
        busy
        pending={pending}
        onReserve={reserve}
      />
    );
  }

  return (
    <div className="flex flex-col gap-4">
      <div
        role="search"
        aria-label="Find a title"
        className="flex flex-col gap-1.5"
      >
        {query.advancedOpen ? (
          <TitleAdvancedSearch
            query={query}
            change={change}
            refusal={refusal}
          />
        ) : (
          <>
            <Label htmlFor={inputId}>Find a title</Label>
            <div className="flex gap-2">
              <Input
                id={inputId}
                className="w-80"
                type="text"
                autoComplete="off"
                value={query.text}
                onChange={(event) => {
                  change({ kind: "typed", text: event.target.value });
                }}
                aria-invalid={refusal !== undefined || undefined}
                aria-describedby={refusal === undefined ? undefined : messageId}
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
            {refusal !== undefined && (
              <p id={messageId} className="text-small text-destructive">
                <span className="font-medium">{refusal.title}</span>
                {refusal.detail !== undefined && ` ${refusal.detail}`}
              </p>
            )}
          </>
        )}
      </div>
      {content}
    </div>
  );
}

/** The columns of the titles that "Find a title" shows, each as wide as its content (FE-009). */
const foundTitleColumns: TableColumn[] = [
  { key: "title", header: "Title" },
  { key: "author", header: "Author" },
  { key: "isbn", header: "ISBN" },
  { key: "copies", header: "Copies", className: "text-right" },
  {
    key: "actions",
    header: <span className="sr-only">Actions</span>,
  },
];

function FoundTitlesTable({
  titles,
  busy,
  pending,
  onReserve,
}: {
  titles: FoundTitle[];
  busy: boolean;
  pending: Pending | undefined;
  onReserve: (title: FoundTitle) => void;
}) {
  // A box about six rows tall, which scrolls inside the page, so that the
  // reservations below it stay where they are (brief 025, step 9).
  return (
    <div className="max-h-80 w-fit max-w-full overflow-y-auto rounded-xl border border-border bg-card shadow-xs">
      <ResizableTable
        storageKey="reservationTitles"
        columns={foundTitleColumns}
        framed={false}
        aria-busy={busy || undefined}
      >
        <TableBody>
          {titles.map((title) => (
            <TableRow key={title.id}>
              <TableCell className="font-medium">{title.title}</TableCell>
              <TableCell>{title.author}</TableCell>
              <TableCell className="tabular-nums">{title.isbn}</TableCell>
              <TableCell className="text-right tabular-nums">
                {title.copies}
              </TableCell>
              <TableCell className="text-right">
                <Button
                  variant="outline"
                  size="sm"
                  onClick={() => {
                    onReserve(title);
                  }}
                >
                  {pending?.kind === "reserve" && pending.titleId === title.id
                    ? "Reserving…"
                    : "Reserve"}
                </Button>
              </TableCell>
            </TableRow>
          ))}
        </TableBody>
      </ResizableTable>
    </div>
  );
}

/**
 * "Reservations ({N})": the patron's reservations, oldest first (step 1).
 * Koha's limit bounds the list, so it is shown whole (FE-008).
 */
function ReservationsSection({
  list,
  pending,
  onTryAgain,
  onCancel,
}: {
  list: ReservationsList;
  pending: Pending | undefined;
  onTryAgain: () => void;
  onCancel: (row: ReservationRow) => void;
}) {
  const headingId = useId();

  let content;
  if (list.state === "failed") {
    content = (
      <div className="flex flex-col items-start gap-4">
        <FailureAlert failure={list.failure} />
        <Button variant="outline" onClick={onTryAgain}>
          Try again
        </Button>
      </div>
    );
  } else if (
    list.reservations !== undefined &&
    list.reservations.length === 0
  ) {
    content = <p className="text-body">{noReservationsMessage}</p>;
  } else {
    // Before the first list arrives, the table shows its headings and no row.
    content = (
      <ReservationsTable
        rows={reservationRows(list.reservations ?? [])}
        busy={list.state === "loading"}
        pending={pending}
        onCancel={onCancel}
      />
    );
  }

  return (
    <section aria-labelledby={headingId} className="flex flex-col gap-4">
      <h2 id={headingId} className="text-section-title">
        {reservationsHeading(list)}
      </h2>
      {content}
    </section>
  );
}

/** The columns of "Reservations", each as wide as its content (FE-009). The last has no heading (step 1). */
const reservationColumns: TableColumn[] = [
  { key: "number", header: "#", className: "text-right" },
  { key: "title", header: "Title" },
  { key: "reservedOn", header: "Reserved on" },
  { key: "state", header: "State" },
  {
    key: "actions",
    header: <span className="sr-only">Actions</span>,
  },
];

function ReservationsTable({
  rows,
  busy,
  pending,
  onCancel,
}: {
  rows: ReservationRow[];
  busy: boolean;
  pending: Pending | undefined;
  onCancel: (row: ReservationRow) => void;
}) {
  return (
    <ResizableTable
      storageKey="patronReservations"
      columns={reservationColumns}
      aria-busy={busy || undefined}
    >
      <TableBody>
        {rows.map((row) => (
          <TableRow key={row.id}>
            <TableCell className="text-right tabular-nums">
              {row.number}
            </TableCell>
            <TableCell className="font-medium">{row.title}</TableCell>
            <TableCell className="tabular-nums">{row.reservedOn}</TableCell>
            <TableCell>{row.state}</TableCell>
            <TableCell className="text-right">
              {row.cancellable && (
                <Button
                  variant="outline"
                  size="sm"
                  onClick={() => {
                    onCancel(row);
                  }}
                >
                  {pending?.kind === "cancel" &&
                  pending.reservationId === row.id
                    ? "Cancelling…"
                    : "Cancel"}
                </Button>
              )}
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </ResizableTable>
  );
}
