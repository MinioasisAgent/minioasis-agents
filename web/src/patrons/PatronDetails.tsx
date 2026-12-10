import {
  usePatronFieldParts,
  type PatronFieldPartsProps,
} from "./PatronFieldParts";

/**
 * The details of the patron's page, always open for editing (brief 017,
 * part 2, step 2): the fields of brief 009's form in as many columns as fit,
 * each at least 190px wide (brief 015, part 2, step 2). The address lines and
 * Note span two columns. The card number is not a field.
 *
 * There is no `<form>` and no submit button, so Enter in a field saves
 * nothing; only "Save changes" saves (step 3).
 */
export function PatronDetailsFields(
  props: Omit<PatronFieldPartsProps, "showsEnrolmentFee"> & { busy: boolean },
) {
  const { busy, ...partsProps } = props;
  const parts = usePatronFieldParts({
    ...partsProps,
    showsEnrolmentFee: false,
  });

  return (
    <div
      aria-busy={busy || undefined}
      className="grid grid-cols-[repeat(auto-fill,minmax(190px,1fr))] items-start gap-x-6 gap-y-2.5"
    >
      {parts.text("firstName", "First name", true)}
      {parts.text("lastName", "Last name", true)}
      {parts.text("chineseName", "Chinese name", false)}
      {parts.gender()}
      {parts.text("ic", "IC", true)}
      {parts.text("mobile", "Mobile", true)}
      {parts.text("email", "Email", false)}
      {parts.patronType()}
      {parts.group()}
      {parts.date("dateEnrolled", "Date enrolled")}
      {parts.date("expiryDate", "Expiry date")}

      {/* The two address lines have no label of their own (brief 003, part 2,
          step 1). "Address" stands above the first, for sighted staff; each
          line has its own accessible name. */}
      <div className="col-span-2 flex flex-col gap-1.5">
        <span aria-hidden="true" className="text-label">
          Address
        </span>
        {parts.addressLine("addressLine1")}
        {parts.message("addressLine1")}
      </div>
      <div className="col-span-2 flex flex-col gap-1.5">
        {/* Keeps the second line level with the first. */}
        <span aria-hidden="true" className="text-label">
          &nbsp;
        </span>
        {parts.addressLine("addressLine2")}
      </div>
      {parts.text("city", "City", false)}
      {parts.text("state", "State", false)}
      {parts.text("postcode", "Postcode", false)}
      {parts.text("country", "Country", false)}
      {parts.note("col-span-2")}
    </div>
  );
}
