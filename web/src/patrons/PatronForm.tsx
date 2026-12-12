import { patronLabels } from "./labels";
import {
  useEffect,
  useId,
  useRef,
  useState,
  type ReactNode,
  type Ref,
  type SyntheticEvent,
} from "react";
import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { FailureAlert } from "@/components/FailureAlert";
import { AlertDescription } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { SaveBlockedLine } from "@/components/FormParts";
import {
  changedFields,
  saveBlockedReason,
  shownProblems,
  type Problems,
} from "@/lib/saveButton";
import {
  countryChoices,
  focusAfterFailedAdd,
  formOrder,
  patronFormProblems,
  newPatronRequest,
  stateChoices,
  valuesAfterChange,
  type FocusAfterFailedAdd,
  type PatronField,
  type PatronFormValues,
} from "./addPatronForm";
import type { PatronGroup, PatronType, NewPatron } from "./answers";
import { usePatronFieldParts } from "./PatronFieldParts";

/**
 * The add patron form (brief 003, part 2, steps 1 to 7). It follows FE-007
 * (brief 015, part 2, step 6). The patron's page edits a patron with the same
 * fields in its own layout (brief 017, `PatronDetails`).
 */

/** The texts and behaviors of the add patron form. */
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
  /** Whether choosing a patron type sets Expiration date (brief 004, part 2, step 10). */
  patronTypeSetsExpiry: boolean;
}

/**
 * The patron form with its failure panel. It checks each field as staff change
 * it, enables its button only when it can save, sends it with `save`, and
 * shows the answer. After a success it calls `onSaved`, unless
 * staff have left the page meanwhile.
 */
