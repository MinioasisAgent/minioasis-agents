import {
  useEffect,
  useId,
  useLayoutEffect,
  useRef,
  useState,
  type SyntheticEvent,
  type ReactNode,
} from "react";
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
  failurePanelClearance,
  failurePanelTop,
  scrollToReveal,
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

  let content: ReactNode;
  if (lists === undefined) {
    content = (
      <p role="status" className="text-muted-foreground">
        Loading…
      </p>
    );
  } else if (lists.kind === "failed") {
    content = (
      <div className="flex flex-col items-start gap-4">
        <FailureAlert failure={lists.failure} />
        <Button variant="outline" onClick={tryAgain}>
          Try again
        </Button>
      </div>
    );
  } else if (lists.kind === "empty") {
    content = (
      <Alert>
        <AlertTitle>{lists.message}</AlertTitle>
      </Alert>
    );
  } else {
    content = (
      <AddMemberForm memberTypes={lists.memberTypes} groups={lists.groups} />
    );
  }

  return (
    <div className="flex max-w-xl flex-col gap-6">
      <h1 className="text-page-title">Add member</h1>
      {content}
    </div>
  );
}

/** Where the focus goes next: an empty required field (step 3), or the place that a failed add chose. */
type FocusRequest =
  | { kind: "empty"; field: MemberField }
  | { kind: "failed-add"; focus: FocusAfterFailedAdd };

/** The CSS property that holds the room a control needs above it while a failure panel shows. */
const clearanceProperty = "--failure-panel-clearance";

const mayHaveBeenAdded =
  "The member may have been added. Choose Add member again. If the answer is then IC already registered, a member with this IC is in Koha. Ask the maintainer to check that record.";

function AddMemberForm({
  memberTypes,
  groups,
}: {
  memberTypes: MemberType[];
  groups: MemberGroup[];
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
  const formArea = useRef<HTMLDivElement>(null);
  const mounted = useRef(false);

  useEffect(() => {
    mounted.current = true;
    return () => {
      mounted.current = false;
    };
  }, []);

  // While a failure panel shows, it stays at the top of the visible area, and
  // every control keeps a scroll margin of the panel's height, so that the
  // browser never scrolls a focused control under the panel.
  useLayoutEffect(() => {
    const panel = failurePanel.current;
    const area = formArea.current;
    if (panel === null || area === null) {
      return;
    }
    const measure = () => {
      area.style.setProperty(
        clearanceProperty,
        `${String(failurePanelClearance(panel.offsetHeight))}px`,
      );
    };
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(panel);
    return () => {
      observer.disconnect();
      area.style.removeProperty(clearanceProperty);
    };
  }, [failure]);

  // Runs after the form is enabled again and the panel is rendered, so that
  // the control or the panel can take the focus. A focused control is then
  // scrolled wholly into view below the panel, because the browser scrolls
  // only the caret of a text control into view. The panel itself is in view,
  // at the top.
  useEffect(() => {
    if (focusRequest === undefined) {
      return;
    }
    let field: MemberField;
    if (focusRequest.kind === "empty") {
      field = focusRequest.field;
    } else if (focusRequest.focus.kind === "field") {
      field = focusRequest.focus.field;
    } else {
      failurePanel.current?.focus({ preventScroll: true });
      return;
    }
    const control = controls.current[field];
    if (control === null || control === undefined) {
      return;
    }
    control.focus();
    const panel = failurePanel.current;
    const topClearance =
      panel === null ? 0 : failurePanelClearance(panel.offsetHeight);
    const distance = scrollToReveal(
      control.getBoundingClientRect(),
      topClearance,
      window.innerHeight,
    );
    if (distance !== 0) {
      window.scrollBy({ top: distance, behavior: "instant" });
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
    <div className="flex flex-col gap-1.5">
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
    <div className="flex flex-col gap-1.5">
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
    <div ref={formArea} className="flex flex-col gap-6">
      {failure !== undefined && (
        <FailureAlert
          ref={failurePanel}
          tabIndex={-1}
          failure={failure}
          className="sticky z-10"
          style={{ top: failurePanelTop }}
        >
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
        <fieldset
          disabled={sending}
          className="flex flex-col gap-4 **:scroll-mt-(--failure-panel-clearance)"
        >
          {textField("firstName", "First name", true)}
          {textField("lastName", "Last name", true)}
          {textField("chineseName", "Chinese name", false)}
          {dateField("dateEnrolled", "Date Enrolled")}
          {dateField("expiryDate", "Expiry Date")}

          <div className="flex flex-col gap-1.5">
            <Label htmlFor={controlId("memberTypeId")}>Member type</Label>
            <NativeSelect
              value={values.memberTypeId}
              onChange={(event) => {
                change("memberTypeId", event.target.value);
              }}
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

          <div className="flex flex-col gap-1.5">
            <Label htmlFor={controlId("groupId")}>Group</Label>
            <NativeSelect
              value={values.groupId}
              onChange={(event) => {
                change("groupId", event.target.value);
              }}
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

          <div className="flex flex-col gap-1.5">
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

          <fieldset className="flex flex-col gap-3">
            <legend className="mb-1.5 text-label">Address</legend>
            <Input
              type="text"
              aria-label="Address line 1"
              value={values.addressLine1}
              onChange={(event) => {
                change("addressLine1", event.target.value);
              }}
              {...marks("addressLine1")}
            />
            <Input
              type="text"
              aria-label="Address line 2"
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

          <div className="flex flex-col gap-1.5">
            <Label htmlFor={controlId("note")}>Note</Label>
            <Textarea
              rows={3}
              value={values.note}
              onChange={(event) => {
                change("note", event.target.value);
              }}
              {...marks("note", [noteHintId])}
            />
            <p id={noteHintId} className="text-small text-muted-foreground">
              For library internal use
            </p>
          </div>

          <div className="flex items-center gap-4">
            <Button type="submit" disabled={sending}>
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
