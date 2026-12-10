import {
  useEffect,
  useId,
  useRef,
  useState,
  type Ref,
  type SyntheticEvent,
} from "react";
import { Link } from "react-router";
import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { FailureAlert } from "@/components/FailureAlert";
import { AlertDescription } from "@/components/ui/alert";
import { Button, buttonVariants } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import {
  NativeSelect,
  NativeSelectOption,
} from "@/components/ui/native-select";
import { RadioGroup, RadioGroupItem } from "@/components/ui/radio-group";
import { Textarea } from "@/components/ui/textarea";
import {
  chosenFee,
  failureAfterCheckStop,
  firstProblemField,
  focusAfterFailedAdd,
  formOrder,
  patronFormProblems,
  newPatronRequest,
  valuesAfterChange,
  type FocusAfterFailedAdd,
  type PatronField,
  type PatronFormValues,
  type Problems,
} from "./addPatronForm";
import type { PatronGroup, PatronType, NewPatron } from "./answers";
import { formatFee } from "./display";

/**
 * The patron form, which the add patron page (brief 003, part 2, steps 1 to 7,
 * and brief 005, part 2) and the edit patron page (brief 009, part 2) share.
 */

/** What differs between the add patron form and the edit patron form. */
export interface PatronFormKind {
  /** The form's accessible name. */
  name: string;
  /** The text of the form's button. */
  submitLabel: string;
  /** The line beside the button while the form waits for its answer. */
  sendingLine: string;
  /** The line below a server failure, or no usable answer. */
  afterServerFailure: string;
  /** Whether "Enrolment fee:" shows below the chosen patron type. */
  showsEnrolmentFee: boolean;
  /** Whether choosing a patron type sets Expiry date (brief 004, part 2, step 10). */
  patronTypeSetsExpiry: boolean;
}

/** Where the focus goes next: the first field that fails a check (brief 005), or the place that a failed request chose. */
type FocusRequest =
  | { kind: "check"; field: PatronField }
  | { kind: "failed-add"; focus: FocusAfterFailedAdd };

/** Marks the element that holds a field's label, control, and message. */
const fieldAttribute = "data-patron-field";

/**
 * The patron form with its failure panel. It checks the form, sends it with
 * `save`, and shows the answer. After a success it calls `onSaved`, unless
 * staff have left the page meanwhile.
 */
