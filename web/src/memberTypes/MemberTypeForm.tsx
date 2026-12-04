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
import { requiredMessage } from "@/members/addMemberForm";
import { cn } from "@/lib/utils";
import {
  fieldLabels,
  fieldOfFailure,
  firstEmptyField,
  type AddField,
  type FormValues,
} from "./memberTypes";

export interface MemberTypeFormProps<Field extends AddField> {
  title: string;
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
  /** Whether the form waits for an answer. The page holds it, so that the dialog cannot close meanwhile. */
  busy: boolean;
  onBusyChange: (busy: boolean) => void;
  /** Called when a request is sent. */
  onSent: () => void;
  /** Called when the answer is a success. */
  onSaved: () => void;
}

/**
 * The Add and the Change form of brief 004, part 2: the rule for an empty
 * field, the waiting state, and the panel that shows a failure. They work as
 * brief 003's add member form does, except where the keyboard focus goes
 * after a failure that names no field.
 */
export function MemberTypeForm<Field extends AddField>({
  title,
  fields,
  initialValues,
  submitLabel,
  send,
  unknownOutcomeText,
  beforeFields,
  noteAboveSubmit,
  noteBelowForm,
  busy,
  onBusyChange,
  onSent,
  onSaved,
}: MemberTypeFormProps<Field>) {
  const formId = useId();
  const [values, setValues] = useState(initialValues);
  // The first empty field, which shows "This field is required." (step 3).
  const [emptyField, setEmptyField] = useState<Field>();
  // The answer of the last request that failed, and the field it names.
  const [failure, setFailure] = useState<Failure>();
  const [invalidField, setInvalidField] = useState<Field>();
  // A new object for each request, so that the same field can be focused
  // again. Without a field, the focus goes back to the button that sent the
  // form: disabling the form while it waited took the focus away, and inside
  // a modal dialog it must not stay outside the dialog.
  const [focusRequest, setFocusRequest] = useState<{ field?: Field }>();
  const inputs = useRef(new Map<Field, HTMLElement>());
  const submitButton = useRef<HTMLButtonElement>(null);
  // Set at once, before React renders, so that one click is one request.
  const sending = useRef(false);

  // Runs after the render that enabled the form again, so that the field can
  // take the focus.
  useEffect(() => {
    if (focusRequest === undefined) {
      return;
    }
    if (focusRequest.field === undefined) {
      submitButton.current?.focus();
    } else {
      inputs.current.get(focusRequest.field)?.focus();
    }
  }, [focusRequest]);

  async function submit(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    if (sending.current) {
      return;
    }

    const empty = firstEmptyField(fields, values);
    if (empty !== undefined) {
      setEmptyField(empty);
      setFocusRequest({ field: empty });
      return;
    }

    sending.current = true;
    setEmptyField(undefined);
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
    setFocusRequest(field === undefined ? {} : { field });
  }

  function change(field: Field, value: string) {
    setValues((previous) => ({ ...previous, [field]: value }));
    if (field === emptyField && value !== "") {
      setEmptyField(undefined);
    }
  }

  return (
    <>
      <DialogHeader>
        <DialogTitle>{title}</DialogTitle>
      </DialogHeader>

      {failure !== undefined && (
        <FailureAlert failure={failure}>
          {isServerFailureOrNoAnswer(failure) && (
            <AlertDescription>{unknownOutcomeText}</AlertDescription>
          )}
        </FailureAlert>
      )}

      <form
        noValidate
        aria-label={title}
        onSubmit={(event) => {
          void submit(event);
        }}
      >
        <fieldset disabled={busy} className="flex flex-col gap-4">
          {beforeFields}

          <div className="grid grid-cols-2 gap-4">
            {fields.map((field) => {
              const id = `${formId}-${field}`;
              const messageId = `${id}-message`;
              const empty = field === emptyField;
              return (
                <div
                  key={field}
                  className={cn(
                    "flex flex-col gap-1.5",
                    field === "name" && "col-span-2",
                  )}
                >
                  <Label htmlFor={id}>{fieldLabels[field]}</Label>
                  <Input
                    ref={(element) => {
                      if (element === null) {
                        inputs.current.delete(field);
                      } else {
                        inputs.current.set(field, element);
                      }
                    }}
                    id={id}
                    name={field}
                    {...(field === "name"
                      ? { type: "text", autoComplete: "off" }
                      : { type: "number", inputMode: "decimal", step: "any" })}
                    value={values[field]}
                    onChange={(event) => {
                      change(field, event.target.value);
                    }}
                    aria-required
                    aria-invalid={empty || field === invalidField || undefined}
                    aria-describedby={empty ? messageId : undefined}
                  />
                  {empty && (
                    <p id={messageId} className="text-small text-destructive">
                      {requiredMessage}
                    </p>
                  )}
                </div>
              );
            })}
          </div>

          {noteAboveSubmit}

          <div className="flex flex-row justify-end gap-2">
            <DialogClose render={<Button variant="outline" />}>
              Close
            </DialogClose>
            <Button ref={submitButton} type="submit">
              {submitLabel}
            </Button>
          </div>
        </fieldset>
      </form>

      {noteBelowForm}
    </>
  );
}
