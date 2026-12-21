import {
  useEffect,
  useId,
  useRef,
  useState,
  type ReactNode,
  type SyntheticEvent,
} from "react";
import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { FailureAlert } from "@/components/FailureAlert";
import { AlertDescription } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { DialogClose, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import {
  NativeSelect,
  NativeSelectOption,
} from "@/components/ui/native-select";
import { RequiredMark, SaveBlockedLine } from "@/components/FormParts";
import {
  changedFields,
  saveBlockedReason,
  shownProblems,
  type FormKind,
} from "@/lib/saveButton";
import { cn } from "@/lib/utils";
import {
  fieldLabels,
  fieldOfFailure,
  membershipChoices,
  patronTypeProblems,
  type AddField,
  type FormValues,
} from "./patronTypes";

export interface PatronTypeFormProps<Field extends AddField> {
  title: string;
  /** Whether the form changes a saved record, rather than adding one. */
  edits: boolean;
  /** The fields that staff fill in, in the form's order. */
  fields: readonly Field[];
  initialValues: FormValues<Field>;
  submitLabel: string;
  /** Sends the form. */
  send: (values: FormValues<Field>) => Promise<Outcome<unknown>>;
  /** Shown below a server failure, or when no usable answer came. */
  unknownOutcomeText: string;
  /** Shown above the fields, inside the form. */
  beforeFields?: ReactNode;
  /** Shown above the button that sends the form. */
  noteAboveSubmit?: ReactNode;
  /** Shown below the form. */
  noteBelowForm?: ReactNode;
  /**
   * Whether an edit form can be saved although no field differs from the
   * saved record, because the record in Koha needs the save (brief 051,
   * part 2, step 2). The fields are still checked.
   */
  savesUnchanged?: boolean;
  /** Whether the form waits for an answer. The page holds it, so that the dialog cannot close meanwhile. */
  busy: boolean;
  onBusyChange: (busy: boolean) => void;
  /** Called when a request is sent. */
  onSent: () => void;
  /** Called when the answer is a success. */
  onSaved: () => void;
}

/**
 * The Add and the Change form of brief 004, part 2: the checks of each field
 * as staff change it and the save button of FE-007, the waiting state, and
 * the panel that shows a failure. They follow brief 003's add patron form:
 * the failure is shown by its FailureAlert, and after a failure the focus
 * goes to the field that the answer names, or else to the panel. The difference is the place:
 * these forms are in a modal dialog that scrolls on its own, so the dialog,
 * not the window, is scrolled to show the panel.
 */
export function PatronTypeForm<Field extends AddField>({
  title,
  edits,
  fields,
  initialValues,
  submitLabel,
  send,
  unknownOutcomeText,
  beforeFields,
  noteAboveSubmit,
  noteBelowForm,
  savesUnchanged = false,
  busy,
  onBusyChange,
  onSent,
  onSaved,
}: PatronTypeFormProps<Field>) {
  const formId = useId();
  const [saved] = useState(initialValues);
  const [values, setValues] = useState(saved);
  // The fields that staff have changed, which show their messages (FE-007).
  const [changedByStaff, setChangedByStaff] = useState<ReadonlySet<Field>>(
    () => new Set(),
  );
  // The answer of the last request that failed, and the field it names.
  const [failure, setFailure] = useState<Failure>();
  const [invalidField, setInvalidField] = useState<Field>();
  // Where the focus goes next. A new object for each request, so that the
  // same field can be focused again. After a failure that names no field,
  // the focus goes to the panel: it stays inside the dialog, and Enter there
  // sends nothing. It never goes to the button that sends the form, because
  // a second request at once is what can store a rule twice in Koha (brief
  // 004, part 8).
  const [focusRequest, setFocusRequest] = useState<{
    field: Field | undefined;
  }>();
  const inputs = useRef(new Map<Field, HTMLElement>());
  const panel = useRef<HTMLDivElement>(null);
  const form = useRef<HTMLFormElement>(null);
  // Set at once, before React renders, so that one click is one request.
  const sending = useRef(false);

  // Runs after the render that showed the panel, so that the field or the
  // panel can take the focus.
  useEffect(() => {
    if (focusRequest === undefined) {
      return;
    }
    const control =
      focusRequest.field === undefined
        ? undefined
        : inputs.current.get(focusRequest.field);
    // The panel above the form is shown first: the dialog scrolls to its
    // top, where the title and the panel are.
    form.current
      ?.closest('[data-slot="dialog-content"]')
      ?.scrollTo({ top: 0, behavior: "instant" });
    if (control === undefined) {
      panel.current?.focus({ preventScroll: true });
      return;
    }
    control.focus({ preventScroll: true });
    // The field that has the focus is in view, with its label and message.
    control
      .closest("[data-field]")
      ?.scrollIntoView({ block: "nearest", behavior: "instant" });
  }, [focusRequest]);

  async function submit(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    // The button is disabled while the form cannot save, and then Enter in
    // a field does not submit the form either.
    if (sending.current || blockedReason !== undefined) {
      return;
    }

    sending.current = true;
    setFailure(undefined);
    setInvalidField(undefined);
    onBusyChange(true);
    onSent();
    const outcome = await send(values);
    sending.current = false;
    onBusyChange(false);

    if (outcome.ok) {
      onSaved();
      return;
    }

    const field = fieldOfFailure(outcome.failure, fields);
    setFailure(outcome.failure);
    setInvalidField(field);
    setFocusRequest({ field });
  }

  function change(field: Field, value: string) {
    // The fields are read-only while the form waits for an answer.
    if (sending.current) {
      return;
    }
    setValues((previous) => ({ ...previous, [field]: value }));
    if (value !== values[field]) {
      setChangedByStaff((current) => new Set([...current, field]));
    }
  }

  const allProblems = patronTypeProblems(fields, values);
  const changed = changedFields(fields, values, saved);
  const formKind: FormKind = edits
    ? { kind: "edit", changed: changed.size > 0 || savesUnchanged }
    : { kind: "add" };
  const blockedReason = saveBlockedReason(formKind, allProblems);
  const problems = shownProblems(allProblems, changedByStaff, formKind);
  const blockedLineId = `${formId}-blocked`;

  return (
    <>
      <DialogHeader>
        <DialogTitle>{title}</DialogTitle>
      </DialogHeader>

      {failure !== undefined && (
        <FailureAlert ref={panel} tabIndex={-1} failure={failure}>
          {isServerFailureOrNoAnswer(failure) && (
            <AlertDescription>{unknownOutcomeText}</AlertDescription>
          )}
        </FailureAlert>
      )}

      <form
        ref={form}
        noValidate
        aria-label={title}
        onSubmit={(event) => {
          void submit(event);
        }}
      >
        <div className="flex flex-col gap-4">
          {beforeFields}

          <div className="grid grid-cols-[repeat(auto-fill,minmax(190px,1fr))] gap-4">
            {fields.map((field) => {
              const id = `${formId}-${field}`;
              const messageId = `${id}-message`;
              const problem = problems[field];
              const control = {
                ref: (element: HTMLElement | null) => {
                  if (element === null) {
                    inputs.current.delete(field);
                  } else {
                    inputs.current.set(field, element);
                  }
                },
                id,
                name: field,
                value: values[field],
                "data-changed": (edits && changed.has(field)) || undefined,
                onChange: (event: { target: { value: string } }) => {
                  change(field, event.target.value);
                },
                "aria-required": true,
                "aria-invalid":
                  problem !== undefined || field === invalidField || undefined,
                "aria-describedby":
                  problem === undefined ? undefined : messageId,
              };
              return (
                <div
                  key={field}
                  data-field={field}
                  className={cn(
                    "flex flex-col gap-1.5",
                    field === "name" && "col-span-full",
                  )}
                >
                  <Label htmlFor={id}>
                    {fieldLabels[field]}
                    <RequiredMark />
                  </Label>
                  {field === "membershipMonths" ? (
                    // A select has no read-only state: a change while the
                    // form waits for an answer is ignored.
                    <NativeSelect
                      {...control}
                      aria-readonly={busy || undefined}
                    >
                      <NativeSelectOption value="">
                        Choose a length
                      </NativeSelectOption>
                      {membershipChoices.map((choice) => (
                        <NativeSelectOption
                          key={choice.value}
                          value={choice.value}
                        >
                          {choice.label}
                        </NativeSelectOption>
                      ))}
                    </NativeSelect>
                  ) : (
                    <Input
                      {...control}
                      {...(field === "name"
                        ? { type: "text", autoComplete: "off" }
                        : {
                            type: "number",
                            inputMode: "decimal",
                            step: "any",
                          })}
                      readOnly={busy}
                    />
                  )}
                  {problem !== undefined && (
                    <p id={messageId} className="text-small text-destructive">
                      {problem}
                    </p>
                  )}
                </div>
              );
            })}
          </div>

          {noteAboveSubmit}

          <div className="flex flex-row items-center justify-end gap-2">
            <SaveBlockedLine id={blockedLineId} reason={blockedReason} />
            {busy && (
              <p role="status" className="mr-2 text-muted-foreground">
                Saving…
              </p>
            )}
            <DialogClose render={<Button variant="outline" />}>
              Close
            </DialogClose>
            <Button
              type="submit"
              disabled={blockedReason !== undefined}
              aria-describedby={
                blockedReason === undefined ? undefined : blockedLineId
              }
            >
              {submitLabel}
            </Button>
          </div>
        </div>
      </form>

      {noteBelowForm}
    </>
  );
}
