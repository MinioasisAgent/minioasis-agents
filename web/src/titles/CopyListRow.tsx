import { useEffect, useRef, useState, type KeyboardEvent } from "react";
import { FailureAlert } from "@/components/FailureAlert";
import { AlertDescription } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { TableCell, TableRow } from "@/components/ui/table";
import type { Copy } from "./answers";
import {
  copyChangeMayNotHaveBeenSavedText,
  copyEditProblems,
  copyEditView,
  type CopyEditView,
} from "./editTitle";
import { updateCopy } from "./titleApi";
import { copyCell } from "./titlePage";
import { copyFieldOfFailure, newCopyRequest } from "./titleForm";

type CopyField = "barcode" | "shelfMark";

/**
 * What Enter does in a copy's edit (brief 014, part 2, step 4). A barcode
 * scanner sends Enter after each scan, so Enter in Barcode moves the focus to
 * Shelf mark and saves nothing: staff may still have the shelf mark to
 * correct. Enter in Shelf mark, where staff type, saves the copy.
 */
export function copyEditEnter(field: CopyField): "move-to-shelf-mark" | "save" {
  return field === "barcode" ? "move-to-shelf-mark" : "save";
}

/**
 * One row of the list "Copies" (brief 013, part 2, step 10), with "Edit" and
 * "Remove" (brief 014, part 2, steps 4 and 5). "Edit" turns the row into
 * Barcode and Shelf mark fields with "Save" and "Cancel". A failure is shown
 * under the row, which keeps what staff typed. Each row keeps its own edit,
 * so a reload of the list leaves the edits of other rows as they are.
 */
export function CopyListRow({
  titleId,
  copy,
  onSaved,
  onRemove,
}: {
  titleId: string;
  copy: Copy;
  /** Called after a save, so that the list reloads. */
  onSaved: () => void;
  /** Called when staff choose "Remove", so that the section asks first. */
  onRemove: () => void;
}) {
  const [editing, setEditing] = useState(false);
  const [values, setValues] = useState({ barcode: "", shelfMark: "" });
  // Whether staff have pressed "Save": from then on, the fields are checked
  // on every change (FE-007).
  const [pressed, setPressed] = useState(false);
  const [view, setView] = useState<CopyEditView>({ kind: "none" });
  const [sending, setSending] = useState(false);
  const controls = useRef<Partial<Record<CopyField, HTMLInputElement | null>>>(
    {},
  );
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
    setValues({
      barcode: copy.barcode ?? "",
      shelfMark: copy.shelfMark ?? "",
    });
    setPressed(false);
    setView({ kind: "none" });
    setEditing(true);
  }

  function cancel() {
    if (sendingNow.current) {
      return;
    }
    setEditing(false);
    setPressed(false);
    setView({ kind: "none" });
  }

  async function save() {
    if (sendingNow.current) {
      return;
    }
    setPressed(true);
    const found = copyEditProblems(values.barcode, values.shelfMark);
    const first = (["barcode", "shelfMark"] as const).find(
      (field) => found[field] !== undefined,
    );
    if (first !== undefined) {
      controls.current[first]?.focus();
      return;
    }

    sendingNow.current = true;
    setSending(true);
    setView({ kind: "none" });
    const outcome = await updateCopy(
      titleId,
      copy.id,
      newCopyRequest(values.barcode, values.shelfMark),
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
      setPressed(false);
      onSaved();
      return;
    }
    const field =
      next.kind === "refused" ? copyFieldOfFailure(next.failure) : undefined;
    controls.current[field ?? "barcode"]?.focus();
  }

  if (!editing) {
    return (
      <TableRow>
        <TableCell>{copyCell(copy.barcode)}</TableCell>
        <TableCell className="whitespace-normal">
          {copyCell(copy.shelfMark)}
        </TableCell>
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

  const problems = pressed
    ? copyEditProblems(values.barcode, values.shelfMark)
    : {};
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
          value={values[name]}
          // While a request runs, the field keeps what was sent.
          readOnly={sending}
          onChange={(event) => {
            const value = event.target.value;
            if (!sendingNow.current) {
              setValues((current) => ({ ...current, [name]: value }));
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
        <TableCell className="align-top">
          {field("barcode", "Barcode")}
        </TableCell>
        <TableCell className="align-top">
          {field("shelfMark", "Shelf mark")}
        </TableCell>
        <TableCell className="text-right align-top">
          <div className="inline-flex gap-2">
            <Button size="sm" onClick={() => void save()}>
              {sending ? "Saving…" : "Save"}
            </Button>
            <Button variant="outline" size="sm" onClick={cancel}>
              Cancel
            </Button>
          </div>
        </TableCell>
      </TableRow>
      {(view.kind === "refused" || view.kind === "unknown") && (
        <TableRow>
          <TableCell colSpan={3} className="whitespace-normal">
            <CopyEditFailure view={view} />
          </TableCell>
        </TableRow>
      )}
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
