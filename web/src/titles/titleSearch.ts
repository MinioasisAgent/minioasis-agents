import type { AdvancedBox } from "@/components/AdvancedSearchForm";
import type { Search } from "@/lib/searchList";
import { filledBoxes } from "@/lib/searchQuery";
import type { TitleAdvancedSearch, TitleSearch } from "./answers";
import type { TitleSearchLists } from "./titleApi";
import { titleFieldLabels } from "./labels";
import { copyStatusText } from "./usage";

/**
 * The search of the titles list and of "Find a title" (brief 010, and brief
 * 025, part 2, steps 4 to 6, and 9): the request that it sends, and the
 * boxes of its advanced search.
 */

/** The request for the search `search`. An advanced search sends its filled boxes, and no text. */
export function titleSearchRequest(search: Search): TitleSearch {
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

/** The copy statuses that staff can search for (brief 025, step 6, and decision 7). */
const copyStatuses = [
  "checked_out",
  "lost",
  "withdrawn",
  "damaged",
  "not_for_loan",
] as const satisfies readonly NonNullable<TitleAdvancedSearch["copyStatus"]>[];

/**
 * The boxes of the advanced search, in the order of brief 025, step 6, with
 * ISSN after ISBN (brief 048, part 2, step 5), and Series and Tag after
 * Publisher (brief 032, part 2, step 8), and Language after Tag (brief 050,
 * part 2, step 4). Until the lists arrive, Material type and Language offer
 * only their empty choice. A copy status has the name that the title's page
 * gives it (brief 027, part 2, step 1).
 */
export function titleBoxes(lists: TitleSearchLists | undefined): AdvancedBox[] {
  const text = (box: keyof TitleAdvancedSearch, label: string) =>
    ({ kind: "text", box, label }) as const;
  return [
    text("title", titleFieldLabels.title),
    text("author", titleFieldLabels.author),
    text("isbn", titleFieldLabels.isbn),
    // Brief 048, part 2, step 5.
    text("issn", titleFieldLabels.issn),
    text("publisher", titleFieldLabels.publisher),
    // Brief 032, part 2, step 8.
    text("series", titleFieldLabels.series),
    text("tag", "Tag"),
    // Brief 050, part 2, step 4: the languages in the backend's order.
    {
      kind: "list",
      box: "languageId",
      label: "Language",
      choices: lists?.languages ?? [],
      emptyName: "Any",
    },
    {
      kind: "list",
      box: "materialTypeId",
      label: titleFieldLabels.materialType,
      choices: lists?.materialTypes ?? [],
    },
    {
      kind: "dates",
      from: "dateAddedFrom",
      to: "dateAddedTo",
      label: "Date added",
    },
    text("copyBarcode", "Copy barcode"),
    text("copyShelfMark", "Copy shelf mark"),
    text("copySource", "Copy source"),
    {
      kind: "list",
      box: "copyStatus",
      label: "Copy status",
      choices: copyStatuses.map((status) => ({
        id: status,
        name: copyStatusText([status]),
      })),
    },
  ];
}
