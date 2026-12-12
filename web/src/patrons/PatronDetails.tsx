import { patronLabels } from "./labels";
import { countryChoices, stateChoices } from "./addPatronForm";
import {
  usePatronFieldParts,
  type PatronFieldPartsProps,
} from "./PatronFieldParts";

/**
 * The fields of the dialog "Edit patron" (brief 020, part 2, step 2, which
 * keeps brief 017, part 2, step 2): the fields of brief 009's form in as many
 * columns as fit, each at least 190px wide (brief 015, part 2, step 2). The
 * address lines and Note span two columns. The card number is not a field.
 * `stored` is the saved record, whose state or country stays a choice when
 * it is not in its list (brief 024, step 8).
 *
 * There is no `<form>` and no submit button, so Enter in a field saves
 * nothing; only "Save changes" saves (brief 017, part 2, step 3).
 */
export function PatronDetailsFields(
  props: Omit<PatronFieldPartsProps, "showsEnrolmentFee">,
) {
  const parts = usePatronFieldParts({
    ...props,
    showsEnrolmentFee: false,
  });

  return (
    <div className="grid grid-cols-[repeat(auto-fill,minmax(190px,1fr))] items-start gap-x-6 gap-y-2.5">
      {parts.text("firstName", patronLabels.firstName, true)}
      {parts.text("lastName", patronLabels.lastName, true)}
      {parts.text("chineseName", patronLabels.chineseName, false)}
      {parts.gender()}
      {parts.text("ic", patronLabels.ic, true)}
      {parts.text("mobile", patronLabels.mobile, true)}
      {parts.text("email", patronLabels.email, false)}
      {parts.patronType()}
      {parts.group()}
      {parts.date("dateEnrolled", patronLabels.dateEnrolled)}
      {parts.date("expiryDate", patronLabels.expiryDate)}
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
      {parts.text("city", patronLabels.city, false)}
      {parts.choice("state", patronLabels.state, stateChoices)}
      {parts.text("postcode", patronLabels.postcode, false)}
      {parts.choice("country", patronLabels.country, countryChoices)}
      {parts.note("col-span-2")}
    </div>
  );
}
