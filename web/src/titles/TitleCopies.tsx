import { useId, useRef, useState, type SyntheticEvent } from "react";
import { CircleCheckIcon } from "lucide-react";
import type { Failure } from "@/api/failure";
import { FailureAlert } from "@/components/FailureAlert";
import { LoadFailure } from "@/components/LoadFailure";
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
import { CatalogueBox } from "@/catalogueLists/CatalogueBox";
import { RequiredMark, SaveBlockedLine } from "@/components/FormParts";
import { saveBlockedReason, shownProblems } from "@/lib/saveButton";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import { TableBody } from "@/components/ui/table";
import type { ListValue } from "@/catalogueLists/answers";
import type { Copy } from "./answers";
import { CopyListRow } from "./CopyListRow";
import {
  copyMayHaveBeenRemovedText,
  copyRemovalView,
  copyRemovedText,
  removalReloadsCopies,
  removeCopyQuestion,
  type CopyRemovalView,
} from "./editTitle";
import {
  lostChangeMayNotHaveBeenSavedText,
  lostChangeView,
  markLostQuestion,
  type LostChangeView,
} from "./lostCopy";
import {
  addCopy,
  deleteCopy,
  markCopyFound,
  markCopyLost,
  markCopyRepaired,
} from "./titleApi";
import {
  addCopyView,
  copyCell,
  copyMayHaveBeenAddedText,
  reloadsCopies,
  type AddCopyView,
} from "./titlePage";
import {
  copyFieldOfFailure,
  copyProblems,
  newCopyRequest,
  type CopyRowPart,
} from "./titleForm";

export const noCopiesText = "No copies yet.";

/** The changes of a copy's status that the buttons of its row send. */
type StatusChange = "mark-lost" | "found" | "repaired";

const statusChangeCalls = {
  "mark-lost": markCopyLost,
  found: markCopyFound,
  repaired: markCopyRepaired,
} satisfies Record<StatusChange, unknown>;

/** The line under the list while a change waits for its answer. */
const statusChangeLines: Record<StatusChange, string> = {
  "mark-lost": "Marking the copy as lost…",
  found: "Marking the copy as found…",
  repaired: "Marking the copy as repaired…",
};

/**
 * The columns of the title's copies, each as wide as its content (FE-009).
 */
const copyColumns: TableColumn[] = [
  { key: "number", header: "#" },
  { key: "barcode", header: "Barcode" },
  { key: "shelfMark", header: "Shelf mark" },
  { key: "source", header: "Source" },
  // Brief 031, part 2, step 1.
  { key: "price", header: "Price", className: "text-right" },
  // Brief 027, part 2, step 1.
  { key: "status", header: "Status" },
  {
    key: "checkouts",
    header: "Checkouts",
    className: "text-right",
  },
  { key: "lastCheckout", header: "Last checkout" },
  // Brief 034, part 2, step 6.
  { key: "dateAdded", header: "Added" },
  { key: "lastModified", header: "Last modified" },
  {
    key: "actions",
    header: <span className="sr-only">Actions</span>,
  },
];

/**
 * The section "Copies" of the title's page: the form "Add a copy" and, below
 * it, the list of copies (brief 013, part 2, step 10, and brief 019, part 2,
 * step 11). Each row has "Edit"
 * and "Remove" (brief 014, part 2, steps 4 and 5), "Mark lost" or "Found"
 * (brief 031, part 2, steps 2 to 4), and "Repaired" (brief 044, part 2,
 * step 8). `copies` is `undefined` until the title
 * has loaded.
 */
