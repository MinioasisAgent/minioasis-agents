import {
  useEffect,
  useId,
  useRef,
  useState,
  type SyntheticEvent,
  type ReactNode,
} from "react";
import { Button } from "@/components/ui/button";
import { DialogClose, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { cn } from "@/lib/utils";
import { FailurePanel } from "@/failure/FailurePanel";
import { outcomeUnknown, type Failure, type Settled } from "@/failure/failure";
import {
  fieldLabels,
  fieldNamedBy,
  firstEmptyField,
  type AddField,
  type FormValues,
} from "./memberTypes";

export const requiredText = "This field is required.";

export interface MemberTypeFormProps<Field extends AddField> {
  title: string;
  /** The fields that staff fill in, in the form's order. */
  fields: readonly Field[];
  initialValues: FormValues<Field>;
  submitLabel: string;
  /** Sends the form. */
  send: (values: FormValues<Field>) => Promise<Settled<unknown>>;
  /** Shown below a failure whose outcome is unknown: a masked server failure, or no usable answer. */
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

/** Where the keyboard focus goes after the form's state changed. */
interface FocusRequest<Field> {
  target: Field | "panel";
}

/**
 * The Add and the Change form of brief 004, part 2: the rule for an empty
 * field, the waiting state, and the panel that shows a failure.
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
  const [emptyField, setEmptyField] = useState<Field>();
  const [failure, setFailure] = useState<Failure>();
  const [invalidField, setInvalidField] = useState<Field>();
  const [focusRequest, setFocusRequest] = useState<FocusRequest<Field>>();
  const inputs = useRef(new Map<Field, HTMLElement>());
  const panel = useRef<HTMLDivElement>(null);
  const sending = useRef(false);

  // Runs after the render that enabled the form again, so that the field can
  // take the focus.
  useEffect(() => {
    if (focusRequest === undefined) {
      return;
    }
    if (focusRequest.target === "panel") {
      panel.current?.focus();
    } else {
      inputs.current.get(focusRequest.target)?.focus();
    }
  }, [focusRequest]);

  async function submit(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    if (sending.current) {
      return;
    }

    setFailure(undefined);
    setInvalidField(undefined);
    const empty = firstEmptyField(fields, values);
    setEmptyField(empty);
    if (empty !== undefined) {
      setFocusRequest({ target: empty });
      return;
    }

    sending.current = true;
    onBusyChange(true);
    onSent();
    const result = await send(values);
    sending.current = false;
    onBusyChange(false);

    if (result.ok) {
      onSaved();
      return;
    }

    const field =
      result.failure.kind === "problem"
        ? fieldNamedBy(result.failure.code, fields)
        : undefined;
    setFailure(result.failure);
    setInvalidField(field);
    setFocusRequest({ target: field ?? "panel" });
  }

  function change(field: Field, value: string) {
    setValues((previous) => ({ ...previous, [field]: value }));
    if (field === emptyField) {
      setEmptyField(undefined);
    }
  }

  return (
    <>
      <DialogHeader>
        <DialogTitle>{title}</DialogTitle>
      </DialogHeader>

      {failure !== undefined && (
        <FailurePanel ref={panel} failure={failure}>
          {outcomeUnknown(failure) ? <p>{unknownOutcomeText}</p> : undefined}
        </FailurePanel>
      )}

      <form
        noValidate
        aria-busy={busy}
        onSubmit={(event) => {
          void submit(event);
        }}
      >
        <fieldset disabled={busy} className="flex flex-col gap-4">
          {beforeFields}

          <div className="grid grid-cols-2 gap-4">
            {fields.map((field) => {
              const id = `${formId}-${field}`;
              const requiredId = `${id}-required`;
              const empty = field === emptyField;
              return (
                <div
                  key={field}
                  className={cn(
                    "flex flex-col gap-2",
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
                    type={field === "name" ? "text" : "number"}
                    {...(field === "name"
                      ? { autoComplete: "off" }
                      : { inputMode: "decimal", step: "any" })}
                    required
                    value={values[field]}
                    onChange={(event) => {
                      change(field, event.currentTarget.value);
                    }}
                    aria-invalid={empty || field === invalidField}
                    aria-describedby={empty ? requiredId : undefined}
                  />
                  {empty && (
                    <p id={requiredId} className="text-small text-destructive">
                      {requiredText}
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
            <Button type="submit">{submitLabel}</Button>
          </div>
        </fieldset>
      </form>

      {noteBelowForm}
    </>
  );
}
