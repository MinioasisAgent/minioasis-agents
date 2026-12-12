import { useId, useRef, useState, type SyntheticEvent } from "react";
import { FailureAlert } from "@/components/FailureAlert";
import { PagingLine } from "@/components/PagingLine";
import { RequiredMark, SaveBlockedLine } from "@/components/FormParts";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import { AlertDescription } from "@/components/ui/alert";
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
import { rowNumber } from "@/lib/paging";
import { saveBlockedReason } from "@/lib/saveButton";
import type { Search, SearchListView } from "@/lib/searchList";
import { useSearchList } from "@/lib/useSearchList";
import type { CatalogueEntry, CatalogueList } from "./answers";
import {
  addCatalogueEntry,
  deleteCatalogueEntry,
  searchCatalogueList,
} from "./catalogueListApi";
import {
  addEntryView,
  addReloadsList,
  catalogueListMemory,
  catalogueListView,
  listWords,
  nameMayHaveBeenAddedText,
  newNameProblem,
  removeEntryQuestion,
  removeEntryView,
  removeReloadsList,
  totalText,
  type AddEntryView,
  type CatalogueListShown,
  type RemoveEntryView,
} from "./catalogueLists";

/** A row holds one line of text and a small "Remove" button: 32px, the cell's 6px above and below it, and the row's 1px line. */
const rowHeight = 32 + 2 * 6 + 1;

/** The columns of each section's table (step 2), with their normal widths (FE-009). */
const columns: TableColumn[] = [
  { key: "number", header: "#", width: 56, className: "text-right" },
  { key: "name", header: "Name", width: 280 },
  {
    key: "actions",
    header: <span className="sr-only">Actions</span>,
    width: 104,
  },
];

/** Reads one page of a list and turns the answer into what the table shows. */
const loaders: Record<
  CatalogueList,
  (
    search: Search,
    signal: AbortSignal,
  ) => Promise<SearchListView<CatalogueListShown>>
> = {
  publishers: async (search, signal) =>
    catalogueListView(
      search,
      await searchCatalogueList("publishers", search, signal),
    ),
  sources: async (search, signal) =>
    catalogueListView(
      search,
      await searchCatalogueList("sources", search, signal),
    ),
};

/**
 * One section of the page "Catalogue lists" (brief 026, part 2, steps 2 to
 * 4): the search field "Name", the field and button that add an entry, and
 * the table of the entries that match, one page at a time (FE-008).
 */
export function CatalogueListSection({
  list,
  entry,
}: {
  list: CatalogueList;
  /** The history entry, so that Back shows the same search again. */
  entry: string;
}) {
  const words = listWords[list];
  const headingId = useId();
  const searchId = useId();
  const searchMessageId = `${searchId}-message`;
  const { text, setText, setPage, tryAgain, state, listArea } = useSearchList({
    entry,
    memory: catalogueListMemory[list],
    rowHeight,
    load: loaders[list],
  });
  // The entry that staff chose to remove, while the question shows.
  const [toRemove, setToRemove] = useState<CatalogueEntry | undefined>();
  const [removal, setRemoval] = useState<RemoveEntryView>({ kind: "none" });
  const [removing, setRemoving] = useState(false);
  // Set at once, so that one press is one request (FE-007).
  const removingNow = useRef(false);

  const { view, loading } = state;
  const shown = view.kind === "list" ? view.list : undefined;

  async function remove(target: CatalogueEntry) {
    if (removingNow.current) {
      return;
    }
    removingNow.current = true;
    setRemoving(true);
    setRemoval({ kind: "none" });
    const outcome = await deleteCatalogueEntry(list, target.id);
    removingNow.current = false;
    setRemoving(false);
    const next = removeEntryView(outcome);
    setRemoval(next);
    if (removeReloadsList(next)) {
      tryAgain();
    }
  }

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
  } else {
    // Before the first page arrives, the table shows its headings and no row.
    content = (
      <div className="flex flex-col gap-3">
        <EntriesTable
          list={list}
          shown={shown}
          busy={view.kind === "waiting" || loading}
          onRemove={(target) => {
            if (!removingNow.current) {
              setToRemove(target);
            }
          }}
        />
        {shown !== undefined && (
          <PagingLine
            list={{ ...shown, rowCount: shown.rows.length }}
            onPage={setPage}
          />
        )}
      </div>
    );
  }

  return (
    <section
      aria-labelledby={headingId}
      className="flex min-w-0 flex-1 flex-col gap-4"
    >
      <h2 id={headingId} className="text-section-title">
        {words.heading}
      </h2>

      <div role="search" className="flex flex-col gap-1.5">
        <Label htmlFor={searchId}>Name</Label>
        <div className="flex flex-wrap items-center gap-x-4 gap-y-1">
          <Input
            id={searchId}
            className="w-64"
            type="text"
            autoComplete="off"
            value={text}
            onChange={(event) => {
              setText(event.target.value);
            }}
            aria-invalid={view.kind === "invalid" || undefined}
            aria-describedby={
              view.kind === "invalid" ? searchMessageId : undefined
            }
          />
          {shown !== undefined && (
            <p className="text-body font-medium tabular-nums">
              {totalText(list, shown.total)}
            </p>
          )}
        </div>
        {view.kind === "invalid" && (
          <p id={searchMessageId} className="text-small text-destructive">
            <span className="font-medium">{view.failure.title}</span>
            {view.failure.detail !== undefined && ` ${view.failure.detail}`}
          </p>
        )}
      </div>

      <AddEntryForm list={list} onAdded={tryAgain} />

      {removing && (
        <p role="status" className="text-muted-foreground">
          Removing…
        </p>
      )}
      {removal.kind === "failed" && <FailureAlert failure={removal.failure} />}

      <div ref={listArea}>{content}</div>

      <Dialog
        open={toRemove !== undefined}
        onOpenChange={(isOpen) => {
          if (!isOpen) {
            setToRemove(undefined);
          }
        }}
      >
        <DialogContent>
          <DialogHeader>
            <DialogTitle>
              {removeEntryQuestion(toRemove?.name ?? "")}
            </DialogTitle>
          </DialogHeader>
          <DialogFooter>
            <DialogClose render={<Button variant="outline" />}>
              Cancel
            </DialogClose>
            <Button
              variant="destructive"
              onClick={() => {
                const target = toRemove;
                setToRemove(undefined);
                if (target !== undefined) {
                  void remove(target);
                }
              }}
            >
              Remove
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </section>
  );
}

