import { useLocation } from "react-router";
import { CatalogueListSection } from "@/catalogueLists/CatalogueListSection";

/**
 * The page "Catalogue lists", `/catalogue-lists` (brief 026, part 2, steps 1
 * to 4): the sections "Publishers" and "Sources" side by side. Each history
 * entry gets its own page, as on the patrons list, so that Back shows the
 * same searches again.
 */
export function CatalogueListsPage() {
  const entry = useLocation().key;
  return (
    <div key={entry} className="flex flex-col gap-6">
      <h1 className="text-page-title">Catalogue lists</h1>
      <div className="flex items-start gap-8">
        <CatalogueListSection list="publishers" entry={entry} />
        <CatalogueListSection list="sources" entry={entry} />
      </div>
    </div>
  );
}
