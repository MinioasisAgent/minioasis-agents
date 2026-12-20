import { useEffect, useRef, useState, type KeyboardEvent } from "react";
import { FailureAlert } from "@/components/FailureAlert";
import { AlertDescription } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { TableCell, TableRow } from "@/components/ui/table";
import { CatalogueBox } from "@/catalogueLists/CatalogueBox";
import { SaveBlockedLine } from "@/components/FormParts";
import { dateTimeText } from "@/lib/dateTime";
import { formatCount } from "@/lib/paging";
import { cn } from "@/lib/utils";
import {
  changedFields,
  saveBlockedReason,
  shownProblems,
  type FormKind,
} from "@/lib/saveButton";
import type { ListValue } from "@/catalogueLists/answers";
import { dash } from "@/patrons/display";
import type { Copy } from "./answers";
import {
  copyChangeMayNotHaveBeenSavedText,
  copyEditProblems,
  copyEditView,
  type CopyEditView,
} from "./editTitle";
import { hasRepairedButton, lostButtonOf } from "./lostCopy";
import { updateCopy } from "./titleApi";
import { copyCell, priceCell, priceFieldValue, sourceCell } from "./titlePage";
import { copyStatusText, lastCheckoutText } from "./usage";
import {
  copyFieldOfFailure,
  newCopyRequest,
  type CopyRowPart,
} from "./titleForm";

type CopyField = "barcode" | "shelfMark" | "price";

/** What staff typed and chose in a copy's edit row. */
interface CopyEditValues {
  barcode: string;
  shelfMark: string;
  source: ListValue | null;
  price: string;
}

const noCopyValues: CopyEditValues = {
  barcode: "",
  shelfMark: "",
  source: null,
  price: "",
};

/** The fields of a copy's edit row as values that `changedFields` can compare: the source by its id. */
function comparableCopyValues(
  values: CopyEditValues,
): Record<CopyRowPart, string> {
  return { ...values, source: values.source?.id ?? "" };
}

const copyFields: readonly CopyRowPart[] = [
  "barcode",
  "shelfMark",
  "source",
  "price",
];

/**
 * What Enter does in a copy's edit (brief 014, part 2, step 4). A barcode
 * scanner sends Enter after each scan, so Enter in Barcode moves the focus to
 * Shelf mark and saves nothing: staff may still have the shelf mark to
 * correct. Enter in Shelf mark or Price, where staff type, saves the copy.
 */
export function copyEditEnter(field: CopyField): "move-to-shelf-mark" | "save" {
  return field === "barcode" ? "move-to-shelf-mark" : "save";
}

/**
 * One row of the list "Copies" (brief 013, part 2, step 10), with "Edit" and
 * "Remove" (brief 014, part 2, steps 4 and 5), "Mark lost" or "Found"
 * (brief 031, part 2, steps 2 and 3), and "Repaired" (brief 044, part 2,
 * step 8). "Edit" turns the row into
 * Barcode and Shelf mark fields, the Source box (brief 026, part 2,
 * step 8), and the Price field (brief 031, part 2, step 1) with "Save" and
 * "Cancel", which follow FE-007
 * as an edit form (brief 015, part 2, step 6). A failure is shown
 * under the row, which keeps what staff typed. Each row keeps its own edit,
 * so a reload of the list leaves the edits of other rows as they are.
 */
