import {
  useEffect,
  useId,
  useRef,
  useState,
  type KeyboardEvent,
  type ReactNode,
  type Ref,
  type SyntheticEvent,
} from "react";
import { TriangleAlertIcon } from "lucide-react";
import { Link, useNavigate } from "react-router";
import { CopiesIcon } from "@/components/ColourIcons";
import { SectionHeading } from "@/components/IconHeading";
import type { Failure } from "@/api/failure";
import { LeaveGuard } from "@/components/LeaveGuard";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import { TableBody, TableCell, TableRow } from "@/components/ui/table";
import { CatalogueBox } from "@/catalogueLists/CatalogueBox";
import {
  coverUnavailableText,
  noCoverPhotoText,
  putCover,
} from "@/covers/coverApi";
import { EnlargeablePhoto } from "@/photos/EnlargeablePhoto";
import { PhotoFileInput } from "@/photos/PhotoFileInput";
import { coverPhoto } from "@/photos/preparePhoto";
import { useObjectUrl } from "@/photos/useObjectUrl";
import { usePhotoChoice, type PhotoChoice } from "@/photos/usePhotoChoice";
import { SaveBlockedLine } from "@/components/FormParts";
import { newTab } from "@/lib/links";
import { saveBlockedReason, shownProblems } from "@/lib/saveButton";
import { SaveFailure } from "@/patrons/PatronForm";
import type { Language, MaterialType } from "./answers";
import {
  changeRow,
  copyCount,
  everyRowSelected,
  isSelectable,
  newRowSource,
  removeSelectedLabel,
  removeSelectedRows,
  savedOfTotal,
  selectedRows,
  toggleEveryRow,
  toggleRow,
  type CopyRowChange,
} from "./copyRows";
import {
  afterSave,
  checkCopiesText,
  copiesSavedText,
  createTitleSaver,
  leaveWithUnsavedCopiesQuestion,
  openTitleIfDone,
  partlySavedTitle,
  photoNotSavedText,
  titleMayHaveBeenAddedText,
  titlePath,
  type SavedTitle,
  type TitleAddedState,
} from "./saveTitle";
import { addCopy, addTitle, loadTitle } from "./titleApi";
import {
  TitleFields,
  titleFieldKit,
  useTitleFocus,
  type FocusRequest,
} from "./TitleFields";
import {
  bindings,
  copyField,
  emptyCopyRow,
  emptyTitleForm,
  newTitleRequest,
  rowsToSend,
  titleFieldOfFailure,
  titleFormProblems,
  type CopyRow,
  type TitleFormField,
  type TitleFormValues,
} from "./titleForm";

/**
 * The add title form with its panels (brief 013, part 2, steps 2, 5, and 9,
 * and brief 019, part 2). While the material types and the languages load,
 * their lists hold only their placeholder, and what staff type stays. Once
 * Koha holds the title, the form stays open until every copy is saved, with
 * each copy's problem on its own row, and then the title's page opens.
 */
