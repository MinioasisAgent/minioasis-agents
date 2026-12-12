import type { ReactNode } from "react";
import type { Failure } from "@/api/failure";
import { AdvancedSearchForm } from "@/components/AdvancedSearchForm";
import type { SearchQuery, SearchQueryEvent } from "@/lib/searchQuery";
import { useBoxLists } from "@/lib/useBoxLists";
import { loadMaterialTypes } from "./titleApi";
import { titleBoxes } from "./titleSearch";

/**
 * The advanced search of the titles list and of "Find a title" (brief 025,
 * part 2, steps 4 to 7, and 9). Material type offers the list of Add title,
 * which loads when the form opens.
 */
export function TitleAdvancedSearch({
  query,
  change,
  refusal,
  beside,
}: {
  query: SearchQuery;
  change: (event: SearchQueryEvent) => void;
  refusal: (Failure & { kind: "problem" }) | undefined;
  beside?: ReactNode;
}) {
  const { lists, tryAgain } = useBoxLists(loadMaterialTypes);
  return (
    <AdvancedSearchForm
      boxes={titleBoxes(lists.kind === "loaded" ? lists.lists : undefined)}
      form={query.form}
      autoFocus
      refusal={refusal}
      listsFailure={lists.kind === "failed" ? lists.failure : undefined}
      onListsTryAgain={tryAgain}
      beside={beside}
      onBoxChange={(box, value) => {
        change({ kind: "box-changed", box, value });
      }}
      onSearch={() => {
        change({ kind: "submitted" });
      }}
      onClear={() => {
        change({ kind: "cleared" });
      }}
      onSimpleSearch={() => {
        change({ kind: "simple-opened" });
      }}
    />
  );
}
