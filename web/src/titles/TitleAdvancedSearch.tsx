import type { ReactNode } from "react";
import type { Failure } from "@/api/failure";
import { AdvancedSearchForm } from "@/components/AdvancedSearchForm";
import type { SearchQuery, SearchQueryEvent } from "@/lib/searchQuery";
import { shownData } from "@/lib/load";
import { useLoad } from "@/lib/useLoad";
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
  const { state: lists, reload } = useLoad(loadMaterialTypes);
  return (
    <AdvancedSearchForm
      boxes={titleBoxes(shownData(lists))}
      form={query.form}
      autoFocus
      refusal={refusal}
      listsFailure={lists.state === "failed" ? lists.failure : undefined}
      onListsTryAgain={reload}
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