export function TitleCopies({
  titleId,
  copies,
  busy,
  reloadFailure,
  onCopiesChanged,
}: {
  titleId: string;
  copies: Copy[] | undefined;
  busy: boolean;
  reloadFailure: Failure | undefined;
  onCopiesChanged: () => void;
}) {
  const headingId = useId();
  // The copy that staff chose to remove, while the question shows.
  const [toRemove, setToRemove] = useState<Copy | undefined>();
  const [removal, setRemoval] = useState<CopyRemovalView>({ kind: "none" });
  const [removing, setRemoving] = useState(false);
  // Set at once, so that one press is one request (FE-007).
  const removingNow = useRef(false);
  // The copy that staff chose to mark lost, while the question shows.
  const [toMarkLost, setToMarkLost] = useState<Copy | undefined>();
  const [lostChange, setLostChange] = useState<LostChangeView>({
    kind: "none",
  });
  // What is being sent, while "Mark lost", "Found", or "Repaired" waits for
  // its answer.
  const [changingLost, setChangingLost] = useState<StatusChange | undefined>();
  // Set at once, so that one press is one request (FE-007).
  const changingLostNow = useRef(false);

  /**
   * Marks the copy lost, found (brief 031, part 2, steps 2 to 4), or
   * repaired (brief 044, part 2, step 8). After every answer the list
   * reloads, so that it shows the copy as Koha holds it.
   */
  async function changeLost(copy: Copy, change: StatusChange) {
    if (changingLostNow.current) {
      return;
    }
    changingLostNow.current = true;
    setChangingLost(change);
    setLostChange({ kind: "none" });
    const outcome = await statusChangeCalls[change](titleId, copy.id);
    changingLostNow.current = false;
    setChangingLost(undefined);
    setLostChange(lostChangeView(outcome));
    onCopiesChanged();
  }

  async function remove(copy: Copy) {
    if (removingNow.current) {
      return;
    }
    removingNow.current = true;
    setRemoving(true);
    setRemoval({ kind: "none" });
    const outcome = await deleteCopy(titleId, copy.id);
    removingNow.current = false;
    setRemoving(false);
    const next = copyRemovalView(outcome);
    setRemoval(next);
    if (removalReloadsCopies(next)) {
      onCopiesChanged();
    }
  }

  let list;
  if (reloadFailure !== undefined) {
    list = <LoadFailure failure={reloadFailure} onTryAgain={onCopiesChanged} />;
  } else if (copies !== undefined && copies.length === 0) {
    list = <p className="text-body">{noCopiesText}</p>;
  } else {
    // Before the title arrives, the table shows its headings and no row.
    list = (
      <ResizableTable
        storageKey="titleCopies"
        columns={copyColumns}
        aria-busy={busy || undefined}
      >
        <TableBody>
          {(copies ?? []).map((copy, index) => (
            <CopyListRow
              key={copy.id}
              number={index + 1}
              titleId={titleId}
              copy={copy}
              onSaved={onCopiesChanged}
              onRemove={() => {
                if (!removingNow.current) {
                  setToRemove(copy);
                }
              }}
              onMarkLost={() => {
                if (!changingLostNow.current) {
                  setToMarkLost(copy);
                }
              }}
              onFound={() => void changeLost(copy, "found")}
              onRepaired={() => void changeLost(copy, "repaired")}
            />
          ))}
        </TableBody>
      </ResizableTable>
    );
  }

  return (
    <section aria-labelledby={headingId} className="flex flex-col gap-4">
      <h2 id={headingId} className="text-section-title">
        Copies
      </h2>
      {/* Above the list, so that its result never moves down as the list
          grows (brief 019, part 2, step 11). */}
      <AddCopyForm titleId={titleId} onCopiesChanged={onCopiesChanged} />
      {removing && (
        <p role="status" className="text-muted-foreground">
          Removing the copy…
        </p>
      )}
      <CopyRemovalPanel view={removal} />
      {list}
      {/* Under the list (brief 031, part 2, step 4). */}
      {changingLost !== undefined && (
        <p role="status" className="text-muted-foreground">
          {statusChangeLines[changingLost]}
        </p>
      )}
      <LostChangePanel view={lostChange} />
      <Dialog
        open={toRemove !== undefined}
        onOpenChange={(open) => {
          if (!open) {
            setToRemove(undefined);
          }
        }}
      >
        <DialogContent>
          <DialogHeader>
            <DialogTitle>
              {removeCopyQuestion(copyCell(toRemove?.barcode ?? null))}
            </DialogTitle>
          </DialogHeader>
          <DialogFooter>
            <DialogClose render={<Button variant="outline" />}>
              Cancel
            </DialogClose>
            <Button
              variant="destructive"
              onClick={() => {
                const copy = toRemove;
                setToRemove(undefined);
                if (copy !== undefined) {
                  void remove(copy);
                }
              }}
            >
              Remove
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
      <Dialog
        open={toMarkLost !== undefined}
        onOpenChange={(open) => {
          if (!open) {
            setToMarkLost(undefined);
          }
        }}
      >
        <DialogContent>
          <DialogHeader>
            <DialogTitle>
              {markLostQuestion(copyCell(toMarkLost?.barcode ?? null))}
            </DialogTitle>
          </DialogHeader>
          <DialogFooter>
            <DialogClose render={<Button variant="outline" />}>
              Cancel
            </DialogClose>
            <Button
              onClick={() => {
                const copy = toMarkLost;
                setToMarkLost(undefined);
                if (copy !== undefined) {
                  void changeLost(copy, "mark-lost");
                }
              }}
            >
              Mark lost
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </section>
  );
}

