import type { Outcome } from "@/api/settle";
import { ticked, type AdvancedBox } from "@/components/AdvancedSearchForm";
import type { Search } from "@/lib/searchList";
import { filledBoxes } from "@/lib/searchQuery";
import type { PatronAdvancedSearch, PatronSearch, PatronType } from "./answers";
import { formatGender } from "./display";
import { patronLabels } from "./labels";
import { stateLabel } from "./status";

/**
 * The search of the patrons list (brief 016, and brief 025, part 2, steps 4
 * to 6): the request that it sends, and the boxes of its advanced search.
 */

/**
 * The request for the search `search`. An advanced search sends its filled
 * boxes, and no text. A ticked "Terminated" is sent as `true`; an unticked
 * one is not filled, so it is not sent (brief 042, part 2, step 3).
 */
export function patronSearchRequest(search: Search): PatronSearch {
  const { text, form, page, pageSize } = search;
  if (form === undefined) {
    return { text, page, pageSize };
  }
  // Each box is named by its field of the request.
  const { terminated, ...boxes } = filledBoxes(form);
  return {
    text: "",
    page,
    pageSize,
    advanced: terminated === ticked ? { ...boxes, terminated: true } : boxes,
  };
}

/** The list of Add patron that the box Patron type offers (step 6). The box Group is gone (brief 028, part 2, step 7). */
export interface PatronBoxLists {
  patronTypes: readonly PatronType[];
}

/** The list, or its failure. */
export function patronBoxLists(
  patronTypes: Outcome<PatronType[]>,
): Outcome<PatronBoxLists> {
  return patronTypes.ok
    ? { ok: true, data: { patronTypes: patronTypes.data } }
    : patronTypes;
}

/**
 * The boxes of the advanced search, in the order of brief 025, step 6, with
 * "Terminated" after the expiration dates (brief 042, part 2, step 1). Until
 * the lists arrive, their boxes offer nothing.
 */
export function patronBoxes(lists: PatronBoxLists | undefined): AdvancedBox[] {
  const text = (box: keyof PatronAdvancedSearch, label: string) =>
    ({ kind: "text", box, label }) as const;
  return [
    text("cardNumber", patronLabels.card),
    text("firstName", patronLabels.firstName),
    text("lastName", patronLabels.lastName),
    text("chineseName", patronLabels.chineseName),
    text("idNumber", patronLabels.idNumber),
    text("mobile", patronLabels.mobile),
    text("email", patronLabels.email),
    text("addressLine1", patronLabels.addressLine1),
    text("addressLine2", patronLabels.addressLine2),
    text("city", patronLabels.city),
    text("state", patronLabels.state),
    text("postcode", patronLabels.postcode),
    text("country", patronLabels.country),
    text("note", patronLabels.note),
    {
      kind: "list",
      box: "patronTypeId",
      label: patronLabels.patronType,
      choices: lists?.patronTypes ?? [],
    },
    {
      kind: "list",
      box: "gender",
      label: patronLabels.gender,
      choices: (["male", "female"] as const).map((gender) => ({
        id: gender,
        name: formatGender(gender),
      })),
    },
    {
      kind: "dates",
      from: "dateEnrolledFrom",
      to: "dateEnrolledTo",
      label: patronLabels.dateEnrolled,
    },
    {
      kind: "dates",
      from: "expiryDateFrom",
      to: "expiryDateTo",
      label: patronLabels.expiryDate,
    },
    { kind: "check", box: "terminated", label: stateLabel("terminated") },
  ];
}
