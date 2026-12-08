import { useEffect, useId, useRef, useState, type SyntheticEvent } from "react";
import { useNavigate } from "react-router";
import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import { FailureAlert } from "@/components/FailureAlert";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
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
  emptyForm,
  failureAfterCheckStop,
  firstProblemField,
  focusAfterFailedAdd,
  formListsState,
  formOrder,
  localDate,
  memberFormProblems,
  newMemberRequest,
  valuesAfterChange,
  type FocusAfterFailedAdd,
  type FormListsState,
  type MemberField,
  type MemberFormValues,
  type Problems,
} from "@/members/addMemberForm";
import type { MemberGroup, MemberType } from "@/members/answers";
import { formatFee } from "@/members/display";
import { addMember, loadMemberLists } from "@/members/memberApi";
import { memberAddedState } from "@/members/memberAdded";

/** The add member page, `/members/new` (brief 003, part 2, steps 1 to 7, and brief 005, part 2). */
export function AddMemberPage() {
  const [attempt, setAttempt] = useState(0);
  const [lists, setLists] = useState<FormListsState | undefined>(undefined);

  useEffect(() => {
    const controller = new AbortController();
    void loadMemberLists(controller.signal).then(([memberTypes, groups]) => {
      if (!controller.signal.aborted) {
        setLists(formListsState(memberTypes, groups));
      }
    });
    return () => {
      controller.abort();
    };
  }, [attempt]);

  function tryAgain() {
    setLists(undefined);
    setAttempt((count) => count + 1);
  }

  return (
    <div className="flex max-w-7xl flex-col gap-4">
      <h1 className="text-page-title">Add member</h1>
      <AddMemberContent lists={lists} onTryAgain={tryAgain} />
    </div>
  );
}

/**
 * What the page shows for the state of its two lists. The form keeps its place
 * in the tree while the lists load, fail, and load again, so that what staff
 * typed meanwhile stays.
 */
export function AddMemberContent({
  lists,
  onTryAgain,
}: {
  lists: FormListsState | undefined;
  onTryAgain: () => void;
}) {
  if (lists?.kind === "empty") {
    return (
      <Alert>
        <AlertTitle>{lists.message}</AlertTitle>
      </Alert>
    );
  }

  // The form is drawn at once. Until both lists arrive, its two lists hold
  // only their placeholder, and count as empty when staff choose Add member
  // (brief 005, part 2, step 5); what staff type meanwhile stays.
  const ready = lists?.kind === "ready" ? lists : undefined;
  return (
    <>
      {lists?.kind === "failed" && (
        <div className="flex flex-col items-start gap-4">
          <FailureAlert failure={lists.failure} />
          <Button variant="outline" onClick={onTryAgain}>
            Try again
          </Button>
        </div>
      )}
      <AddMemberForm
        memberTypes={ready?.memberTypes ?? []}
        groups={ready?.groups ?? []}
      />
    </>
  );
}

/** Where the focus goes next: the first field that fails a check (brief 005), or the place that a failed add chose. */
type FocusRequest =
  | { kind: "check"; field: MemberField }
  | { kind: "failed-add"; focus: FocusAfterFailedAdd };

/** Marks the element that holds a field's label, control, and message. */
const fieldAttribute = "data-member-field";

// Brief 003, part 2, step 7, as brief 006, part 2, step 9, changed it.
const mayHaveBeenAdded =
  "The member may have been added. Before you choose Add member again, search for the IC in Find member. If the member is listed, the add worked: do not add again, and tell the maintainer to check the enrolment fee. If not, choose Add member again.";

