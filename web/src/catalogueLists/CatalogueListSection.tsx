import { useEffect, useId, useRef, useState, type SyntheticEvent } from "react";
import type { Failure } from "@/api/failure";
import { FailureAlert } from "@/components/FailureAlert";
import { LoadFailure } from "@/components/LoadFailure";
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
  renameCatalogueEntry,
  searchCatalogueList,
} from "./catalogueListApi";
import {
  addEntryView,
  addReloadsList,
  catalogueListMemory,
  catalogueListView,
  listWords,
  nameMayHaveBeenAddedText,
  nameMayHaveBeenChangedText,
  newNameProblem,
  removeEntryQuestion,
  removeEntryView,
  removeReloadsList,
  renameBlockedReason,
  renameChanged,
  renameEntryView,
  renameReloadsList,
  totalText,
  type AddEntryView,
  type CatalogueListShown,
  type RenameEntryView,
} from "./catalogueLists";

/** A row holds one line of text and small buttons: 32px, the cell's 6px above and below it, and the row's 1px line. */
const rowHeight = 32 + 2 * 6 + 1;

/** The columns of each section's table (step 2), each as wide as its content (FE-009). */
const columns: TableColumn[] = [
  { key: "number", header: "#", className: "text-right" },
  { key: "name", header: "Name" },
  {
    key: "actions",
    header: <span className="sr-only">Actions</span>,
  },
];

/**
 * Reads one page of the list `list` and turns the answer into what the table
 * shows. The body names only the properties of the contract, so that the
 * `form` of `Search` never reaches the backend, which refuses any other
 * property.
 */
function loader(
  list: CatalogueList,
): (
  search: Search,
  signal: AbortSignal,
) => Promise<SearchListView<CatalogueListShown>> {
  return async (search, signal) => {
    const { text, page, pageSize } = search;
    return catalogueListView(
      search,
      await searchCatalogueList(list, { text, page, pageSize }, signal),
    );
  };
}

/** Each list's loader, the same on every render, as `useSearchList` needs. */
const loaders: Readonly<Record<CatalogueList, ReturnType<typeof loader>>> = {
  publishers: loader("publishers"),
  sources: loader("sources"),
  series: loader("series"),
  tags: loader("tags"),
};

/**
 * The failure that a section shows after "Rename" or "Remove", and where:
 * above the table, with the line that a rename may have happened when
 * `mayHaveChanged` is set, or under the table for an entry in use (brief
 * 033, step 3).
 */
type SectionNotice =
  | { kind: "none" }
  | { kind: "above"; failure: Failure; mayHaveChanged: boolean }
  | { kind: "below"; failure: Failure };