export function PatronForm<Saved>({
  kind,
  initialValues,
  patronTypes,
  groups,
  cancelTo,
  save,
  onSaved,
}: {
  kind: PatronFormKind;
  /** The values that the form starts with. */
  initialValues: () => PatronFormValues;
  patronTypes: PatronType[];
  groups: PatronGroup[];
  /** Where a "Cancel" link beside the button leads, or no link. */
  cancelTo?: string;
  save: (request: NewPatron) => Promise<Outcome<Saved>>;
  onSaved: (saved: Saved) => void;
}) {
  const [values, setValues] = useState<PatronFormValues>(initialValues);
  // Whether staff have pressed the form's button. From then on, the whole
  // form is checked on every change (brief 005, part 2, step 4).
  const [pressed, setPressed] = useState(false);
  // The answer of the last request that failed, and the field it names
  // (brief 003, part 2, steps 5 to 7).
  const [failure, setFailure] = useState<Failure | undefined>();
  const [invalidField, setInvalidField] = useState<PatronField | undefined>();
  const [sending, setSending] = useState(false);
  // A new object for each request, so that the same target can be focused again.
  const [focusRequest, setFocusRequest] = useState<FocusRequest | undefined>();

  const controls = useRef<Partial<Record<PatronField, HTMLElement | null>>>({});
  // Set at once, before React renders, so that one click is one request.
  const sendingNow = useRef(false);
  const failurePanel = useRef<HTMLDivElement>(null);
  const mounted = useRef(false);

  useEffect(() => {
    mounted.current = true;
    return () => {
      mounted.current = false;
    };
  }, []);

  // Runs after the messages or the panel are rendered, so that the control or
  // the panel can take the focus. The form fits a full-size screen; in a lower
  // window the page scrolls as follows.
  useEffect(() => {
    if (focusRequest === undefined) {
      return;
    }
    if (focusRequest.kind === "check") {
      // The browser's own focus scroll, then the label and the message too.
      const control = controls.current[focusRequest.field];
      control?.focus();
      control
        ?.closest(`[${fieldAttribute}]`)
        ?.scrollIntoView({ block: "nearest" });
      return;
    }
    // After a failed request, the panel above the form is shown first.
    window.scrollTo({ top: 0, behavior: "instant" });
    const { focus } = focusRequest;
    if (focus.kind === "field") {
      controls.current[focus.field]?.focus({ preventScroll: true });
    } else {
      failurePanel.current?.focus({ preventScroll: true });
    }
  }, [focusRequest]);

  function change<Field extends PatronField>(
    field: Field,
    value: PatronFormValues[Field],
  ) {
    // Choosing a patron type, or changing Date enrolled, can also set Expiry
    // Date from the membership length (brief 004, part 2, step 10). Nothing
    // changes while the form waits for an answer.
    const sending = sendingNow.current;
    setValues((current) =>
      valuesAfterChange(current, field, value, patronTypes, {
        sending,
        patronTypeSetsExpiry: kind.patronTypeSetsExpiry,
      }),
    );
  }

  async function submit(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    if (sendingNow.current) {
      return;
    }

    setPressed(true);
    const first = firstProblemField(formOrder, patronFormProblems(values));
    if (first !== undefined) {
      setFailure(failureAfterCheckStop(failure));
      setInvalidField(undefined);
      setFocusRequest({ kind: "check", field: first });
      return;
    }

    sendingNow.current = true;
    setFailure(undefined);
    setInvalidField(undefined);
    setSending(true);

    const outcome = await save(newPatronRequest(values));
    sendingNow.current = false;
    if (!mounted.current) {
      return;
    }

    if (outcome.ok) {
      onSaved(outcome.data);
      return;
    }

    const focus = focusAfterFailedAdd(outcome.failure);
    setSending(false);
    setFailure(outcome.failure);
    setInvalidField(focus.kind === "field" ? focus.field : undefined);
    setFocusRequest({ kind: "failed-add", focus });
  }

  return (
    <div className="flex flex-col gap-4">
      {failure !== undefined && (
        <SaveFailure
          ref={failurePanel}
          failure={failure}
          afterServerFailure={kind.afterServerFailure}
        />
      )}

      <form
        noValidate
        aria-label={kind.name}
        onSubmit={(event) => void submit(event)}
      >
        <PatronFields
          kind={kind}
          cancelTo={cancelTo}
          values={values}
          problems={pressed ? patronFormProblems(values) : {}}
          invalidField={invalidField}
          sending={sending}
          patronTypes={patronTypes}
          groups={groups}
          onChange={change}
          register={(field) => (element) => {
            controls.current[field] = element;
          }}
        />
      </form>
    </div>
  );
}

/**
 * The failure of the last request, above the form (brief 003, part 2,
 * step 9). After a server failure, or no usable answer, a line follows that
 * says what Koha may hold and what staff do next.
 */
export function SaveFailure({
  failure,
  afterServerFailure,
  ref,
}: {
  failure: Failure;
  afterServerFailure: string;
  ref?: Ref<HTMLDivElement>;
}) {
  return (
    <FailureAlert ref={ref} tabIndex={-1} failure={failure}>
      {isServerFailureOrNoAnswer(failure) && (
        <AlertDescription>{afterServerFailure}</AlertDescription>
      )}
    </FailureAlert>
  );
}

/**
 * The fields of the patron form and its button, as the form's state says.
 * While the form waits for an answer, every field is read-only with its normal
 * look, and nothing is disabled (brief 005, part 2, steps 1 and 6).
 */