export function CopyListRow({
  number,
  titleId,
  copy,
  onSaved,
  onRemove,
  onMarkLost,
  onFound,
  onRepaired,
}: {
  /** The row's number in the list, shown under "#" (brief 019, part 2, step 11). */
  number: number;
  titleId: string;
  copy: Copy;
  /** Called after a save, so that the list reloads. */
  onSaved: () => void;
  /** Called when staff choose "Remove", so that the section asks first. */
  onRemove: () => void;
  /** Called when staff choose "Mark lost", so that the section asks first. */
  onMarkLost: () => void;
  /** Called when staff choose "Found", which asks nothing (brief 031, decision 3). */
  onFound: () => void;
  /** Called when staff choose "Repaired", which asks nothing (brief 044, decision 7). */
  onRepaired: () => void;
}) {
  const [editing, setEditing] = useState(false);
  // The copy's values when the edit started, and what staff typed since.
  const [saved, setSaved] = useState<CopyEditValues>(noCopyValues);
  const [values, setValues] = useState(saved);
  // The fields that staff have changed, which show their messages (FE-007).
  const [changedByStaff, setChangedByStaff] = useState<ReadonlySet<CopyField>>(
    () => new Set(),
  );
  const [view, setView] = useState<CopyEditView>({ kind: "none" });
  const [sending, setSending] = useState(false);
  const controls = useRef<
    Partial<Record<CopyRowPart, HTMLInputElement | null>>
  >({});
  // Set at once, so that one press is one request (FE-007).
  const sendingNow = useRef(false);
  const mounted = useRef(false);

  useEffect(() => {
    mounted.current = true;
    return () => {
      mounted.current = false;
    };
  }, []);

  useEffect(() => {
    if (editing) {
      controls.current.barcode?.focus();
    }
  }, [editing]);

  function startEdit() {
    const start: CopyEditValues = {
      barcode: copy.barcode ?? "",
      shelfMark: copy.shelfMark ?? "",
      source: copy.source,
      price: priceFieldValue(copy.price),
    };
    setSaved(start);
    setValues(start);
    setChangedByStaff(new Set());
    setView({ kind: "none" });
    setEditing(true);
  }

  function cancel() {
    if (sendingNow.current) {
      return;
    }
    setEditing(false);
    setView({ kind: "none" });
  }

  const allProblems = copyEditProblems(
    values.barcode,
    values.shelfMark,
    values.price,
  );
  const changed = changedFields(
    copyFields,
    comparableCopyValues(values),
    comparableCopyValues(saved),
  );
  const formKind: FormKind = { kind: "edit", changed: changed.size > 0 };
  const blockedReason = saveBlockedReason(formKind, allProblems);

  async function save() {
    // Save is disabled while the row cannot save, and then Enter in Shelf
    // mark saves nothing either.
    if (sendingNow.current || blockedReason !== undefined) {
      return;
    }

    sendingNow.current = true;
    setSending(true);
    setView({ kind: "none" });
    const outcome = await updateCopy(
      titleId,
      copy.id,
      newCopyRequest(
        values.barcode,
        values.shelfMark,
        values.source,
        values.price,
      ),
    );
    sendingNow.current = false;
    if (!mounted.current) {
      return;
    }
    setSending(false);

    const next = copyEditView(outcome);
    setView(next);
    if (next.kind === "saved") {
      setEditing(false);
      onSaved();
      return;
    }
    const field =
      next.kind === "refused" ? copyFieldOfFailure(next.failure) : undefined;
    controls.current[field ?? "barcode"]?.focus();
  }

  if (!editing) {
    const lostButton = lostButtonOf(copy.status);
    return (
      <TableRow>
        <TableCell>{number}</TableCell>
        <TableCell>{copyCell(copy.barcode)}</TableCell>
        <TableCell>{copyCell(copy.shelfMark)}</TableCell>
        <TableCell>{sourceCell(copy.source)}</TableCell>
        <TableCell className="text-right tabular-nums">
          {priceCell(copy.price)}
        </TableCell>
        <CopyUsageCells copy={copy} />
        <TableCell className="text-right">
          <div className="inline-flex gap-2">
            <Button
              variant="outline"
              size="sm"
              aria-label={`Edit copy ${copyCell(copy.barcode)}`}
              onClick={startEdit}
            >
              Edit
            </Button>
            {lostButton === "mark-lost" && (
              <Button
                variant="outline"
                size="sm"
                aria-label={`Mark lost: copy ${copyCell(copy.barcode)}`}
                onClick={onMarkLost}
              >
                Mark lost
              </Button>
            )}
            {lostButton === "found" && (
              <Button
                variant="outline"
                size="sm"
                aria-label={`Found: copy ${copyCell(copy.barcode)}`}
                onClick={onFound}
              >
                Found
              </Button>
            )}
            {hasRepairedButton(copy.status) && (
              <Button
                variant="outline"
                size="sm"
                aria-label={`Repaired: copy ${copyCell(copy.barcode)}`}
                onClick={onRepaired}
              >
                Repaired
              </Button>
            )}
            <Button
              variant="outline"
              size="sm"
              aria-label={`Remove copy ${copyCell(copy.barcode)}`}
              onClick={onRemove}
            >
              Remove
            </Button>
          </div>
        </TableCell>
      </TableRow>
    );
  }

  const problems = shownProblems(allProblems, changedByStaff, formKind);
  const blockedLineId = `copy-${copy.id}-blocked`;
  const invalidField =
    view.kind === "refused" ? copyFieldOfFailure(view.failure) : undefined;
  const messageId = (field: CopyField) => `copy-${copy.id}-${field}-message`;

  const field = (name: CopyField, label: string) => {
    const problem = problems[name];
    return (
      <div className="flex flex-col gap-1.5">
        <Input
          ref={(element) => {
            controls.current[name] = element;
          }}
          type="text"
          autoComplete="off"
          aria-label={label}
          // A barcode field is 320px wide (brief 015, part 2, step 2), so
          // that its column fits it, and narrows with a narrowed column
          // (FE-009).
          className={
            name === "barcode"
              ? "w-80 max-w-full"
              : name === "price"
                ? "w-32 max-w-full"
                : undefined
          }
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
          onKeyDown={(event: KeyboardEvent<HTMLInputElement>) => {
            if (event.key !== "Enter") {
              return;
            }
            event.preventDefault();
            if (copyEditEnter(name) === "save") {
              void save();
            } else {
              controls.current.shelfMark?.focus();
            }
          }}
          aria-required={name === "barcode" || undefined}
          data-changed={changed.has(name) || undefined}
          aria-invalid={
            problem !== undefined || name === invalidField || undefined
          }
          aria-describedby={problem === undefined ? undefined : messageId(name)}
        />
        {problem !== undefined && (
          <p
            id={messageId(name)}
            className="text-small whitespace-normal text-destructive"
          >
            {problem}
          </p>
        )}
      </div>
    );
  };

  return (
    <>
      <TableRow>
        <TableCell className="pt-3.5 align-top">{number}</TableCell>
        <TableCell className="align-top">
          {field("barcode", "Barcode")}
        </TableCell>
        <TableCell className="align-top">
          {field("shelfMark", "Shelf mark")}
        </TableCell>
        <TableCell className="align-top">
          {/* A source that the copy holds but the list does not is shown as
              "{name} (not in the list)" (brief 032, part 2, step 7). */}
          <CatalogueBox
            list="sources"
            value={values.source}
            held={saved.source}
            readOnly={sending}
            onChange={(source) => {
              if (!sendingNow.current) {
                setValues((current) => ({ ...current, source }));
              }
            }}
            input={{
              ref: (element) => {
                controls.current.source = element;
              },
              "aria-label": "Source",
              "data-changed": changed.has("source") || undefined,
              "aria-invalid": invalidField === "source" || undefined,
            }}
          />
        </TableCell>
        <TableCell className="align-top">{field("price", "Price")}</TableCell>
        {/* Staff do not change these values, so they stay as they are. */}
        <CopyUsageCells copy={copy} className="pt-3.5 align-top" />
        <TableCell className="text-right align-top whitespace-normal">
          <div className="inline-flex gap-2">
            <Button
              size="sm"
              disabled={blockedReason !== undefined}
              aria-describedby={
                blockedReason === undefined ? undefined : blockedLineId
              }
              onClick={() => void save()}
            >
              {sending ? "Saving…" : "Save"}
            </Button>
            <Button variant="outline" size="sm" onClick={cancel}>
              Cancel
            </Button>
          </div>
          <SaveBlockedLine id={blockedLineId} reason={blockedReason} />
        </TableCell>
      </TableRow>
      {(view.kind === "refused" || view.kind === "unknown") && (
        <TableRow>
          <TableCell colSpan={11} className="whitespace-normal">
            <CopyEditFailure view={view} />
          </TableCell>
        </TableRow>
      )}
    </>
  );
}