export function TitleForm({
  materialTypes,
  languages,
}: {
  materialTypes: MaterialType[];
  languages: Language[];
}) {
  const navigate = useNavigate();
  const formId = useId();
  const [values, setValues] = useState<TitleFormValues>(emptyTitleForm);
  // The fields that staff have changed, which show their messages (FE-007).
  const [changedByStaff, setChangedByStaff] = useState<
    ReadonlySet<TitleFormField>
  >(() => new Set());
  const [failure, setFailure] = useState<Failure | undefined>();
  const [invalidField, setInvalidField] = useState<
    TitleFormField | undefined
  >();
  const [sending, setSending] = useState(false);
  // Set once Koha holds the title: the title's fields are then read-only.
  const [saved, setSaved] = useState<SavedTitle | undefined>();
  // The keys of the rows that staff ticked (brief 019, step 3).
  const [selected, setSelected] = useState<ReadonlySet<number>>(
    () => new Set(),
  );
  // The title's page to open, once nothing is left to guard (steps 6 and 7).
  const [opening, setOpening] = useState<
    { path: string; state: TitleAddedState } | undefined
  >();
  // The cover photo that staff chose (brief 012, part 2, step 3).
  const photo = usePhotoChoice(coverPhoto);
  // A new object for each request, so that the same target can be focused again.
  const [focusRequest, setFocusRequest] = useState<FocusRequest | undefined>();

  const [saver] = useState(() =>
    createTitleSaver({
      addTitle,
      addCopy,
      putCover,
      // A read that runs to its end, as the writes before it do.
      getTitle: (id) => loadTitle(id, new AbortController().signal),
    }),
  );
  const controls = useRef<Partial<Record<TitleFormField, HTMLElement | null>>>(
    {},
  );
  // Set at once, before React renders, so that one press is one save.
  const sendingNow = useRef(false);
  const nextRowKey = useRef(1);
  const fileInput = useRef<HTMLInputElement>(null);
  const failurePanel = useRef<HTMLDivElement>(null);
  const mounted = useRef(false);

  useEffect(() => {
    mounted.current = true;
    return () => {
      mounted.current = false;
    };
  }, []);

  // The leave guard is gone by the time this runs, so the page opens freely.
  useEffect(() => {
    if (opening !== undefined) {
      void navigate(opening.path, { state: opening.state });
    }
  }, [opening, navigate]);

  useTitleFocus(focusRequest, controls, failurePanel);

  /**
   * Changes the form, unless it waits for an answer: what is on screen is
   * what was sent. `fields` are the fields whose messages show from now on.
   */
  function update(
    change: (current: TitleFormValues) => TitleFormValues,
    fields: readonly TitleFormField[] = [],
  ) {
    if (sendingNow.current) {
      return;
    }
    setValues(change);
    if (fields.length > 0) {
      setChangedByStaff((current) => new Set([...current, ...fields]));
    }
  }

  function addRow() {
    if (sendingNow.current) {
      return;
    }
    const key = nextRowKey.current;
    nextRowKey.current += 1;
    // A new row starts with the source of the row above it (brief 026,
    // part 2, step 7).
    setValues((current) => ({
      ...current,
      copies: [
        ...current.copies,
        emptyCopyRow(key, newRowSource(current.copies)),
      ],
    }));
    setFocusRequest({ kind: "field", field: copyField(key, "barcode") });
  }

  function removeSelected() {
    if (sendingNow.current) {
      return;
    }
    const rows = removeSelectedRows(values.copies, selected);
    setValues({ ...values, copies: rows });
    setSelected(new Set());
    // With every row that is not saved removed, the title's page opens (step 7).
    if (saved !== undefined) {
      const open = openTitleIfDone(rows, saved);
      if (open !== undefined) {
        setOpening(open);
      }
    }
  }

  function choosePhoto(file: File) {
    if (!sendingNow.current && saved === undefined) {
      photo.choose(file);
    }
  }

  function removePhoto() {
    if (!sendingNow.current && saved === undefined) {
      photo.clear();
    }
  }

  async function submit(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    // The button is disabled while the form cannot save, and then Enter in
    // a field does not submit the form either.
    if (sendingNow.current || blockedReason !== undefined) {
      return;
    }

    const rows = values.copies;
    const running = saver.save({
      title: newTitleRequest(values),
      rows,
      photo: saved === undefined ? photo.toSend() : undefined,
    });
    if (running === undefined) {
      return;
    }
    sendingNow.current = true;
    setSending(true);
    setFailure(undefined);
    setInvalidField(undefined);

    const result = await running;
    if (!mounted.current) {
      return;
    }
    sendingNow.current = false;
    setSending(false);

    const next = afterSave(rows, saved, result);
    switch (next.kind) {
      case "show-failure": {
        setFailure(next.failure);
        const field = titleFieldOfFailure(next.failure);
        setInvalidField(field);
        setFocusRequest({ kind: "after-failure", field });
        return;
      }
      case "open-title":
        // The form stays read-only until the title's page opens.
        sendingNow.current = true;
        setSending(true);
        setOpening(next);
        return;
      case "show-rows":
        setValues((current) => ({ ...current, copies: next.rows }));
        setSaved(next.saved);
        setSelected(
          (current) =>
            new Set(selectedRows(next.rows, current).map((row) => row.key)),
        );
        if (next.focusKey !== undefined) {
          setFocusRequest({
            kind: "field",
            field: copyField(next.focusKey, "barcode"),
          });
        }
        return;
    }
  }

  const allProblems = titleFormProblems(values);
  const blockedReason = saveBlockedReason({ kind: "add" }, allProblems);
  const problems = shownProblems(allProblems, changedByStaff, { kind: "add" });
  const blockedLineId = `${formId}-blocked`;
  const kit = titleFieldKit({ formId, problems, invalidField, controls });
  const { marks, fieldBox } = kit;
  const rows = values.copies;
  const selectedCount = selectedRows(rows, selected).length;
  // While the panel of step 7 shows rows not yet saved, leaving asks first
  // (brief 019, step 10). Once the title's page is to open, nothing is guarded,
  // so the guard is gone before the form navigates.
  const guardLeaving =
    saved !== undefined && opening === undefined && rowsToSend(rows).length > 0;

  const setRow = (key: number, change: CopyRowChange) => {
    update(
      (current) => ({
        ...current,
        copies: changeRow(current.copies, key, change),
      }),
      // A copy row that is not empty needs its barcode, so a change of its
      // Barcode, Shelf mark, or Price shows the messages of all three. A row
      // that holds only a source is ignored (brief 026, part 2, step 7), so a
      // change of the source shows no message.
      change.part === "source"
        ? []
        : [
            copyField(key, "barcode"),
            copyField(key, "shelfMark"),
            copyField(key, "price"),
          ],
    );
  };

  let buttonText = "Add title";
  if (sending) {
    buttonText = "Saving…";
  } else if (saved !== undefined) {
    buttonText = "Save remaining copies";
  }

  return (
    <div className="flex flex-col gap-4">
      {guardLeaving && <LeaveGuard question={leaveWithUnsavedCopiesQuestion} />}
      {failure !== undefined && (
        <TitleSaveFailure ref={failurePanel} failure={failure} />
      )}
      {saved !== undefined && (
        <PartlySavedPanel title={saved} {...savedOfTotal(rows)} />
      )}

      <form
        noValidate
        aria-label="Add title"
        onSubmit={(event) => void submit(event)}
        className="flex flex-col gap-6"
      >
        {/* The cover photo stands in its own column at the left of the
            title's fields, as the portrait stands on Add patron (brief 026,
            part 2, step 9). */}
        <div className="flex items-start gap-8">
          <CoverPhotoField
            photo={photo.choice}
            readOnly={saved !== undefined}
            onChoose={() => {
              if (!sendingNow.current && saved === undefined) {
                fileInput.current?.click();
              }
            }}
            onRemove={removePhoto}
          />
          <PhotoFileInput ref={fileInput} onFile={choosePhoto} />
          <div className="min-w-0 flex-1">
            <TitleFields
              kit={kit}
              values={values}
              // Once Koha holds the title, its fields are read-only: the
              // title is never sent twice (brief 019, step 7).
              sending={sending || saved !== undefined}
              materialTypes={materialTypes}
              languages={languages}
              bindings={bindings}
              onChange={(field, value) => {
                if (saved === undefined) {
                  update(
                    (current) => ({ ...current, [field]: value }),
                    [field],
                  );
                }
              }}
            />
          </div>
        </div>

        <section
          aria-labelledby={`${formId}-copies`}
          className="flex flex-col gap-3 rounded-xl border border-border p-4"
        >
          <div className="flex flex-wrap items-center justify-between gap-3">
            <SectionHeading id={`${formId}-copies`} icon={CopiesIcon}>
              Copies ({copyCount(rows)})
            </SectionHeading>
            <div className="flex gap-2">
              <Button
                variant="outline"
                disabled={selectedCount === 0}
                onClick={removeSelected}
              >
                {removeSelectedLabel(selectedCount)}
              </Button>
              <Button variant="outline" onClick={addRow}>
                Add copy
              </Button>
            </div>
          </div>
          <ResizableTable
            storageKey="addTitleCopies"
            framed={false}
            columns={[
              {
                key: "select",
                header: (
                  <input
                    type="checkbox"
                    aria-label="Select every copy that is not saved"
                    className="size-4 align-middle accent-primary"
                    checked={everyRowSelected(rows, selected)}
                    onChange={() => {
                      if (!sendingNow.current) {
                        setSelected(toggleEveryRow(rows, selected));
                      }
                    }}
                  />
                ),
              },
              ...copyFormColumns,
            ]}
          >
            <TableBody>
              {rows.map((row, index) => (
                <CopyFormRow
                  key={row.key}
                  row={row}
                  number={index + 1}
                  selected={selected.has(row.key)}
                  onSelect={() => {
                    if (!sendingNow.current) {
                      setSelected((current) => toggleRow(current, row.key));
                    }
                  }}
                  barcodeField={fieldBox(
                    copyField(row.key, "barcode"),
                    <Input
                      type="text"
                      autoComplete="off"
                      aria-label={`Barcode of copy ${String(index + 1)}`}
                      // A barcode field is 320px wide (brief 015, part 2,
                      // step 2), so that its column fits it, and narrows
                      // with a narrowed column (FE-009).
                      className="w-80 max-w-full"
                      value={row.barcode}
                      readOnly={sending}
                      onChange={(event) => {
                        setRow(row.key, {
                          part: "barcode",
                          value: event.target.value,
                        });
                      }}
                      onKeyDown={keepEnterInCopyRow}
                      {...marks(copyField(row.key, "barcode"))}
                    />,
                  )}
                  shelfMarkField={fieldBox(
                    copyField(row.key, "shelfMark"),
                    <Input
                      type="text"
                      autoComplete="off"
                      aria-label={`Shelf mark of copy ${String(index + 1)}`}
                      value={row.shelfMark}
                      readOnly={sending}
                      onChange={(event) => {
                        setRow(row.key, {
                          part: "shelfMark",
                          value: event.target.value,
                        });
                      }}
                      onKeyDown={keepEnterInCopyRow}
                      {...marks(copyField(row.key, "shelfMark"))}
                    />,
                  )}
                  sourceField={fieldBox(
                    copyField(row.key, "source"),
                    <CatalogueBox
                      list="sources"
                      value={row.source}
                      readOnly={sending}
                      onChange={(source) => {
                        setRow(row.key, { part: "source", value: source });
                      }}
                      input={{
                        ...marks(copyField(row.key, "source")),
                        "aria-label": `Source of copy ${String(index + 1)}`,
                      }}
                    />,
                  )}
                  priceField={fieldBox(
                    copyField(row.key, "price"),
                    <Input
                      type="text"
                      autoComplete="off"
                      inputMode="decimal"
                      aria-label={`Price of copy ${String(index + 1)}`}
                      className="w-32 max-w-full"
                      value={row.price}
                      readOnly={sending}
                      onChange={(event) => {
                        setRow(row.key, {
                          part: "price",
                          value: event.target.value,
                        });
                      }}
                      onKeyDown={keepEnterInCopyRow}
                      {...marks(copyField(row.key, "price"))}
                    />,
                  )}
                />
              ))}
            </TableBody>
          </ResizableTable>
        </section>

        <div className="flex items-center gap-4">
          <Button
            type="submit"
            disabled={blockedReason !== undefined}
            aria-describedby={
              blockedReason === undefined ? undefined : blockedLineId
            }
          >
            {buttonText}
          </Button>
          <SaveBlockedLine id={blockedLineId} reason={blockedReason} />
        </div>
      </form>
    </div>
  );
}