/**
 * The list of the chosen tab of the page "Catalogue lists" (brief 026, part
 * 2, steps 2 to 4, brief 033, part 2, and brief 035, step 4): the search
 * field "Name", the field and button that add an entry, and the table of the
 * entries that match, one page at a time (FE-008), with "Rename" and
 * "Remove" on each row.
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
  // The entry whose name is a field, while staff rename it.
  const [renaming, setRenaming] = useState<CatalogueEntry | undefined>();
  const [notice, setNotice] = useState<SectionNotice>({ kind: "none" });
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
    setNotice({ kind: "none" });
    const outcome = await deleteCatalogueEntry(list, target.id);
    removingNow.current = false;
    setRemoving(false);
    const next = removeEntryView(outcome);
    if (next.kind === "in-use") {
      setNotice({ kind: "below", failure: next.failure });
    } else if (next.kind === "failed") {
      setNotice({
        kind: "above",
        failure: next.failure,
        mayHaveChanged: false,
      });
    }
    if (removeReloadsList(next)) {
      tryAgain();
    }
  }

  /** What the section does with the answer to a rename of `target` (brief 033, step 2). */
  function renamed(target: CatalogueEntry, view: RenameEntryView) {
    if (
      view.kind === "gone" ||
      view.kind === "unknown" ||
      view.kind === "refused"
    ) {
      setNotice({
        kind: "above",
        failure: view.failure,
        mayHaveChanged: view.kind === "unknown",
      });
    }
    if (renameReloadsList(view)) {
      // Staff may have started to rename another entry meanwhile.
      setRenaming((current) =>
        current?.id === target.id ? undefined : current,
      );
      tryAgain();
    }
  }

  let content;
  if (view.kind === "failed") {
    content = <LoadFailure failure={view.failure} onTryAgain={tryAgain} />;
  } else {
    // Before the first page arrives, the table shows its headings and no row.
    content = (
      <div className="flex flex-col gap-3">
        <EntriesTable
          list={list}
          shown={shown}
          busy={view.kind === "waiting" || loading}
          renaming={renaming}
          onRename={(target) => {
            setNotice({ kind: "none" });
            setRenaming(target);
          }}
          onCancelRename={() => {
            setRenaming(undefined);
          }}
          onRenameSending={() => {
            setNotice({ kind: "none" });
          }}
          onRenamed={renamed}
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
    // The tab names the list, so the section has no heading of its own
    // (brief 035, step 4).
    <section aria-label={words.heading} className="flex min-w-0 flex-col gap-4">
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
      {notice.kind === "above" && (
        <FailureAlert failure={notice.failure}>
          {notice.mayHaveChanged && (
            <AlertDescription>{nameMayHaveBeenChangedText}</AlertDescription>
          )}
        </FailureAlert>
      )}

      <div ref={listArea}>{content}</div>

      {notice.kind === "below" && <FailureAlert failure={notice.failure} />}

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

/** One page of entries (step 2), with "Rename" and "Remove" on each row (brief 033, steps 2 and 3). */
function EntriesTable({
  list,
  shown,
  busy,
  renaming,
  onRename,
  onCancelRename,
  onRenameSending,
  onRenamed,
  onRemove,
}: {
  list: CatalogueList;
  shown: CatalogueListShown | undefined;
  busy: boolean;
  renaming: CatalogueEntry | undefined;
  onRename: (entry: CatalogueEntry) => void;
  onCancelRename: () => void;
  onRenameSending: () => void;
  onRenamed: (entry: CatalogueEntry, view: RenameEntryView) => void;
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
          <EntryRow
            key={row.id}
            list={list}
            row={row}
            number={rowNumber(shown, index)}
            editing={renaming?.id === row.id}
            onRename={onRename}
            onCancelRename={onCancelRename}
            onRenameSending={onRenameSending}
            onRenamed={onRenamed}
            onRemove={onRemove}
          />
        ))}
      </TableBody>
    </ResizableTable>
  );
}

/** One entry. While staff rename it, its name is a field with "Save" and "Cancel". */
function EntryRow({
  list,
  row,
  number,
  editing,
  onRename,
  onCancelRename,
  onRenameSending,
  onRenamed,
  onRemove,
}: {
  list: CatalogueList;
  row: CatalogueEntry;
  number: number;
  editing: boolean;
  onRename: (entry: CatalogueEntry) => void;
  onCancelRename: () => void;
  onRenameSending: () => void;
  onRenamed: (entry: CatalogueEntry, view: RenameEntryView) => void;
  onRemove: (entry: CatalogueEntry) => void;
}) {
  const renameButton = useRef<HTMLButtonElement>(null);
  const wasEditing = useRef(editing);

  // When the field closes, the focus, which was in the field, returns to
  // the row's "Rename".
  useEffect(() => {
    if (
      wasEditing.current &&
      !editing &&
      (document.activeElement === null ||
        document.activeElement === document.body)
    ) {
      renameButton.current?.focus();
    }
    wasEditing.current = editing;
  }, [editing]);

  return (
    <TableRow>
      <TableCell className="text-right align-top text-muted-foreground tabular-nums">
        {number}
      </TableCell>
      <TableCell className="align-top">
        {editing ? (
          <RenameForm
            list={list}
            entry={row}
            onCancel={onCancelRename}
            onSending={onRenameSending}
            onDone={(view) => {
              onRenamed(row, view);
            }}
          />
        ) : (
          row.name
        )}
      </TableCell>
      <TableCell className="text-right align-top">
        <div className="flex justify-end gap-2">
          <Button
            ref={renameButton}
            variant="outline"
            size="sm"
            disabled={editing}
            aria-label={`Rename ${row.name}`}
            onClick={() => {
              onRename(row);
            }}
          >
            Rename
          </Button>
          <Button
            variant="outline"
            size="sm"
            disabled={editing}
            aria-label={`Remove ${row.name}`}
            onClick={() => {
              onRemove(row);
            }}
          >
            Remove
          </Button>
        </div>
      </TableCell>
    </TableRow>
  );
}

