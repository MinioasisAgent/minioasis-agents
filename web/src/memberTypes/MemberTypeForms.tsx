import { api } from "@/api/api";
import { settle } from "@/failure/failure";
import { MemberTypeForm } from "./MemberTypeForm";
import {
  addFields,
  emptyAddValues,
  formatAmount,
  limitFields,
  limitsOf,
  limitValuesOf,
  newMemberTypeOf,
  shownCount,
  type MemberType,
} from "./memberTypes";

/** What both forms take from the page. */
export interface FormHandlers {
  busy: boolean;
  onBusyChange: (busy: boolean) => void;
  onSent: () => void;
  onSaved: () => void;
}

/** Brief 004, part 2, steps 3 to 6. */
export function AddMemberTypeForm(handlers: FormHandlers) {
  return (
    <MemberTypeForm
      {...handlers}
      title="Add member type"
      fields={addFields}
      initialValues={emptyAddValues()}
      submitLabel="Add"
      send={(values) =>
        settle(() =>
          api.POST("/api/v1/member-types", { body: newMemberTypeOf(values) }),
        )
      }
      unknownOutcomeText="The member type may have been added. Close this form and look at the list. If the type is there with values that are not set, wait one minute, then choose Change and set them."
      noteBelowForm={
        <p className="text-body text-muted-foreground">
          The name, the enrolment fee, and the membership length cannot be
          changed here later, and a member type cannot be deleted here. The
          maintainer does both in Koha.
        </p>
      }
    />
  );
}

/** Brief 004, part 2, steps 7 to 9. */
export function ChangeMemberTypeForm({
  type,
  ...handlers
}: FormHandlers & { type: MemberType }) {
  return (
    <MemberTypeForm
      {...handlers}
      title="Change member type"
      fields={limitFields}
      initialValues={limitValuesOf(type)}
      submitLabel="Save"
      send={(values) =>
        settle(() =>
          api.PUT("/api/v1/member-types/{id}/limits", {
            params: { path: { id: type.id } },
            body: limitsOf(values),
          }),
        )
      }
      unknownOutcomeText="The change may have been saved in part. Wait one minute, then choose Save again."
      beforeFields={
        <div className="flex flex-col gap-2">
          <dl className="grid grid-cols-[max-content_1fr] gap-x-4 gap-y-1 text-body">
            <dt className="text-label">Name</dt>
            <dd>{type.name}</dd>
            <dt className="text-label">Enrolment fee</dt>
            <dd>{formatAmount(type.enrolmentFee)}</dd>
            <dt className="text-label">Membership (months)</dt>
            <dd>{shownCount(type.membershipMonths)}</dd>
          </dl>
          <p className="text-body text-muted-foreground">
            The maintainer changes these three values in Koha.
          </p>
        </div>
      }
      noteAboveSubmit={
        <p className="text-body text-muted-foreground">
          A change to the loan days or the renewal days applies to loans and
          renewals that are made after it. Loans that exist keep their due date.
          A changed fine per day applies to every loan that is overdue and not
          yet returned.
        </p>
      }
    />
  );
}
