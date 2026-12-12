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
      {parts.text("firstName", "First name", true)}
      {parts.text("lastName", "Last name", true)}
      {parts.text("chineseName", "Chinese name", false)}
      {parts.gender()}
      {parts.text("ic", "IC", true)}
      {parts.text("mobile", "Mobile", true)}
      {parts.text("email", "Email", false)}
      {parts.patronType()}
      {parts.group()}
      {parts.date("dateEnrolled", "Registration date")}
      {parts.date("expiryDate", "Expiration date")}
      {parts.text("addressLine1", "Address 1", false, "col-span-2")}
      {parts.text("addressLine2", "Address 2", false, "col-span-2")}
      {parts.text("city", "City", false)}
      {parts.choice("state", "State", stateChoices)}
      {parts.text("postcode", "Postcode", false)}
      {parts.choice("country", "Country", countryChoices)}
      {parts.note("col-span-2")}
    </div>
  );
}