/**
 * The field that renames an entry (brief 033, step 2). "Save" is enabled
 * when the name has 1 to 255 characters and differs from the old name
 * (FE-007), and Enter saves. A name that another entry holds shows under
 * the field, which stays open.
 */
function RenameForm({
  list,
  entry,
  onCancel,
  onSending,
  onDone,
}: {
  list: CatalogueList;
  entry: CatalogueEntry;
  onCancel: () => void;
  /** Called when a rename is sent, so that the section clears an earlier failure. */
  onSending: () => void;
  onDone: (view: RenameEntryView) => void;
}) {
  const formId = useId();
  const messageId = `${formId}-message`;
  const blockedLineId = `${formId}-blocked`;
  const [name, setName] = useState(entry.name);
  const [refusedText, setRefusedText] = useState<string | undefined>();
  const [sending, setSending] = useState(false);
  // Set at once, so that one press is one request (FE-007).
  const sendingNow = useRef(false);
  const field = useRef<HTMLInputElement>(null);

  useEffect(() => {
    field.current?.select();
  }, []);

  const changed = renameChanged(name, entry.name);
  const blockedReason = renameBlockedReason(name, entry.name);
  // An edit form shows the field's problem once the field differs from the
  // old name (FE-007).
  const problem = changed ? newNameProblem(name) : undefined;
  const message = problem ?? refusedText;

  async function submit(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    if (sendingNow.current || blockedReason !== undefined) {
      return;
    }
    sendingNow.current = true;
    setSending(true);
    setRefusedText(undefined);
    onSending();
    const outcome = await renameCatalogueEntry(list, entry.id, name);
    sendingNow.current = false;
    setSending(false);
    const view = renameEntryView(outcome);
    if (view.kind === "name-refused") {
      setRefusedText(view.text);
      field.current?.focus();
    }
    onDone(view);
  }

  return (
    <form
      noValidate
      aria-label={`Rename ${entry.name}`}
      onSubmit={(event) => void submit(event)}
      className="flex flex-col gap-1"
    >
      <div className="flex flex-wrap items-center gap-x-2 gap-y-1">
        <Input
          ref={field}
          className="h-8 w-64"
          type="text"
          autoComplete="off"
          autoFocus
          aria-label={`New name for ${entry.name}`}
          value={name}
          // While a request runs, the field keeps what was sent.
          readOnly={sending}
          onChange={(event) => {
            if (!sendingNow.current) {
              setName(event.target.value);
              setRefusedText(undefined);
            }
          }}
          data-changed={changed || undefined}
          aria-required
          aria-invalid={message !== undefined || undefined}
          aria-describedby={message === undefined ? undefined : messageId}
        />
        <Button
          type="submit"
          size="sm"
          disabled={blockedReason !== undefined}
          aria-describedby={
            blockedReason === undefined ? undefined : blockedLineId
          }
        >
          Save
        </Button>
        <Button
          type="button"
          variant="outline"
          size="sm"
          disabled={sending}
          onClick={onCancel}
        >
          Cancel
        </Button>
        {sending ? (
          <p role="status" className="text-small text-muted-foreground">
            Saving…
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
  );
}
