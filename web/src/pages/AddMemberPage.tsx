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
  failureAfterEmptyFieldStop,
  focusAfterFailedAdd,
  firstEmptyRequiredField,
  formListsState,
  localDate,
  newMemberRequest,
  requiredMessage,
  type FocusAfterFailedAdd,
  type FormListsState,
  type MemberField,
  type MemberFormValues,
} from "@/members/addMemberForm";
import type { MemberGroup, MemberType } from "@/members/answers";
import { formatFee } from "@/members/display";
import { addMember, loadMemberLists } from "@/members/memberApi";
import { memberAddedState } from "@/members/memberAdded";
import { withMembershipExpiry } from "@/members/membershipExpiry";

/** The add member page, `/members/new` (brief 003, part 2, steps 1 to 7). */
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

  // The form is drawn at once. Until both lists arrive, its two lists are
  // empty and it cannot be sent; what staff type meanwhile stays.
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
        listsLoaded={ready !== undefined}
      />
    </>
  );
}

/** Where the focus goes next: an empty required field (step 3), or the place that a failed add chose. */
type FocusRequest =
  | { kind: "empty"; field: MemberField }
  | { kind: "failed-add"; focus: FocusAfterFailedAdd };

/** Marks the element that holds a field's label, control, and message. */
const fieldAttribute = "data-member-field";

// Brief 003, part 2, step 7, as brief 006, part 2, step 9, changed it.
const mayHaveBeenAdded =
  "The member may have been added. Before you choose Add member again, search for the IC in Find member. If the member is listed, the add worked: do not add again, and tell the maintainer to check the enrolment fee. If not, choose Add member again.";