/** What the last removal of a copy left above the list (brief 014, part 2, step 5). */
export function CopyRemovalPanel({ view }: { view: CopyRemovalView }) {
  switch (view.kind) {
    case "none":
      return null;
    case "removed":
      return (
        <Alert role="status" variant="success" className="max-w-2xl">
          <CircleCheckIcon aria-hidden="true" />
          <AlertTitle>{copyRemovedText}</AlertTitle>
        </Alert>
      );
    case "refused":
      return <FailureAlert failure={view.failure} />;
    case "unknown":
      return (
        <FailureAlert failure={view.failure}>
          <AlertDescription>{copyMayHaveBeenRemovedText}</AlertDescription>
        </FailureAlert>
      );
  }
}

/** What the last "Mark lost", "Found" (brief 031, part 2, step 4), or "Repaired" (brief 044, part 2, step 8) left under the list. */
export function LostChangePanel({ view }: { view: LostChangeView }) {
  switch (view.kind) {
    case "none":
      return null;
    case "refused":
      return <FailureAlert failure={view.failure} />;
    case "unknown":
      return (
        <FailureAlert failure={view.failure}>
          <AlertDescription>
            {lostChangeMayNotHaveBeenSavedText}
          </AlertDescription>
        </FailureAlert>
      );
  }
}

type CopyField = "barcode" | "shelfMark" | "price";

/**
 * The form "Add a copy" (brief 013, part 2, step 10), with the Source box of
 * brief 026, part 2, step 8, which can add a source (brief 032, part 2,
 * step 4), and the Price field of brief 031, part 2,
 * step 1. After a copy is added, Barcode and Shelf mark empty, and the form
 * keeps the chosen source and the price, so that staff can scan the next copy
 * of the same purchase at once.
 */
