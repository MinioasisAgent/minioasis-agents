import { useId, useState } from "react";
import { useLocation } from "react-router";
import {
  CatalogueListsIcon,
  PublishersIcon,
  SeriesIcon,
  SourcesIcon,
  TagsIcon,
  type ColourIcon,
} from "@/components/ColourIcons";
import { PageHeading } from "@/components/IconHeading";
import type { CatalogueList } from "@/catalogueLists/answers";
import { TabBar } from "@/components/TabBar";
import { CatalogueListSection } from "@/catalogueLists/CatalogueListSection";
import {
  catalogueListTab,
  catalogueListTabs,
  listWords,
} from "@/catalogueLists/catalogueLists";

/** The icon of each list's tab (brief 015, part 2, step 8). */
const listIcons: Readonly<Record<CatalogueList, ColourIcon>> = {
  publishers: PublishersIcon,
  sources: SourcesIcon,
  series: SeriesIcon,
  tags: TagsIcon,
};

const tabs = catalogueListTabs.map((list) => ({
  key: list,
  icon: listIcons[list],
  label: listWords[list].heading,
}));

/**
 * The page "Catalogue lists", `/catalogue-lists` (brief 026, part 2, steps 1
 * to 4, brief 033, part 2, step 1, and brief 035, part 2): the tabs
 * "Publishers", "Sources", "Series", and "Tags", and the chosen list below
 * them. Each history entry gets its own page, as on the patrons list, so
 * that Back shows the same tab and searches again; each list keeps its
 * search while staff move between the tabs.
 */
export function CatalogueListsPage() {
  const entry = useLocation().key;
  return (
    <div key={entry} className="flex flex-col gap-6">
      <PageHeading icon={CatalogueListsIcon}>Catalogue lists</PageHeading>
      <CatalogueListTabs entry={entry} />
    </div>
  );
}

function CatalogueListTabs({ entry }: { entry: string }) {
  const baseId = useId();
  const [chosen, setChosen] = useState(() => catalogueListTab.recall(entry));

  return (
    <div className="flex flex-col gap-4">
      <TabBar
        baseId={baseId}
        tabs={tabs}
        chosen={chosen}
        onChoose={(list) => {
          catalogueListTab.remember(entry, list);
          setChosen(list);
        }}
      >
        {/* A new section for each tab, which recalls that list's search. */}
        <CatalogueListSection key={chosen} list={chosen} entry={entry} />
      </TabBar>
    </div>
  );
}