/**
 * The field and the button "Add" (step 3). "Add" is enabled when the name has
 * 1 to 255 characters (FE-007). After an add, the field empties and keeps
 * the focus. The list's answer to a name it refuses shows under the field.
 */
function AddEntryForm({
  list,
  onAdded,
}: {
  list: CatalogueList;
  /** Called when the table reloads: after an add, and after a server failure or no usable answer. */
  onAdded: () => void;
}) {
  const formId = useId();
  const fieldId = `${formId}-name`;
  const messageId = `${fieldId}-message`;
  const blockedLineId = `${formId}-blocked`;
  const [name, setName] = useState("");
  // Whether staff changed the field since it was last emptied (FE-007).
  const [changed, setChanged] = useState(false);
  const [view, setView] = useState<AddEntryView>({ kind: "none" });
  const [sending, setSending] = useState(false);
  const field = useRef<HTMLInputElement>(null);
  // Set at once, so that one press is one request (FE-007).
  const sendingNow = useRef(false);

  const problem = newNameProblem(name);
  const blockedReason = saveBlockedReason(
    { kind: "add" },
    problem === undefined ? {} : { name: problem },
  );
  let message: string | undefined;
  if (changed && problem !== undefined) {
    message = problem;
  } else if (view.kind === "name-refused") {
    message = view.text;
  }

  async function submit(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    // The button is disabled while the name is not valid, and then Enter in
    // the field adds nothing either.
    if (sendingNow.current || blockedReason !== undefined) {
      return;
    }
    sendingNow.current = true;
    setSending(true);
    setView({ kind: "none" });
    const outcome = await addCatalogueEntry(list, name);
    sendingNow.current = false;
    setSending(false);

    const next = addEntryView(outcome);
    setView(next);
    if (next.kind === "added") {
      setName("");
      setChanged(false);
    }
    field.current?.focus();
    if (addReloadsList(next)) {
      onAdded();
    }
  }

  return (
    <div className="flex flex-col gap-2">
      <form
        noValidate
        aria-label={`Add to ${listWords[list].heading}`}
        onSubmit={(event) => void submit(event)}
        className="flex flex-col gap-1.5"
      >
        <Label htmlFor={fieldId}>
          {listWords[list].newLabel}
          <RequiredMark />
        </Label>
        <div className="flex flex-wrap items-center gap-x-3 gap-y-1">
          <Input
            ref={field}
            id={fieldId}
            className="w-64"
            type="text"
            autoComplete="off"
            value={name}
            // While a request runs, the field keeps what was sent.
            readOnly={sending}
            onChange={(event) => {
              if (!sendingNow.current) {
                setName(event.target.value);
                setChanged(true);
                if (view.kind === "name-refused") {
                  setView({ kind: "none" });
                }
              }
            }}
            aria-required
            aria-invalid={message !== undefined || undefined}
            aria-describedby={message === undefined ? undefined : messageId}
          />
          <Button
            type="submit"
            disabled={blockedReason !== undefined}
            aria-describedby={
              blockedReason === undefined ? undefined : blockedLineId
            }
          >
            Add
          </Button>
          {sending ? (
            <p role="status" className="text-small text-muted-foreground">
              Adding…
            </p>
          ) : (
            <SaveBlockedLine id={blockedLineId} reason={blockedReason} />
          )}
        </div>
        {message !== undefined && (
          <p id={messageId} className="text-small text-destructive">
            {message}
          </p>
        )}
      </form>
      {view.kind === "refused" && <FailureAlert failure={view.failure} />}
      {view.kind === "unknown" && (
        <FailureAlert failure={view.failure}>
          <AlertDescription>{nameMayHaveBeenAddedText}</AlertDescription>
        </FailureAlert>
      )}
    </div>
  );
}

/** One page of entries (step 2), with "Remove" on each row (step 4). */
function EntriesTable({
  list,
  shown,
  busy,
  onRemove,
}: {
  list: CatalogueList;
  shown: CatalogueListShown | undefined;
  busy: boolean;
  onRemove: (entry: CatalogueEntry) => void;
}) {
  return (
    <ResizableTable
      storageKey={list}
      columns={columns}
      aria-busy={busy || undefined}
    >
      <TableBody>
        {shown?.rows.map((row, index) => (
          <TableRow key={row.id}>
            <TableCell className="text-right text-muted-foreground tabular-nums">
              {rowNumber(shown, index)}
            </TableCell>
            <TableCell>{row.name}</TableCell>
            <TableCell className="text-right">
              <Button
                variant="outline"
                size="sm"
                aria-label={`Remove ${row.name}`}
                onClick={() => {
                  onRemove(row);
                }}
              >
                Remove
              </Button>
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </ResizableTable>
  );
}
