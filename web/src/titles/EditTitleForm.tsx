import {
  useEffect,
  useId,
  useRef,
  useState,
  type Ref,
  type SyntheticEvent,
} from "react";
import { Link, useNavigate } from "react-router";
import type { Failure } from "@/api/failure";
import { Button, buttonVariants } from "@/components/ui/button";
import { SaveBlockedLine } from "@/components/FormParts";
import {
  changedFields,
  saveBlockedReason,
  shownProblems,
  type FormKind,
} from "@/lib/saveButton";
import { changesSavedState } from "@/patrons/editPatron";
import { SaveFailure } from "@/patrons/PatronForm";
import type { TitleRecord } from "./answers";
import {
  changesMayNotHaveBeenSavedText,
  formValuesOfTitle,
  type EditTitleChoices,
} from "./editTitle";
import { updateTitle } from "./titleApi";
import {
  TitleFields,
  titleFieldKit,
  useTitleFocus,
  type FocusRequest,
} from "./TitleFields";
import {
  comparableTitleValues,
  newTitleRequest,
  titleFieldOfFailure,
  titleFieldOrder,
  titleFormProblems,
  type TitleFormField,
  type TitleFormValues,
} from "./titleForm";

/**
 * The edit title form (brief 014, part 2, steps 1 to 3): the title's fields
 * of brief 013, filled in with the title's values, without Cover photo and
 * without Copies. It follows FE-007 (brief 015, part 2, step 6).
 */
export function EditTitleForm({
  title,
  choices,
}: {
  title: TitleRecord;
  choices: EditTitleChoices;
}) {
  const navigate = useNavigate();
  const formId = useId();
  const titlePage = `/titles/${encodeURIComponent(title.id)}`;
  const [saved] = useState<TitleFormValues>(() => formValuesOfTitle(title));
  const [values, setValues] = useState<TitleFormValues>(saved);
  // The fields that staff have changed, which show their messages (FE-007).
  const [changedByStaff, setChangedByStaff] = useState<
    ReadonlySet<TitleFormField>
  >(() => new Set());
  const [failure, setFailure] = useState<Failure | undefined>();
  const [invalidField, setInvalidField] = useState<
    TitleFormField | undefined
  >();
  const [sending, setSending] = useState(false);
  // A new object for each request, so that the same target can be focused again.
  const [focusRequest, setFocusRequest] = useState<FocusRequest | undefined>();
  const controls = useRef<Partial<Record<TitleFormField, HTMLElement | null>>>(
    {},
  );
  // Set at once, before React renders, so that one press is one save (FE-007).
  const sendingNow = useRef(false);
  const failurePanel = useRef<HTMLDivElement>(null);
  const mounted = useRef(false);

  useEffect(() => {
    mounted.current = true;
    return () => {
      mounted.current = false;
    };
  }, []);

  useTitleFocus(focusRequest, controls, failurePanel);

  async function submit(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    // The button is disabled while the form cannot save, and then Enter in
    // a field does not submit the form either.
    if (sendingNow.current || blockedReason !== undefined) {
      return;
    }

    sendingNow.current = true;
    setSending(true);
    setFailure(undefined);
    setInvalidField(undefined);
    const outcome = await updateTitle(title.id, newTitleRequest(values));
    if (!mounted.current) {
      return;
    }

    if (outcome.ok) {
      // The form stays read-only until the title's page opens.
      void navigate(titlePage, { state: changesSavedState });
      return;
    }
    sendingNow.current = false;
    setSending(false);
    setFailure(outcome.failure);
    const field = titleFieldOfFailure(outcome.failure);
    setInvalidField(field);
    setFocusRequest({ kind: "after-failure", field });
  }

  const allProblems = titleFormProblems(values, saved);
  const changed = changedFields(
    titleFieldOrder,
    comparableTitleValues(values),
    comparableTitleValues(saved),
  );
  const formKind: FormKind = { kind: "edit", changed: changed.size > 0 };
  const blockedReason = saveBlockedReason(formKind, allProblems);
  const problems = shownProblems(allProblems, changedByStaff, formKind);
  const blockedLineId = `${formId}-blocked`;

  return (
    <div className="flex flex-col gap-4">
      {failure !== undefined && (
        <EditTitleFailure ref={failurePanel} failure={failure} />
      )}

      <form
        noValidate
        aria-label="Edit title"
        onSubmit={(event) => void submit(event)}
        className="flex flex-col gap-6"
      >
        <TitleFields
          kit={titleFieldKit({
            formId,
            problems,
            invalidField,
            changed,
            controls,
          })}
          values={values}
          sending={sending}
          materialTypes={choices.materialTypes}
          languages={choices.languages}
          bindings={choices.bindings}
          held={title}
          onChange={(field, value) => {
            // What is on screen while the form waits is what was sent.
            if (!sendingNow.current) {
              setValues((current) => ({ ...current, [field]: value }));
              setChangedByStaff((current) => new Set([...current, field]));
            }
          }}
        />

        <div className="flex items-center gap-4">
          <Button
            type="submit"
            disabled={blockedReason !== undefined}
            aria-describedby={
              blockedReason === undefined ? undefined : blockedLineId
            }
          >
            {sending ? "Saving…" : "Save changes"}
          </Button>
          <Link
            to={titlePage}
            className={buttonVariants({ variant: "outline" })}
          >
            Cancel
          </Link>
          <SaveBlockedLine id={blockedLineId} reason={blockedReason} />
        </div>
      </form>
    </div>
  );
}

/**
 * The failure of the last save, above the form (step 3). After a server
 * failure or no usable answer, a line says that saving again is safe.
 */
export function EditTitleFailure({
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
      afterServerFailure={changesMayNotHaveBeenSavedText}
    />
  );
}