function AddMemberForm({
  memberTypes,
  groups,
  listsLoaded,
}: {
  memberTypes: MemberType[];
  groups: MemberGroup[];
  listsLoaded: boolean;
}) {
  const navigate = useNavigate();
  const formId = useId();
  const [values, setValues] = useState<MemberFormValues>(() =>
    emptyForm(localDate(new Date())),
  );
  // The first empty required field, which shows "This field is required." (step 3).
  const [emptyField, setEmptyField] = useState<MemberField | undefined>();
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

  // Runs after the form is enabled again and the panel is rendered, so that
  // the control or the panel can take the focus. The form fits a full-size
  // screen; in a lower window the page scrolls as follows.
  useEffect(() => {
    if (focusRequest === undefined) {
      return;
    }
    if (focusRequest.kind === "empty") {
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
    // Date from the membership length (brief 004, part 2, step 10).
    setValues((current) =>
      withMembershipExpiry({ ...current, [field]: value }, field, memberTypes),
    );
    const next = withMembershipExpiry(
      { ...values, [field]: value },
      field,
      memberTypes,
    );
    if (emptyField !== undefined && next[emptyField] !== "") {
      setEmptyField(undefined);
    }
  }

  async function submit(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    if (sendingNow.current) {
      return;
    }

    const empty = firstEmptyRequiredField(values);
    if (empty !== undefined) {
      setFailure(failureAfterEmptyFieldStop(failure));
      setInvalidField(undefined);
      setEmptyField(empty);
      setFocusRequest({ kind: "empty", field: empty });
      return;
    }

    sendingNow.current = true;
    setEmptyField(undefined);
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

  const controlId = (field: MemberField) => `${formId}-${field}`;
  const messageId = (field: MemberField) => `${formId}-${field}-message`;
  const register = (field: MemberField) => (element: HTMLElement | null) => {
    controls.current[field] = element;
  };
  /** The props that mark a control: invalid, and described by its message. */
  const marks = (field: MemberField, described: string[] = []) => {
    const isEmpty = field === emptyField;
    const describedBy = [...described, ...(isEmpty ? [messageId(field)] : [])];
    return {
      id: controlId(field),
      ref: register(field),
      "aria-invalid": isEmpty || field === invalidField ? true : undefined,
      "aria-describedby":
        describedBy.length > 0 ? describedBy.join(" ") : undefined,
    };
  };
  const requiredMark = (field: MemberField) =>
    field === emptyField ? (
      <p id={messageId(field)} className="text-small text-destructive">
        {requiredMessage}
      </p>
    ) : null;

  const textField = (field: MemberField, label: string, required: boolean) => (
    <div className="flex flex-col gap-1.5" {...{ [fieldAttribute]: field }}>
      <Label htmlFor={controlId(field)}>{label}</Label>
      <Input
        type="text"
        value={values[field]}
        onChange={(event) => {
          change(field, event.target.value);
        }}
        aria-required={required || undefined}
        {...marks(field)}
      />
      {requiredMark(field)}
    </div>
  );

  const dateField = (field: "dateEnrolled" | "expiryDate", label: string) => (
    <div className="flex flex-col gap-1.5" {...{ [fieldAttribute]: field }}>
      <Label htmlFor={controlId(field)}>{label}</Label>
      <Input
        type="date"
        value={values[field]}
        onChange={(event) => {
          change(field, event.target.value);
        }}
        aria-required
        {...marks(field)}
      />
      {requiredMark(field)}
    </div>
  );

  const fee = chosenFee(memberTypes, values.memberTypeId);
  const genderLabelId = `${formId}-gender-label`;
  const noteHintId = `${formId}-note-hint`;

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
        {/* Four columns, filled row by row in the order of brief 003, part 2,
            step 1, so that the whole form fits a full-size screen. */}
        <fieldset
          disabled={sending}
          className="grid grid-cols-4 items-start gap-x-6 gap-y-2.5"
        >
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
            <NativeSelect
              value={values.memberTypeId}
              onChange={(event) => {
                change("memberTypeId", event.target.value);
              }}
              disabled={!listsLoaded}
              aria-required
              {...marks("memberTypeId")}
            >
              <NativeSelectOption value="">
                Choose a member type
              </NativeSelectOption>
              {memberTypes.map((type) => (
                <NativeSelectOption key={type.id} value={type.id}>
                  {type.name}
                </NativeSelectOption>
              ))}
            </NativeSelect>
            {requiredMark("memberTypeId")}
            {fee !== undefined && (
              <div role="status" className="flex flex-col gap-0.5">
                <p className="text-body">Enrolment fee: {formatFee(fee)}</p>
                {fee > 0 && (
                  <p className="text-body text-muted-foreground">
                    Collect this fee from the member. Add member records it as
                    paid.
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
                change("groupId", event.target.value);
              }}
              disabled={!listsLoaded}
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
            {requiredMark("groupId")}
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
                  change("gender", value);
                }
              }}
              disabled={sending}
              aria-labelledby={genderLabelId}
              aria-required
              aria-invalid={
                emptyField === "gender" || invalidField === "gender"
                  ? true
                  : undefined
              }
              aria-describedby={
                emptyField === "gender" ? messageId("gender") : undefined
              }
              className="flex gap-6"
            >
              <Label className="cursor-pointer font-normal">
                <RadioGroupItem
                  value="male"
                  ref={register("gender")}
                  aria-invalid={
                    emptyField === "gender" || invalidField === "gender"
                      ? true
                      : undefined
                  }
                />
                Male
              </Label>
              <Label className="cursor-pointer font-normal">
                <RadioGroupItem
                  value="female"
                  aria-invalid={
                    emptyField === "gender" || invalidField === "gender"
                      ? true
                      : undefined
                  }
                />
                Female
              </Label>
            </RadioGroup>
            {requiredMark("gender")}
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
              onChange={(event) => {
                change("addressLine1", event.target.value);
              }}
              {...marks("addressLine1")}
            />
            <Input
              type="text"
              aria-label="Address line 2"
              className="col-span-2"
              value={values.addressLine2}
              onChange={(event) => {
                change("addressLine2", event.target.value);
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
              onChange={(event) => {
                change("note", event.target.value);
              }}
              {...marks("note", [noteHintId])}
            />
          </div>

          <div className="col-span-4 flex items-center gap-4">
            <Button type="submit" disabled={sending || !listsLoaded}>
              Add member
            </Button>
            {sending && (
              <p role="status" className="text-muted-foreground">
                Adding the member…
              </p>
            )}
          </div>
        </fieldset>
      </form>
    </div>
  );
}