function AddMemberForm({
  memberTypes,
  groups,
}: {
  memberTypes: MemberType[];
  groups: MemberGroup[];
}) {
  const navigate = useNavigate();
  const [values, setValues] = useState<MemberFormValues>(() =>
    emptyForm(localDate(new Date())),
  );
  // Whether staff have pressed "Add member". From then on, the whole form is
  // checked on every change (brief 005, part 2, step 4).
  const [pressed, setPressed] = useState(false);
  // The answer of the last add that failed, and the field it names (steps 5 to 7).
  const [failure, setFailure] = useState<Failure | undefined>();
  const [invalidField, setInvalidField] = useState<MemberField | undefined>();
  const [sending, setSending] = useState(false);
  // A new object for each request, so that the same target can be focused again.
  const [focusRequest, setFocusRequest] = useState<FocusRequest | undefined>();

  const controls = useRef<Partial<Record<MemberField, HTMLElement | null>>>({});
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
    // After a failed add, the panel above the form is shown first.
    window.scrollTo({ top: 0, behavior: "instant" });
    const { focus } = focusRequest;
    if (focus.kind === "field") {
      controls.current[focus.field]?.focus({ preventScroll: true });
    } else {
      failurePanel.current?.focus({ preventScroll: true });
    }
  }, [focusRequest]);

  function change<Field extends MemberField>(
    field: Field,
    value: MemberFormValues[Field],
  ) {
    // Choosing a member type, or changing Date Enrolled, can also set Expiry
    // Date from the membership length (brief 004, part 2, step 10). Nothing
    // changes while the form waits for an answer.
    const sendingAtChange = sendingNow.current;
    setValues((current) =>
      valuesAfterChange(current, field, value, memberTypes, sendingAtChange),
    );
  }

  async function submit(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    if (sendingNow.current) {
      return;
    }

    setPressed(true);
    const first = firstProblemField(formOrder, memberFormProblems(values));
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

    const outcome = await addMember(newMemberRequest(values));
    sendingNow.current = false;
    if (!mounted.current) {
      return;
    }

    if (outcome.ok) {
      void navigate(`/members/${encodeURIComponent(outcome.data.id)}`, {
        state: memberAddedState(outcome.data),
      });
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
        <FailureAlert ref={failurePanel} tabIndex={-1} failure={failure}>
          {isServerFailureOrNoAnswer(failure) && (
            <AlertDescription>{mayHaveBeenAdded}</AlertDescription>
          )}
        </FailureAlert>
      )}

      <form
        noValidate
        aria-label="Add member"
        onSubmit={(event) => void submit(event)}
      >
        <AddMemberFields
          values={values}
          problems={pressed ? memberFormProblems(values) : {}}
          invalidField={invalidField}
          sending={sending}
          memberTypes={memberTypes}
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
 * The fields of the add member form and its button, as the form's state says.
 * While the form waits for an answer, every field is read-only with its normal
 * look, and nothing is disabled (brief 005, part 2, steps 1 and 6).
 */
export function AddMemberFields({
  values,
  problems,
  invalidField,
  sending,
  memberTypes,
  groups,
  onChange,
  register,
}: {
  values: MemberFormValues;
  /** The message of each field that fails a check (brief 005, part 3). */
  problems: Problems<MemberField>;
  /** The field that the backend's answer named (brief 003, part 2, step 5). */
  invalidField: MemberField | undefined;
  sending: boolean;
  memberTypes: MemberType[];
  groups: MemberGroup[];
  onChange: <Field extends MemberField>(
    field: Field,
    value: MemberFormValues[Field],
  ) => void;
  register: (field: MemberField) => (element: HTMLElement | null) => void;
}) {
  const formId = useId();
  const controlId = (field: MemberField) => `${formId}-${field}`;
  const messageId = (field: MemberField) => `${formId}-${field}-message`;
  const isInvalid = (field: MemberField) =>
    problems[field] !== undefined || field === invalidField ? true : undefined;
  /** The props that mark a control: invalid, and described by its message. */
  const marks = (field: MemberField, described: string[] = []) => {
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
  const message = (field: MemberField) =>
    problems[field] === undefined ? null : (
      <p id={messageId(field)} className="text-small text-destructive">
        {problems[field]}
      </p>
    );

  const textField = (field: MemberField, label: string, required: boolean) => (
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

  const fee = chosenFee(memberTypes, values.memberTypeId);
  const genderLabelId = `${formId}-gender-label`;
  const noteHintId = `${formId}-note-hint`;

  // Four columns, filled row by row in the order of brief 003, part 2, step 1,
  // so that the whole form fits a full-size screen.
  return (
    <div className="grid grid-cols-4 items-start gap-x-6 gap-y-2.5">
      {textField("firstName", "First name", true)}
      {textField("lastName", "Last name", true)}
      {textField("chineseName", "Chinese name", false)}
      {dateField("dateEnrolled", "Date Enrolled")}
      {dateField("expiryDate", "Expiry Date")}

      <div
        className="flex flex-col gap-1.5"
        {...{ [fieldAttribute]: "memberTypeId" }}
      >
        <Label htmlFor={controlId("memberTypeId")}>Member type</Label>
        {/* Until the lists arrive, each list holds only its placeholder
            (brief 005, part 2, step 5). A select has no read-only state: a
            change while the form waits is ignored. */}
        <NativeSelect
          value={values.memberTypeId}
          onChange={(event) => {
            onChange("memberTypeId", event.target.value);
          }}
          aria-readonly={sending || undefined}
          aria-required
          {...marks("memberTypeId")}
        >
          <NativeSelectOption value="">Choose a member type</NativeSelectOption>
          {memberTypes.map((type) => (
            <NativeSelectOption key={type.id} value={type.id}>
              {type.name}
            </NativeSelectOption>
          ))}
        </NativeSelect>
        {message("memberTypeId")}
        {fee !== undefined && (
          <div role="status" className="flex flex-col gap-0.5">
            <p className="text-body">Enrolment fee: {formatFee(fee)}</p>
            {fee > 0 && (
              <p className="text-body text-muted-foreground">
                Collect this fee from the member. Add member records it as paid.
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
        <Button type="submit">Add member</Button>
        {sending && (
          <p role="status" className="text-muted-foreground">
            Adding the member…
          </p>
        )}
      </div>
    </div>
  );
}