/**
 * The columns of the section "Copies" after its check box, each as wide as
 * its content (FE-009).
 */
const copyFormColumns: TableColumn[] = [
  { key: "number", header: "#" },
  { key: "barcode", header: "Barcode" },
  { key: "shelfMark", header: "Shelf mark" },
  { key: "source", header: "Source" },
  // Brief 031, part 2, step 1.
  { key: "price", header: "Price" },
  { key: "status", header: "Status" },
];

/**
 * One row of the section "Copies" (brief 019, part 2, steps 1, 3, 4, and 7,
 * with the source of brief 026, part 2, step 7, and the price of brief 031,
 * part 2, step 1).
 * A saved row is read-only and shows "Saved" in green. A refused row has a
 * light red background, and its Status gives the reason in red.
 */
function CopyFormRow({
  row,
  number,
  selected,
  onSelect,
  barcodeField,
  shelfMarkField,
  sourceField,
  priceField,
}: {
  row: CopyRow;
  number: number;
  selected: boolean;
  onSelect: () => void;
  barcodeField: ReactNode;
  shelfMarkField: ReactNode;
  sourceField: ReactNode;
  priceField: ReactNode;
}) {
  const { status } = row;
  return (
    <TableRow
      data-status={status.kind}
      className={
        status.kind === "refused"
          ? "bg-destructive/10 hover:bg-destructive/10"
          : undefined
      }
    >
      <TableCell className="align-top">
        {isSelectable(row) && (
          <input
            type="checkbox"
            aria-label={`Select copy ${String(number)}`}
            className="mt-2.5 size-4 accent-primary"
            checked={selected}
            onChange={onSelect}
          />
        )}
      </TableCell>
      <TableCell className="pt-3.5 align-top">{number}</TableCell>
      {status.kind === "saved" ? (
        <>
          <TableCell>{row.barcode.trim()}</TableCell>
          <TableCell>{row.shelfMark.trim()}</TableCell>
          <TableCell>{row.source?.name}</TableCell>
          <TableCell>{row.price.trim()}</TableCell>
          <TableCell className="text-success">Saved</TableCell>
        </>
      ) : (
        <>
          {/* A field's message wraps below it, rather than being cut. */}
          <TableCell className="align-top whitespace-normal">
            {barcodeField}
          </TableCell>
          <TableCell className="align-top whitespace-normal">
            {shelfMarkField}
          </TableCell>
          <TableCell className="align-top whitespace-normal">
            {sourceField}
          </TableCell>
          <TableCell className="align-top whitespace-normal">
            {priceField}
          </TableCell>
          <TableCell className="pt-3.5 align-top whitespace-normal text-destructive">
            {status.kind === "refused" ? status.reason : ""}
          </TableCell>
        </>
      )}
    </TableRow>
  );
}

