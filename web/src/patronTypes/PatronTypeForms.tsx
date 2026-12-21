import type { PatronType } from "@/patrons/answers";
import { formatFee } from "@/patrons/display";
import { PatronTypeForm } from "./PatronTypeForm";
import { addPatronType, setPatronTypeLimits } from "./patronTypeApi";
import {
  addFields,
  changeFieldsOf,
  emptyAddValues,
  fineCapNote,
  fineCapNotice,
  fieldLabels,
  limitsOf,
  limitValuesOf,
  newPatronTypeOf,
  shownAmount,
  shownMembership,
} from "./patronTypes";

/** What both forms take from the page. */
export interface FormHandlers {
  busy: boolean;
  onBusyChange: (busy: boolean) => void;
  onSent: () => void;
  onSaved: () => void;
}

/** Brief 004, part 2, steps 3 to 6, with the notes of brief 028, part 2, step 3, and brief 051, part 2, step 3. */
export function AddPatronTypeForm(handlers: FormHandlers) {
  return (
    <PatronTypeForm
      {...handlers}
      title="Add patron type"
      edits={false}
      fields={addFields}
      initialValues={emptyAddValues()}
      submitLabel="Add"
      send={(values) => addPatronType(newPatronTypeOf(values))}
      unknownOutcomeText="The patron type may have been added. Close this form and look at the list. If the type is there with values that are not set, wait one minute, then choose Change and set them."
      noteBelowForm={
        <>
          <p className="text-body text-muted-foreground">
            The name, the enrolment fee, the deposit, the membership length, and
            the fine per day cannot be changed later, and a patron type cannot
            be deleted.
          </p>
          <p className="text-body text-muted-foreground">{fineCapNote}</p>
        </>
      }
    />
  );
}

/**
 * Brief 004, part 2, steps 7 to 9, as brief 028, part 2, step 4, changes
 * them: a fine per day that is set is shown with the name and cannot be
 * changed. The deposit is shown and cannot be changed, as the enrolment fee
 * (brief 030, part 2, step 1). Brief 051, part 2, steps 2 and 3, adds the
 * note on the fine cap and a Save that sets a cap that is not up to date.
 */
export function ChangePatronTypeForm({
  type,
  ...handlers
}: FormHandlers & { type: PatronType }) {
  return (
    <PatronTypeForm
      {...handlers}
      title="Change patron type"
      edits
      fields={changeFieldsOf(type)}
      initialValues={limitValuesOf(type)}
      submitLabel="Save"
      // A type whose fine cap in Koha is not up to date can be saved
      // although no field has changed, so that the save sets the cap: an
      // exception to FE-007 (brief 051, part 2, step 2).
      savesUnchanged={fineCapNotice(type) !== undefined}
      send={(values) => setPatronTypeLimits(type.id, limitsOf(values))}
      unknownOutcomeText="The change may have been saved in part. Wait one minute, then choose Save again."
      beforeFields={
        <div className="flex flex-col gap-2">
          <dl className="grid grid-cols-[max-content_1fr] gap-x-4 gap-y-1 text-body">
            <dt className="text-label">{fieldLabels.name}</dt>
            <dd>{type.name}</dd>
            <dt className="text-label">{fieldLabels.enrolmentFee}</dt>
            <dd>{formatFee(type.enrolmentFee)}</dd>
            <dt className="text-label">{fieldLabels.deposit}</dt>
            <dd>{shownAmount(type.deposit)}</dd>
            <dt className="text-label">{fieldLabels.membershipMonths}</dt>
            <dd>{shownMembership(type.membershipMonths)}</dd>
            {type.finePerDay !== null && (
              <>
                <dt className="text-label">{fieldLabels.finePerDay}</dt>
                <dd>{formatFee(type.finePerDay)}</dd>
              </>
            )}
          </dl>
          <p className="text-body text-muted-foreground">
            These values cannot be changed here.
          </p>
        </div>
      }
      noteAboveSubmit={
        <p className="text-body text-muted-foreground">
          A change to the loan days or the renewal days applies to loans and
          renewals that are made after it. Loans that exist keep their due date.
        </p>
      }
      noteBelowForm={
        <p className="text-body text-muted-foreground">{fineCapNote}</p>
      }
    />
  );
}
