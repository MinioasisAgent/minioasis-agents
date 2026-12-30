import { useId, useRef, useState, type RefObject } from "react";
import { CircleCheckIcon } from "lucide-react";
import { ReadyForPickupIcon, ToFetchIcon } from "@/components/ColourIcons";
import { PageHeading, SectionHeading } from "@/components/IconHeading";
import type { Outcome } from "@/api/settle";
import { FailureAlert } from "@/components/FailureAlert";
import { LinkedText } from "@/components/LinkedText";
import { LoadFailure } from "@/components/LoadFailure";
import { PagingLine } from "@/components/PagingLine";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogClose,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { TableBody, TableCell, TableRow } from "@/components/ui/table";
import { shownData, type Loaded } from "@/lib/load";
import { usePagedLoad, type Paged } from "@/lib/useLoad";
import { useWindowPageSize } from "@/lib/useWindowPageSize";
import type {
  ReadyReservationPage,
  ReservationsToFetchPage,
} from "@/reservations/answers";
import {
  loadReadyReservations,
  loadReservationsToFetch,
  setAsideCopy,
} from "@/reservations/reservationApi";
import {
  actionView,
  checkListsSentence,
  noReadyMessage,
  noToFetchMessage,
  readyIntro,
  readyRows,
  readyTotalLine,
  setAsideLine,
  setAsideQuestion,
  takeCopyFirstSentence,
  toFetchIntro,
  toFetchRows,
  toFetchTotalLine,
  type ActionView,
  type ToFetchRow,
} from "@/reservations/reservations";

/**
 * A row of "Ready for pickup" holds one line of text: the line (20px), the
 * cell's 6px above and below it (brief 015, part 2, step 2), and the row's
 * 1px line.
 */
const readyRowHeight = 20 + 2 * 6 + 1;

/**
 * A row of "To fetch from the shelf" with one copy on the shelf holds one
 * line with the small button "Set aside" (32px), the cell's 6px above and
 * below, and the row's line. Each further copy of the title adds a line of
 * 32px and the 4px gap above it, because every copy needs its whole button
 * (step 11). The backend pages titles, and the frontend learns how many
 * copies a title has only from the page itself, so the page size counts
 * titles with one copy each (FE-008): a page whose titles have more copies
 * is taller by 36px for each further copy.
 */
const toFetchRowHeight = 32 + 2 * 6 + 1;

/** The columns of "Ready for pickup", each as wide as its content (FE-009). */
const readyColumns: TableColumn[] = [
  { key: "title", header: "Title" },
  { key: "barcode", header: "Barcode" },
  { key: "patron", header: "Patron" },
  { key: "mobile", header: "Mobile" },
  { key: "readySince", header: "Ready since" },
  { key: "lastDay", header: "Last day" },
];

/** The columns of "To fetch from the shelf", each as wide as its content (FE-009). */
const toFetchColumns: TableColumn[] = [
  { key: "title", header: "Title" },
  { key: "copies", header: "Copies on the shelf" },
  { key: "patron", header: "Patron" },
  { key: "reservedOn", header: "Reserved on" },
];

function loadReadyPage(page: number, pageSize: number, signal: AbortSignal) {
  return loadReadyReservations({ page, pageSize }, signal);
}

function loadToFetchPage(page: number, pageSize: number, signal: AbortSignal) {
  return loadReservationsToFetch({ page, pageSize }, signal);
}

/** The copy whose "Set aside" asks first (step 12), with the row's patron for the question. */
interface CopyToSetAside {
  barcode: string;
  patron: string;
}

/**
 * The page "Ready for pickup", `/ready-for-pickup` (brief 023, part 2,
 * steps 7 to 9 and 11 to 13): the panel that says what the last "Set aside"
 * did, the reserved titles that staff fetch from the shelf, and the books
 * that Koha has set aside. Each list is one page, sized to the window
 * from its own top (FE-008).
 */
