import type { ReactNode } from "react";
import type { Failure } from "@/api/failure";
import { AdvancedSearchForm } from "@/components/AdvancedSearchForm";
import type { SearchQuery, SearchQueryEvent } from "@/lib/searchQuery";
import { shownData } from "@/lib/load";
import { useLoad } from "@/lib/useLoad";
import { loadPatronTypeList } from "./patronApi";
import { patronBoxLists, patronBoxes } from "./patronSearch";

async function loadBoxLists(signal: AbortSignal) {
  return patronBoxLists(await loadPatronTypeList(signal));
}

/**
 * The advanced search of the patrons list (brief 025, part 2, steps 4 to 7).
 * Patron type offers the list of Add patron, which loads when the form opens.
 */
export function PatronAdvancedSearch({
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
  const { state: lists, reload } = useLoad(loadBoxLists);
  return (
    <AdvancedSearchForm
      boxes={patronBoxes(shownData(lists))}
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