export function PatronForm<Saved>({
  kind,
  initialValues,
  patronTypes,
  groups,
  beside,
  save,
  onSaved,
}: {
  kind: PatronFormKind;
  /** The values that the form starts with. */
  initialValues: () => PatronFormValues;
  patronTypes: PatronType[];
  groups: PatronGroup[];
  /**
   * What stands beside the fields, such as Add patron's portrait (brief 018,
   * part 2, step 1). It is told whether the form waits for its answer.
   */
  beside?: (sending: boolean) => ReactNode;
  save: (request: NewPatron) => Promise<Outcome<Saved>>;
  onSaved: (saved: Saved) => void;
}) {
  const [values, setValues] = useState<PatronFormValues>(initialValues);
  // The fields that staff have changed, which show their messages (FE-007).
  const [changedByStaff, setChangedByStaff] = useState<
    ReadonlySet<PatronField>
  >(() => new Set());
  // The answer of the last request that failed, and the field it names
  // (brief 003, part 2, steps 5 to 7).
  const [failure, setFailure] = useState<Failure | undefined>();
  const [invalidField, setInvalidField] = useState<PatronField | undefined>();
  const [sending, setSending] = useState(false);
  // A new object for each request, so that the same target can be focused again.
  const [focusRequest, setFocusRequest] = useState<
    FocusAfterFailedAdd | undefined
  >();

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

  // Runs after the panel is rendered, so that the control or the panel can
  // take the focus. After a failed request, the panel above the form is shown
  // first.
  useEffect(() => {
    if (focusRequest === undefined) {
      return;
    }
    window.scrollTo({ top: 0, behavior: "instant" });
    const focus = focusRequest;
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
    // Choosing a patron type, or changing Registration date, can also set
    // Expiration date from the membership length (brief 004, part 2,
    // step 10). Nothing changes while the form waits for an answer. A field
    // that the change sets counts as changed by staff, so that its message
    // shows.
    const next = valuesAfterChange(values, field, value, patronTypes, {
      sending: sendingNow.current,
      patronTypeSetsExpiry: kind.patronTypeSetsExpiry,
    });
    setValues(next);
    const touched = changedFields(formOrder, next, values);
    if (touched.size > 0) {
      setChangedByStaff((current) => new Set([...current, ...touched]));
    }
  }

  const problems = patronFormProblems(values);
  const blockedReason = saveBlockedReason({ kind: "add" }, problems);

  async function submit(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    // The button is disabled while the form cannot save, and then Enter in
    // a field does not submit the form either.
    if (sendingNow.current || blockedReason !== undefined) {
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
    setFocusRequest(focus);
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
        <div className="flex items-start gap-8">
          {beside?.(sending)}
          <div className="min-w-0 flex-1">
            <PatronFields
              kind={kind}
              values={values}
              problems={shownProblems(problems, changedByStaff, {
                kind: "add",
              })}
              invalidField={invalidField}
              blockedReason={blockedReason}
              sending={sending}
              patronTypes={patronTypes}
              groups={groups}
              onChange={change}
              register={(field) => (element) => {
                controls.current[field] = element;
              }}
            />
          </div>
        </div>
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
 * The fields of Add patron and its button, as the form's state says, in the
 * order of brief 003, part 2, step 1. While the form waits for an answer,
 * every field is read-only with its normal look (FE-007).
 */
export function PatronFields({
  kind,
  values,
  problems,
  invalidField,
  blockedReason,
  sending,
  patronTypes,
  groups,
  onChange,
  register,
}: {
  kind: PatronFormKind;
  values: PatronFormValues;
  /** The message that each field shows (FE-007). */
  problems: Problems<PatronField>;
  /** The field that the backend's answer named (brief 003, part 2, step 5). */
  invalidField: PatronField | undefined;
  /** Why the button is disabled, or `undefined` while it is enabled. */
  blockedReason: string | undefined;
  sending: boolean;
  patronTypes: PatronType[];
  groups: PatronGroup[];
  onChange: <Field extends PatronField>(
    field: Field,
    value: PatronFormValues[Field],
  ) => void;
  register: (field: PatronField) => (element: HTMLElement | null) => void;
}) {
  const blockedLineId = useId();
  const parts = usePatronFieldParts({
    values,
    problems,
    invalidField,
    changed: new Set(),
    // A new patron has no stored state or country to keep.
    stored: { state: "", country: "" },
    readOnly: sending,
    patronTypes,
    groups,
    showsEnrolmentFee: kind.showsEnrolmentFee,
    onChange,
    register,
  });

  // As many columns as fit, each at least 190px wide, filled row by row in
  // the order of brief 003, part 2, step 1 (brief 015, part 2, step 2).
  return (
    <div className="grid grid-cols-[repeat(auto-fill,minmax(190px,1fr))] items-start gap-x-6 gap-y-2.5">
      {parts.text("firstName", patronLabels.firstName, true)}
      {parts.text("lastName", patronLabels.lastName, true)}
      {parts.text("chineseName", patronLabels.chineseName, false)}
      {parts.date("dateEnrolled", patronLabels.dateEnrolled)}
      {parts.date("expiryDate", patronLabels.expiryDate)}
      {parts.patronType()}
      {parts.group()}
      {parts.gender()}
      {parts.text("ic", patronLabels.ic, true)}
      {parts.text("mobile", patronLabels.mobile, true)}
      {parts.text("email", patronLabels.email, false)}

      <div className="col-span-full grid grid-cols-[repeat(auto-fill,minmax(190px,1fr))] gap-x-6 gap-y-2.5">
        {parts.text(
          "addressLine1",
          patronLabels.addressLine1,
          false,
          "col-span-2",
        )}
        {parts.text(
          "addressLine2",
          patronLabels.addressLine2,
          false,
          "col-span-2",
        )}
        {/* City starts the row below the two address lines. */}
        {parts.text("city", patronLabels.city, false, "col-start-1")}
        {parts.choice("state", patronLabels.state, stateChoices)}
        {parts.text("postcode", patronLabels.postcode, false)}
        {parts.choice("country", patronLabels.country, countryChoices)}
      </div>

      {parts.note("col-span-full")}

      <div className="col-span-full flex items-center gap-4">
        <Button
          type="submit"
          disabled={blockedReason !== undefined}
          aria-describedby={
            blockedReason === undefined ? undefined : blockedLineId
          }
        >
          {kind.submitLabel}
        </Button>
        <SaveBlockedLine id={blockedLineId} reason={blockedReason} />
        {sending && (
          <p role="status" className="text-muted-foreground">
            {kind.sendingLine}
          </p>
        )}
      </div>
    </div>
  );
}