export function ReadyForPickupPage() {
  const toFetch = usePagedList(loadToFetchPage, toFetchRowHeight);
  const ready = usePagedList(loadReadyPage, readyRowHeight);
  const [view, setView] = useState<ActionView>({ kind: "none" });
  // The barcode whose request runs, whose button reads "Setting aside…".
  const [pending, setPending] = useState<string>();
  // The copy whose "Set aside" asks first. It stays set while the dialog
  // closes, so that the question keeps its text.
  const [toSetAside, setToSetAside] = useState<CopyToSetAside>();
  const [asking, setAsking] = useState(false);
  // Set at once, so that while one request runs every "Set aside" ignores a
  // press (step 12, FE-007).
  const running = useRef(false);

  async function setAside(barcode: string) {
    if (running.current) {
      return;
    }
    running.current = true;
    setView({ kind: "none" });
    setPending(barcode);
    const outcome = await setAsideCopy(barcode);
    running.current = false;
    setPending(undefined);
    setView(actionView(outcome, setAsideLine));
    toFetch.reload();
    ready.reload();
  }

  return (
    <div className="flex flex-col gap-6">
      <PageHeading icon={ReadyForPickupIcon}>Ready for pickup</PageHeading>
      <SetAsidePanel view={view} />
      <ToFetchSection
        list={toFetch.state}
        listArea={toFetch.listArea}
        pending={pending}
        onPage={toFetch.setPage}
        onTryAgain={toFetch.reload}
        onSetAside={(row, barcode) => {
          if (!running.current) {
            setToSetAside({ barcode, patron: row.patron.text });
            setAsking(true);
          }
        }}
      />
      <ReadySection
        list={ready.state}
        listArea={ready.listArea}
        onPage={ready.setPage}
        onTryAgain={ready.reload}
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
            <DialogTitle>
              {setAsideQuestion(
                toSetAside?.barcode ?? "",
                toSetAside?.patron ?? "",
              )}
            </DialogTitle>
            <DialogDescription>{takeCopyFirstSentence}</DialogDescription>
          </DialogHeader>
          <DialogFooter>
            <DialogClose render={<Button variant="outline" />}>
              Cancel
            </DialogClose>
            <Button
              onClick={() => {
                setAsking(false);
                if (toSetAside !== undefined) {
                  void setAside(toSetAside.barcode);
                }
              }}
            >
              Set aside
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
}

/**
 * One paged list of the page: page 1 when it opens, with as many rows of
 * `rowHeight` pixels as fit between its top and the bottom of the window. A
 * changed size starts again at page 1 (FE-008).
 */
function usePagedList<T>(
  load: (
    page: number,
    pageSize: number,
    signal: AbortSignal,
  ) => Promise<Outcome<T>>,
  rowHeight: number,
) {
  const [pageSize, setPageSize] = useState<number>();
  const listArea = useRef<HTMLDivElement>(null);
  const { state, setPage, reload } = usePagedLoad(load, pageSize);

  useWindowPageSize(listArea, rowHeight, (size) => {
    if (size !== pageSize) {
      setPageSize(size);
      setPage(1);
    }
  });

  return { state, listArea, setPage, reload };
}

/** What the last "Set aside" did (step 12). */
function SetAsidePanel({ view }: { view: ActionView }) {
  switch (view.kind) {
    case "none":
      return null;
    case "done":
      return (
        <Alert role="status" variant="success" className="max-w-2xl">
          <CircleCheckIcon aria-hidden="true" />
          <AlertTitle className="font-bold">{view.line}</AlertTitle>
        </Alert>
      );
    case "refused":
      return <FailureAlert failure={view.failure} />;
    case "failed":
      return (
        <FailureAlert failure={view.failure}>
          <AlertDescription>{checkListsSentence}</AlertDescription>
        </FailureAlert>
      );
  }
}

/** "To fetch from the shelf": one page of the reserved titles with a copy on the shelf (steps 11 to 13). */
function ToFetchSection({
  list,
  listArea,
  pending,
  onPage,
  onTryAgain,
  onSetAside,
}: {
  list: Loaded<Paged<ReservationsToFetchPage>>;
  listArea: RefObject<HTMLDivElement | null>;
  pending: string | undefined;
  onPage: (page: number) => void;
  onTryAgain: () => void;
  onSetAside: (row: ToFetchRow, barcode: string) => void;
}) {
  const headingId = useId();
  const shown = shownData(list);

  let content;
  if (list.state === "failed") {
    content = <LoadFailure failure={list.failure} onTryAgain={onTryAgain} />;
  } else if (shown === undefined) {
    // Before the first page arrives, the table shows its headings and no row.
    content = (
      <ToFetchTable rows={[]} busy pending={pending} onSetAside={onSetAside} />
    );
  } else if (shown.total === 0) {
    content = <p className="text-body">{noToFetchMessage}</p>;
  } else {
    content = (
      <div className="flex flex-col gap-3">
        <ToFetchTable
          rows={toFetchRows(shown.titles)}
          busy={list.state === "loading"}
          pending={pending}
          onSetAside={onSetAside}
        />
        <PagingLine
          list={{ ...shown, rowCount: shown.titles.length }}
          onPage={onPage}
        />
      </div>
    );
  }

  return (
    <section aria-labelledby={headingId} className="flex flex-col gap-4">
      <div className="flex items-baseline gap-4">
        <SectionHeading id={headingId} icon={ToFetchIcon}>
          To fetch from the shelf
        </SectionHeading>
        {shown !== undefined && (
          <p className="text-body font-medium tabular-nums">
            {toFetchTotalLine(shown.total)}
          </p>
        )}
      </div>
      <p className="max-w-3xl text-body text-muted-foreground">
        {toFetchIntro}
      </p>
      <div ref={listArea}>{content}</div>
    </section>
  );
}

export function ToFetchTable({
  rows,
  busy,
  pending,
  onSetAside,
}: {
  rows: ToFetchRow[];
  busy: boolean;
  pending: string | undefined;
  onSetAside: (row: ToFetchRow, barcode: string) => void;
}) {
  return (
    <ResizableTable
      storageKey="toFetchFromShelf"
      columns={toFetchColumns}
      aria-busy={busy || undefined}
    >
      <TableBody>
        {rows.map((row) => (
          <TableRow key={row.key}>
            <TableCell className="font-medium">
              <LinkedText cell={row.title} />
            </TableCell>
            <TableCell>
              {/* One copy on each line, so that a column of at most 400
                  pixels shows every copy with its whole button (step 11).
                  A column that staff make narrower cuts the barcode, never
                  the button. */}
              <ul className="flex flex-col gap-1">
                {row.copies.map((copy) => (
                  <li
                    key={copy.barcode}
                    className="flex items-center gap-2 tabular-nums"
                  >
                    <span className="min-w-0 truncate">
                      <LinkedText cell={copy.barcodeLink} />
                    </span>
                    <Button
                      variant="outline"
                      size="sm"
                      onClick={() => {
                        onSetAside(row, copy.barcode);
                      }}
                    >
                      {pending === copy.barcode
                        ? "Setting aside…"
                        : "Set aside"}
                    </Button>
                  </li>
                ))}
              </ul>
            </TableCell>
            <TableCell className="tabular-nums">
              <LinkedText cell={row.patron} />
            </TableCell>
            <TableCell className="tabular-nums">{row.reservedOn}</TableCell>
          </TableRow>
        ))}
      </TableBody>
    </ResizableTable>
  );
}

/** "Ready for pickup": one page of the books that Koha has set aside, earliest last day first (steps 7 to 9). */
function ReadySection({
  list,
  listArea,
  onPage,
  onTryAgain,
}: {
  list: Loaded<Paged<ReadyReservationPage>>;
  listArea: RefObject<HTMLDivElement | null>;
  onPage: (page: number) => void;
  onTryAgain: () => void;
}) {
  const headingId = useId();
  const shown = shownData(list);

  let content;
  if (list.state === "failed") {
    content = <LoadFailure failure={list.failure} onTryAgain={onTryAgain} />;
  } else if (shown === undefined) {
    // Before the first page arrives, the table shows its headings and no row.
    content = <ReadyTable shown={undefined} busy />;
  } else if (shown.total === 0) {
    content = <p className="text-body">{noReadyMessage}</p>;
  } else {
    content = (
      <div className="flex flex-col gap-3">
        <ReadyTable shown={shown} busy={list.state === "loading"} />
        <PagingLine
          list={{ ...shown, rowCount: shown.reservations.length }}
          onPage={onPage}
        />
      </div>
    );
  }

  return (
    <section aria-labelledby={headingId} className="flex flex-col gap-4">
      <div className="flex items-baseline gap-4">
        <SectionHeading id={headingId} icon={ReadyForPickupIcon}>
          Ready for pickup
        </SectionHeading>
        {shown !== undefined && (
          <p className="text-body font-medium tabular-nums">
            {readyTotalLine(shown.total)}
          </p>
        )}
      </div>
      <p className="max-w-3xl text-body text-muted-foreground">{readyIntro}</p>
      <div ref={listArea}>{content}</div>
    </section>
  );
}

function ReadyTable({
  shown,
  busy,
}: {
  shown: ReadyReservationPage | undefined;
  busy: boolean;
}) {
  return (
    <ResizableTable
      storageKey="readyForPickup"
      columns={readyColumns}
      aria-busy={busy || undefined}
    >
      <TableBody>
        {shown !== undefined &&
          readyRows(shown.reservations).map((row) => (
            <TableRow key={row.key}>
              <TableCell className="font-medium">
                <LinkedText cell={row.title} />
              </TableCell>
              <TableCell>
                <LinkedText cell={row.barcode} />
              </TableCell>
              <TableCell className="tabular-nums">
                <LinkedText cell={row.patron} />
              </TableCell>
              <TableCell className="tabular-nums">{row.mobile}</TableCell>
              <TableCell className="tabular-nums">{row.readySince}</TableCell>
              <TableCell className="tabular-nums">{row.lastDay}</TableCell>
            </TableRow>
          ))}
      </TableBody>
    </ResizableTable>
  );
}