/**
 * A copy's status, checkouts, and last checkout (brief 027, part 2, step 1),
 * and when it was added and last changed (brief 034, part 2, step 6). They
 * come from Koha and are never edited in Minioasis.
 */
function CopyUsageCells({
  copy,
  className,
}: {
  copy: Copy;
  className?: string;
}) {
  return (
    <>
      <TableCell className={className}>{copyStatusText(copy.status)}</TableCell>
      <TableCell className={cn("text-right tabular-nums", className)}>
        {formatCount(copy.checkoutCount)}
      </TableCell>
      <TableCell className={cn("tabular-nums", className)}>
        {lastCheckoutText(copy.lastCheckout)}
      </TableCell>
      <TableCell className={cn("tabular-nums", className)}>
        {copy.dateAdded ?? dash}
      </TableCell>
      <TableCell className={cn("tabular-nums", className)}>
        {dateTimeText(copy.lastModified)}
      </TableCell>
    </>
  );
}

/** The failure of a copy's save, under its row (step 4). */
export function CopyEditFailure({
  view,
}: {
  view: Extract<CopyEditView, { kind: "refused" | "unknown" }>;
}) {
  return (
    <FailureAlert failure={view.failure}>
      {view.kind === "unknown" && (
        <AlertDescription>{copyChangeMayNotHaveBeenSavedText}</AlertDescription>
      )}
    </FailureAlert>
  );
}
