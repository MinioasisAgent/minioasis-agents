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
import { failureAfterCheckStop, type Problems } from "@/members/addMemberForm";
import { changesSavedState } from "@/members/editMember";
import { SaveFailure } from "@/members/MemberForm";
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
  firstTitleProblem,
  newTitleRequest,
  titleFieldOfFailure,
  titleFormProblems,
  type TitleFormField,
  type TitleFormValues,
} from "./titleForm";

/**
 * The edit title form (brief 014, part 2, steps 1 to 3): the title's fields
 * of brief 013, filled in with the title's values, without Cover photo and
 * without Copies.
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
  const [values, setValues] = useState<TitleFormValues>(() =>
    formValuesOfTitle(title),
  );
  const [pressed, setPressed] = useState(false);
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
    if (sendingNow.current) {
      return;
    }

    setPressed(true);
    const first = firstTitleProblem(values, titleFormProblems(values));
    if (first !== undefined) {
      setFailure(failureAfterCheckStop(failure));
      setInvalidField(undefined);
      setFocusRequest({ kind: "field", field: first });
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

  const problems: Problems<TitleFormField> = pressed
    ? titleFormProblems(values)
    : {};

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
          kit={titleFieldKit({ formId, problems, invalidField, controls })}
          values={values}
          sending={sending}
          materialTypes={choices.materialTypes}
          languages={choices.languages}
          bindings={choices.bindings}
          onChange={(field, value) => {
            // What is on screen while the form waits is what was sent.
            if (!sendingNow.current) {
              setValues((current) => ({ ...current, [field]: value }));
            }
          }}
        />

        <div className="flex items-center gap-4">
          <Button type="submit">{sending ? "Saving…" : "Save changes"}</Button>
          <Link
            to={titlePage}
            className={buttonVariants({ variant: "outline" })}
          >
            Cancel
          </Link>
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
