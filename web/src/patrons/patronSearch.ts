import type { Outcome } from "@/api/settle";
import type { AdvancedBox } from "@/components/AdvancedSearchForm";
import type { Search } from "@/lib/searchList";
import { filledBoxes } from "@/lib/searchQuery";
import type {
  PatronAdvancedSearch,
  PatronGroup,
  PatronSearch,
  PatronType,
} from "./answers";
import { formatGender } from "./display";
import { patronLabels } from "./labels";

/**
 * The search of the patrons list (brief 016, and brief 025, part 2, steps 4
 * to 6): the request that it sends, and the boxes of its advanced search.
 */

/** The request for the search `search`. An advanced search sends its filled boxes, and no text. */
export function patronSearchRequest(search: Search): PatronSearch {
  const { text, form, page, pageSize } = search;
  return form === undefined
    ? { text, page, pageSize }
    : {
        text: "",
        page,
        pageSize,
        // Each box is named by its field of the request.
        advanced: filledBoxes(form),
      };
}

/** The lists of Add patron, which the list boxes offer (step 6). */
export interface PatronBoxLists {
  patronTypes: readonly PatronType[];
  groups: readonly PatronGroup[];
}

/** Both lists, or the first failure. */
export function patronBoxLists([patronTypes, groups]: [
  Outcome<PatronType[]>,
  Outcome<PatronGroup[]>,
]): Outcome<PatronBoxLists> {
  if (!patronTypes.ok) {
    return patronTypes;
  }
  if (!groups.ok) {
    return groups;
  }
  return {
    ok: true,
    data: { patronTypes: patronTypes.data, groups: groups.data },
  };
}

/** The boxes of the advanced search, in the order of brief 025, step 6. Until the lists arrive, their boxes offer nothing. */
export function patronBoxes(lists: PatronBoxLists | undefined): AdvancedBox[] {
  const text = (box: keyof PatronAdvancedSearch, label: string) =>
    ({ kind: "text", box, label }) as const;
  return [
    text("cardNumber", patronLabels.card),
    text("firstName", patronLabels.firstName),
    text("lastName", patronLabels.lastName),
    text("chineseName", patronLabels.chineseName),
    text("ic", patronLabels.ic),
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
      box: "groupId",
      label: patronLabels.group,
      choices: lists?.groups ?? [],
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
  ];
}