/**
 * The panel of a save that saved the title but not every copy (brief 019,
 * part 2, steps 7 to 9). It says how many copies are saved, adds the lines
 * of a failed read and of a photo that was not saved, and links to the
 * title's page.
 */
export function PartlySavedPanel({
  title,
  saved,
  total,
}: {
  title: SavedTitle;
  saved: number;
  total: number;
}) {
  return (
    // Each save gives a new `title`, so a panel that staff closed shows again
    // after "Save remaining copies" (brief 040, step 5).
    <Alert
      role="status"
      variant="warning"
      className="max-w-2xl"
      message={title}
    >
      <TriangleAlertIcon aria-hidden="true" />
      <AlertTitle>{partlySavedTitle}</AlertTitle>
      <AlertDescription>
        <p>{copiesSavedText(saved, total)}</p>
        {title.checkFailed && <p>{checkCopiesText}</p>}
        {title.photoNotSaved && <p>{photoNotSavedText}</p>}
        <p>
          <Link to={titlePath(title.titleId)} className="underline" {...newTab}>
            Open the title&apos;s page
          </Link>
        </p>
      </AlertDescription>
    </Alert>
  );
}

/**
 * The failure of the last save, above the form (step 9). After a server
 * failure or no usable answer to the title, a line says where to look for it.
 */