function AddCopyForm({
  titleId,
  onCopiesChanged,
}: {
  titleId: string;
  onCopiesChanged: () => void;
}) {
  const headingId = useId();
  const formId = useId();
  const [values, setValues] = useState<{
    barcode: string;
    shelfMark: string;
    source: ListValue | null;
    price: string;
  }>({ barcode: "", shelfMark: "", source: null, price: "" });
  // The fields that staff have changed, which show their messages (FE-007).
  const [changedByStaff, setChangedByStaff] = useState<ReadonlySet<CopyField>>(
    () => new Set(),
  );
  const [view, setView] = useState<AddCopyView>({ kind: "none" });
  const [sending, setSending] = useState(false);
  const controls = useRef<
    Partial<Record<CopyRowPart, HTMLInputElement | null>>
  >({});
  // Set at once, so that one press is one request (FE-007).
  const sendingNow = useRef(false);

  const allProblems = copyProblems(
    values.barcode,
    values.shelfMark,
    values.price,
  );
  const blockedReason = saveBlockedReason({ kind: "add" }, allProblems);
  const problems = shownProblems(allProblems, changedByStaff, { kind: "add" });
  const blockedLineId = `${formId}-blocked`;
  const invalidField =
    view.kind === "refused" ? copyFieldOfFailure(view.failure) : undefined;

  async function submit(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    // The button is disabled while the form cannot save, and then Enter in
    // a field does not submit the form either.
    if (sendingNow.current || blockedReason !== undefined) {
      return;
    }

    sendingNow.current = true;
    setSending(true);
    setView({ kind: "none" });
    const outcome = await addCopy(
      titleId,
      newCopyRequest(
        values.barcode,
        values.shelfMark,
        values.source,
        values.price,
      ),
    );
    sendingNow.current = false;
    setSending(false);

    const next = addCopyView(outcome);
    setView(next);
    if (next.kind === "added") {
      // Barcode and Shelf mark empty, the source and the price stay, and
      // Barcode keeps the focus for the next copy.
      setValues((current) => ({
        barcode: "",
        shelfMark: "",
        source: current.source,
        price: current.price,
      }));
      setChangedByStaff(new Set());
      controls.current.barcode?.focus();
    } else {
      const field =
        next.kind === "refused" ? copyFieldOfFailure(next.failure) : undefined;
      controls.current[field ?? "barcode"]?.focus();
    }
    if (reloadsCopies(next)) {
      onCopiesChanged();
    }
  }

  const field = (name: CopyField, label: string) => {
    const id = `${formId}-${name}`;
    const messageId = `${id}-message`;
    const problem = problems[name];
    return (
      <div className="flex flex-col gap-1.5">
        <Label htmlFor={id}>
          {label}
          {name === "barcode" && <RequiredMark />}
        </Label>
        <Input
          ref={(element) => {
            controls.current[name] = element;
          }}
          id={id}
          type="text"
          autoComplete="off"
          inputMode={name === "price" ? "decimal" : undefined}
          value={values[name]}
          // While a request runs, the field keeps what was sent.
          readOnly={sending}
          onChange={(event) => {
            const value = event.target.value;
            if (!sendingNow.current) {
              setValues((current) => ({ ...current, [name]: value }));
              setChangedByStaff((current) => new Set([...current, name]));
            }
          }}
          aria-required={name === "barcode" || undefined}
          aria-invalid={
            problem !== undefined || name === invalidField || undefined
          }
          aria-describedby={problem === undefined ? undefined : messageId}
        />
        {problem !== undefined && (
          <p id={messageId} className="text-small text-destructive">
            {problem}
          </p>
        )}
      </div>
    );
  };

  return (
    <div className="flex flex-col gap-3">
      <h3 id={headingId} className="text-label">
        Add a copy
      </h3>
      {/* A barcode field keeps 320px (brief 015, part 2, step 2). */}
      <form
        noValidate
        aria-labelledby={headingId}
        onSubmit={(event) => void submit(event)}
        className="grid grid-cols-[320px_minmax(190px,1fr)_minmax(190px,1fr)_minmax(120px,160px)_auto_auto] items-start gap-x-3 gap-y-1.5"
      >
        {field("barcode", "Barcode")}
        {field("shelfMark", "Shelf mark")}
        <div className="flex flex-col gap-1.5">
          <Label htmlFor={`${formId}-source`}>Source</Label>
          <CatalogueBox
            list="sources"
            value={values.source}
            readOnly={sending}
            onChange={(source) => {
              if (!sendingNow.current) {
                setValues((current) => ({ ...current, source }));
              }
            }}
            input={{
              id: `${formId}-source`,
              ref: (element) => {
                controls.current.source = element;
              },
              "aria-invalid": invalidField === "source" || undefined,
            }}
          />
        </div>
        {field("price", "Price")}
        {/* The label's height, so that the button lines up with the fields. */}
        <Button
          type="submit"
          className="mt-[1.625rem]"
          disabled={blockedReason !== undefined}
          aria-describedby={
            blockedReason === undefined ? undefined : blockedLineId
          }
        >
          Add copy
        </Button>
        <div className="mt-[1.625rem] flex h-9 items-center">
          <SaveBlockedLine id={blockedLineId} reason={blockedReason} />
        </div>
      </form>
      {sending && (
        <p role="status" className="text-muted-foreground">
          Adding the copy…
        </p>
      )}
      {view.kind === "refused" && <FailureAlert failure={view.failure} />}
      {view.kind === "unknown" && (
        <FailureAlert failure={view.failure}>
          <AlertDescription>{copyMayHaveBeenAddedText}</AlertDescription>
        </FailureAlert>
      )}
    </div>
  );
}
