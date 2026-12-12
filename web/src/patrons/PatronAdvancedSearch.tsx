import type { ReactNode } from "react";
import type { Failure } from "@/api/failure";
import { AdvancedSearchForm } from "@/components/AdvancedSearchForm";
import type { SearchQuery, SearchQueryEvent } from "@/lib/searchQuery";
import { useBoxLists } from "@/lib/useBoxLists";
import { loadPatronLists } from "./patronApi";
import { patronBoxLists, patronBoxes } from "./patronSearch";

async function loadBoxLists(signal: AbortSignal) {
  return patronBoxLists(await loadPatronLists(signal));
}

/**
 * The advanced search of the patrons list (brief 025, part 2, steps 4 to 7).
 * Patron type and Group offer the lists of Add patron, which load when the
 * form opens.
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
  const { lists, tryAgain } = useBoxLists(loadBoxLists);
  return (
    <AdvancedSearchForm
      boxes={patronBoxes(lists.kind === "loaded" ? lists.lists : undefined)}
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