export function TitleSaveFailure({
  failure,
  ref,
}: {
  failure: Failure;
  ref?: Ref<HTMLDivElement>;
}) {
  return (
    <SaveFailure
      ref={ref}
      failure={failure}
      afterServerFailure={titleMayHaveBeenAddedText}
    />
  );
}

/**
 * Keeps Enter in a copy's Barcode or Shelf mark field from saving the title.
 * A barcode scanner sends Enter after each scan, and staff may still have
 * copies to enter.
 */
export function keepEnterInCopyRow(
  event: Pick<KeyboardEvent, "key" | "preventDefault">,
) {
  if (event.key === "Enter") {
    event.preventDefault();
  }
}

/**
 * The optional cover photo of the form (brief 012, part 2, steps 2 and 3), in
 * its own column at the left of the title's fields, as the portrait stands on
 * Add patron (brief 026, part 2, step 9): the box of 180 × 240 pixels at the
 * top, and the photo's buttons and messages under it.
 */
function CoverPhotoField({
  photo,
  readOnly,
  onChoose,
  onRemove,
}: {
  photo: PhotoChoice;
  /** Once Koha holds the title, the photo was sent, and only its preview stays (brief 019, step 7). */
  readOnly: boolean;
  onChoose: () => void;
  onRemove: () => void;
}) {
  const messageId = useId();
  const chosen = photo.kind === "ready" ? photo.photo : undefined;
  const preview = useObjectUrl(chosen?.thumbnail);

  return (
    <div
      role="group"
      aria-label="Cover photo"
      className="flex w-45 shrink-0 flex-col items-start gap-2"
    >
      {/* The cover keeps its own shape inside the box (brief 020, part 2,
          step 7). */}
      <div className="flex h-60 w-45 items-center justify-center overflow-hidden rounded-md border border-border bg-muted">
        {chosen === undefined || preview === undefined ? (
          <span className="px-2 text-center text-small text-muted-foreground">
            {noCoverPhotoText}
          </span>
        ) : (
          // The preview is the thumbnail; the enlarged photo is the standard
          // image, from memory (brief 012, part 2, step 8).
          <EnlargeablePhoto
            heading="Cover photo"
            source={{ kind: "memory", image: chosen.standard }}
            alt="Cover photo"
            unavailableText={coverUnavailableText}
          >
            <img
              src={preview}
              alt="Chosen cover photo"
              className="h-full w-full object-contain"
            />
          </EnlargeablePhoto>
        )}
      </div>
      {readOnly ? null : photo.kind === "ready" ? (
        <>
          <Button variant="outline" onClick={onChoose}>
            Replace photo
          </Button>
          <Button variant="outline" onClick={onRemove}>
            Remove photo
          </Button>
        </>
      ) : (
        <Button
          variant="outline"
          onClick={onChoose}
          aria-describedby={photo.kind === "failed" ? messageId : undefined}
        >
          Add cover photo
        </Button>
      )}
      {photo.kind === "preparing" && (
        <p role="status" className="text-small text-muted-foreground">
          Preparing the photo…
        </p>
      )}
      {photo.kind === "failed" && (
        <p id={messageId} role="alert" className="text-small text-destructive">
          {photo.message}
        </p>
      )}
    </div>
  );
}
