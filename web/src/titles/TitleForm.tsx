import {
  Fragment,
  useEffect,
  useId,
  useRef,
  useState,
  type KeyboardEvent,
  type Ref,
  type SyntheticEvent,
} from "react";
import { useNavigate } from "react-router";
import type { Failure } from "@/api/failure";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { putCover, type PreparedPhoto } from "@/covers/coverApi";
import { PhotoFileInput } from "@/covers/PhotoFileInput";
import { preparePhotoInBrowser, type Preparation } from "@/covers/preparePhoto";
import { useObjectUrl } from "@/covers/TitleCover";
import { SaveBlockedLine } from "@/components/FormParts";
import { saveBlockedReason, shownProblems } from "@/lib/saveButton";
import { SaveFailure } from "@/patrons/PatronForm";
import type { Language, MaterialType } from "./answers";
import {
  createTitleSaver,
  followTitleSave,
  titleMayHaveBeenAddedText,
} from "./saveTitle";
import { addCopy, addTitle } from "./titleApi";
import {
  TitleFields,
  titleFieldKit,
  useTitleFocus,
  type FocusRequest,
} from "./TitleFields";
import {
  bindings,
  copiesToSend,
  copyField,
  emptyCopyRow,
  emptyTitleForm,
  newTitleRequest,
  titleFieldOfFailure,
  titleFormProblems,
  type CopyRow,
  type TitleFormField,
  type TitleFormValues,
} from "./titleForm";

/** The cover photo that staff chose on the form, and how far its preparation is (brief 012, part 2, step 3). */
type PhotoChoice =
  | { kind: "none" }
  | { kind: "preparing"; preparation: Promise<Preparation> }
  | { kind: "ready"; photo: PreparedPhoto }
  | { kind: "failed"; message: string };

/**
 * The add title form with its failure panel (brief 013, part 2, steps 2, 5,
 * and 6 to 9). While the material types and the languages load, their lists
 * hold only their placeholder, and what staff type stays.
 */