export function PatronFields({
  kind,
  cancelTo,
  values,
  problems,
  invalidField,
  sending,
  patronTypes,
  groups,
  onChange,
  register,
}: {
  kind: PatronFormKind;
  cancelTo?: string | undefined;
  values: PatronFormValues;
  /** The message of each field that fails a check (brief 005, part 3). */
  problems: Problems<PatronField>;
  /** The field that the backend's answer named (brief 003, part 2, step 5). */
  invalidField: PatronField | undefined;
  sending: boolean;
  patronTypes: PatronType[];
  groups: PatronGroup[];
  onChange: <Field extends PatronField>(
    field: Field,
    value: PatronFormValues[Field],
  ) => void;
  register: (field: PatronField) => (element: HTMLElement | null) => void;
}) {
  const formId = useId();
  const controlId = (field: PatronField) => `${formId}-${field}`;
  const messageId = (field: PatronField) => `${formId}-${field}-message`;
  const isInvalid = (field: PatronField) =>
    problems[field] !== undefined || field === invalidField ? true : undefined;
  /** The props that mark a control: invalid, and described by its message. */
  const marks = (field: PatronField, described: string[] = []) => {
    const describedBy = [
      ...described,
      ...(problems[field] === undefined ? [] : [messageId(field)]),
    ];
    return {
      id: controlId(field),
      ref: register(field),
      "aria-invalid": isInvalid(field),
      "aria-describedby":
        describedBy.length > 0 ? describedBy.join(" ") : undefined,
    };
  };
  const message = (field: PatronField) =>
    problems[field] === undefined ? null : (
      <p id={messageId(field)} className="text-small text-destructive">
        {problems[field]}
      </p>
    );

  const textField = (field: PatronField, label: string, required: boolean) => (
    <div className="flex flex-col gap-1.5" {...{ [fieldAttribute]: field }}>
      <Label htmlFor={controlId(field)}>{label}</Label>
      <Input
        type="text"
        value={values[field]}
        readOnly={sending}
        onChange={(event) => {
          onChange(field, event.target.value);
        }}
        aria-required={required || undefined}
        {...marks(field)}
      />
      {message(field)}
    </div>
  );

  const dateField = (field: "dateEnrolled" | "expiryDate", label: string) => (
    <div className="flex flex-col gap-1.5" {...{ [fieldAttribute]: field }}>
      <Label htmlFor={controlId(field)}>{label}</Label>
      <Input
        type="date"
        value={values[field]}
        readOnly={sending}
        onChange={(event) => {
          onChange(field, event.target.value);
        }}
        aria-required
        {...marks(field)}
      />
      {message(field)}
    </div>
  );

  const fee = kind.showsEnrolmentFee
    ? chosenFee(patronTypes, values.patronTypeId)
    : undefined;
  const genderLabelId = `${formId}-gender-label`;
  const noteHintId = `${formId}-note-hint`;

  // Four columns, filled row by row in the order of brief 003, part 2, step 1,
  // so that the whole form fits a full-size screen.
  return (
    <div className="grid grid-cols-4 items-start gap-x-6 gap-y-2.5">
      {textField("firstName", "First name", true)}
      {textField("lastName", "Last name", true)}
      {textField("chineseName", "Chinese name", false)}
      {dateField("dateEnrolled", "Date enrolled")}
      {dateField("expiryDate", "Expiry date")}

      <div
        className="flex flex-col gap-1.5"
        {...{ [fieldAttribute]: "patronTypeId" }}
      >
        <Label htmlFor={controlId("patronTypeId")}>Patron type</Label>
        {/* Until the lists arrive, each list holds only its placeholder
            (brief 005, part 2, step 5). A select has no read-only state: a
            change while the form waits is ignored. */}
        <NativeSelect
          value={values.patronTypeId}
          onChange={(event) => {
            onChange("patronTypeId", event.target.value);
          }}
          aria-readonly={sending || undefined}
          aria-required
          {...marks("patronTypeId")}
        >
          <NativeSelectOption value="">Choose a patron type</NativeSelectOption>
          {patronTypes.map((type) => (
            <NativeSelectOption key={type.id} value={type.id}>
              {type.name}
            </NativeSelectOption>
          ))}
        </NativeSelect>
        {message("patronTypeId")}
        {fee !== undefined && (
          <div role="status" className="flex flex-col gap-0.5">
            <p className="text-body">Enrolment fee: {formatFee(fee)}</p>
            {fee > 0 && (
              <p className="text-body text-muted-foreground">
                Collect this fee from the patron. Add patron records it as paid.
              </p>
            )}
          </div>
        )}
      </div>

      <div
        className="flex flex-col gap-1.5"
        {...{ [fieldAttribute]: "groupId" }}
      >
        <Label htmlFor={controlId("groupId")}>Group</Label>
        <NativeSelect
          value={values.groupId}
          onChange={(event) => {
            onChange("groupId", event.target.value);
          }}
          aria-readonly={sending || undefined}
          aria-required
          {...marks("groupId")}
        >
          <NativeSelectOption value="">Choose a group</NativeSelectOption>
          {groups.map((group) => (
            <NativeSelectOption key={group.id} value={group.id}>
              {group.name}
            </NativeSelectOption>
          ))}
        </NativeSelect>
        {message("groupId")}
      </div>

      <div
        className="flex flex-col gap-1.5"
        {...{ [fieldAttribute]: "gender" }}
      >
        <span id={genderLabelId} className="text-label">
          Gender
        </span>
        <RadioGroup
          value={values.gender}
          onValueChange={(value: unknown) => {
            if (value === "male" || value === "female") {
              onChange("gender", value);
            }
          }}
          readOnly={sending}
          aria-labelledby={genderLabelId}
          aria-required
          aria-invalid={isInvalid("gender")}
          aria-describedby={
            problems.gender === undefined ? undefined : messageId("gender")
          }
          className="flex gap-6"
        >
          <Label className="cursor-pointer font-normal">
            <RadioGroupItem
              value="male"
              ref={register("gender")}
              aria-invalid={isInvalid("gender")}
            />
            Male
          </Label>
          <Label className="cursor-pointer font-normal">
            <RadioGroupItem value="female" aria-invalid={isInvalid("gender")} />
            Female
          </Label>
        </RadioGroup>
        {message("gender")}
      </div>

      {textField("ic", "IC", true)}
      {textField("mobile", "Mobile", true)}
      {textField("email", "Email", false)}

      <fieldset className="col-span-4 grid grid-cols-4 gap-x-6 gap-y-2.5">
        <legend className="mb-1.5 text-label">Address</legend>
        <Input
          type="text"
          aria-label="Address line 1"
          className="col-span-2"
          value={values.addressLine1}
          readOnly={sending}
          onChange={(event) => {
            onChange("addressLine1", event.target.value);
          }}
          {...marks("addressLine1")}
        />
        <Input
          type="text"
          aria-label="Address line 2"
          className="col-span-2"
          value={values.addressLine2}
          readOnly={sending}
          onChange={(event) => {
            onChange("addressLine2", event.target.value);
          }}
          {...marks("addressLine2")}
        />
        {textField("city", "City", false)}
        {textField("state", "State", false)}
        {textField("postcode", "Postcode", false)}
        {textField("country", "Country", false)}
      </fieldset>

      <div
        className="col-span-4 flex flex-col gap-1.5"
        {...{ [fieldAttribute]: "note" }}
      >
        <div className="flex items-baseline gap-3">
          <Label htmlFor={controlId("note")}>Note</Label>
          <p id={noteHintId} className="text-small text-muted-foreground">
            For library internal use
          </p>
        </div>
        <Textarea
          rows={2}
          className="min-h-16"
          value={values.note}
          readOnly={sending}
          onChange={(event) => {
            onChange("note", event.target.value);
          }}
          {...marks("note", [noteHintId])}
        />
        {message("note")}
      </div>

      <div className="col-span-4 flex items-center gap-4">
        <Button type="submit">{kind.submitLabel}</Button>
        {cancelTo !== undefined && (
          <Link
            to={cancelTo}
            className={buttonVariants({ variant: "outline" })}
          >
            Cancel
          </Link>
        )}
        {sending && (
          <p role="status" className="text-muted-foreground">
            {kind.sendingLine}
          </p>
        )}
      </div>
    </div>
  );
}