export function TitleForm({
  materialTypes,
  languages,
  onTitleMayHaveBeenAdded,
}: {
  materialTypes: MaterialType[];
  languages: Language[];
  /** Called after a server failure or no usable answer to the title, so that the list of recent titles reloads (step 9). */
  onTitleMayHaveBeenAdded: () => void;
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
  const [photo, setPhoto] = useState<PhotoChoice>({ kind: "none" });
  // A new object for each request, so that the same target can be focused again.
  const [focusRequest, setFocusRequest] = useState<FocusRequest | undefined>();

  const [saver] = useState(() =>
    createTitleSaver({ addTitle, addCopy, putCover }),
  );
  const controls = useRef<Partial<Record<TitleFormField, HTMLElement | null>>>(
    {},
  );
  // Set at once, before React renders, so that one press is one save.
  const sendingNow = useRef(false);
  const nextRowKey = useRef(1);
  // The number of the latest photo that staff chose; an older preparation is ignored.
  const photoChoice = useRef(0);
  const fileInput = useRef<HTMLInputElement>(null);
  const failurePanel = useRef<HTMLDivElement>(null);
  const mounted = useRef(false);

  useEffect(() => {
    mounted.current = true;
    return () => {
      mounted.current = false;
    };
  }, []);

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
    setValues((current) => ({
      ...current,
      copies: [...current.copies, emptyCopyRow(key)],
    }));
    setFocusRequest({ kind: "field", field: copyField(key, "barcode") });
  }

  function choosePhoto(file: File) {
    if (sendingNow.current) {
      return;
    }
    photoChoice.current += 1;
    const choice = photoChoice.current;
    const preparation = preparePhotoInBrowser(file);
    setPhoto({ kind: "preparing", preparation });
    void preparation.then((prepared) => {
      if (mounted.current && photoChoice.current === choice) {
        setPhoto(
          prepared.ok
            ? { kind: "ready", photo: prepared.photo }
            : { kind: "failed", message: prepared.message },
        );
      }
    });
  }

  function removePhoto() {
    if (sendingNow.current) {
      return;
    }
    photoChoice.current += 1;
    setPhoto({ kind: "none" });
  }

  /** The photo to send: one that is ready, or one whose preparation still runs. */
  function photoToSend(): Promise<Preparation> | undefined {
    switch (photo.kind) {
      case "preparing":
        return photo.preparation;
      case "ready":
        return Promise.resolve({ ok: true, photo: photo.photo });
      default:
        return undefined;
    }
  }

  async function submit(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    // The button is disabled while the form cannot save, and then Enter in
    // a field does not submit the form either.
    if (sendingNow.current || blockedReason !== undefined) {
      return;
    }

    const running = saver.save({
      title: newTitleRequest(values),
      copies: copiesToSend(values),
      photo: photoToSend(),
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

    followTitleSave(result, {
      // The form stays read-only: the title is never sent twice.
      openTitle: (path, state) => void navigate(path, { state }),
      showFailure: (answer) => {
        sendingNow.current = false;
        setSending(false);
        setFailure(answer);
        const field = titleFieldOfFailure(answer);
        setInvalidField(field);
        setFocusRequest({ kind: "after-failure", field });
      },
      reloadRecentTitles: onTitleMayHaveBeenAdded,
    });
  }

  const allProblems = titleFormProblems(values);
  const blockedReason = saveBlockedReason({ kind: "add" }, allProblems);
  const problems = shownProblems(allProblems, changedByStaff, { kind: "add" });
  const blockedLineId = `${formId}-blocked`;
  const kit = titleFieldKit({ formId, problems, invalidField, controls });
  const { marks, fieldBox } = kit;

  const setRow = (
    key: number,
    part: "barcode" | "shelfMark",
    value: string,
  ) => {
    update(
      (current) => ({
        ...current,
        copies: current.copies.map((row: CopyRow) =>
          row.key === key ? { ...row, [part]: value } : row,
        ),
      }),
      // A copy row that is not empty needs its barcode, so a change of
      // either field shows the messages of both.
      [copyField(key, "barcode"), copyField(key, "shelfMark")],
    );
  };

  return (
    <div className="flex flex-col gap-4">
      {failure !== undefined && (
        <TitleSaveFailure ref={failurePanel} failure={failure} />
      )}

      <form
        noValidate
        aria-label="Add title"
        onSubmit={(event) => void submit(event)}
        className="flex flex-col gap-6"
      >
        <TitleFields
          kit={kit}
          values={values}
          sending={sending}
          materialTypes={materialTypes}
          languages={languages}
          bindings={bindings}
          onChange={(field, value) => {
            update((current) => ({ ...current, [field]: value }), [field]);
          }}
        >
          <CoverPhotoField
            photo={photo}
            onChoose={() => {
              if (!sendingNow.current) {
                fileInput.current?.click();
              }
            }}
            onRemove={removePhoto}
          />
          <PhotoFileInput ref={fileInput} onFile={choosePhoto} />
        </TitleFields>

        <fieldset className="flex flex-col gap-2.5">
          <legend className="mb-1.5 text-section-title">Copies</legend>
          {values.copies.length > 0 && (
            // One grid for the headings and every row, so that each heading
            // stands above its field.
            // A barcode field keeps 320px (brief 015, part 2, step 2).
            <div className="grid grid-cols-[320px_minmax(190px,1fr)_auto] items-start gap-x-3 gap-y-2.5">
              <span aria-hidden="true" className="text-label">
                Barcode
              </span>
              <span aria-hidden="true" className="text-label">
                Shelf mark
              </span>
              <span />
              {values.copies.map((row, index) => {
                const barcode = copyField(row.key, "barcode");
                const shelfMark = copyField(row.key, "shelfMark");
                return (
                  <Fragment key={row.key}>
                    {fieldBox(
                      barcode,
                      <Input
                        type="text"
                        autoComplete="off"
                        aria-label={`Barcode of copy ${String(index + 1)}`}
                        value={row.barcode}
                        readOnly={sending}
                        onChange={(event) => {
                          setRow(row.key, "barcode", event.target.value);
                        }}
                        onKeyDown={keepEnterInCopyRow}
                        {...marks(barcode)}
                      />,
                    )}
                    {fieldBox(
                      shelfMark,
                      <Input
                        type="text"
                        autoComplete="off"
                        aria-label={`Shelf mark of copy ${String(index + 1)}`}
                        value={row.shelfMark}
                        readOnly={sending}
                        onChange={(event) => {
                          setRow(row.key, "shelfMark", event.target.value);
                        }}
                        onKeyDown={keepEnterInCopyRow}
                        {...marks(shelfMark)}
                      />,
                    )}
                    <Button
                      variant="outline"
                      aria-label={`Remove copy ${String(index + 1)}`}
                      onClick={() => {
                        update((current) => ({
                          ...current,
                          copies: current.copies.filter(
                            (other) => other.key !== row.key,
                          ),
                        }));
                      }}
                    >
                      Remove
                    </Button>
                  </Fragment>
                );
              })}
            </div>
          )}
          <Button variant="outline" className="self-start" onClick={addRow}>
            Add another copy
          </Button>
        </fieldset>

        <div className="flex items-center gap-4">
          <Button
            type="submit"
            disabled={blockedReason !== undefined}
            aria-describedby={
              blockedReason === undefined ? undefined : blockedLineId
            }
          >
            {sending ? "Saving…" : "Add title"}
          </Button>
          <SaveBlockedLine id={blockedLineId} reason={blockedReason} />
        </div>
      </form>
    </div>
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

/** The optional cover photo of the form (brief 012, part 2, steps 2 and 3, and decision "The Add a title form"). */
function CoverPhotoField({
  photo,
  onChoose,
  onRemove,
}: {
  photo: PhotoChoice;
  onChoose: () => void;
  onRemove: () => void;
}) {
  const labelId = useId();
  const messageId = useId();
  const preview = useObjectUrl(
    photo.kind === "ready" ? photo.photo.thumbnail : undefined,
  );

  return (
    <div
      role="group"
      aria-labelledby={labelId}
      className="col-span-2 flex flex-col gap-1.5"
    >
      <span id={labelId} className="text-label">
        Cover photo
      </span>
      <div className="flex items-center gap-3">
        {preview !== undefined && (
          <div className="flex h-24 w-20 items-center justify-center overflow-hidden rounded-md border border-border bg-muted">
            <img
              src={preview}
              alt="Chosen cover photo"
              className="h-full w-full object-contain"
            />
          </div>
        )}
        {photo.kind === "ready" ? (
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
          <p role="status" className="text-muted-foreground">
            Preparing the photo…
          </p>
        )}
      </div>
      {photo.kind === "failed" && (
        <p id={messageId} role="alert" className="text-small text-destructive">
          {photo.message}
        </p>
      )}
    </div>
  );
}
