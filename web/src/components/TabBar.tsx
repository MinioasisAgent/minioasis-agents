import type { ReactNode } from "react";
import type { ColourIcon } from "./ColourIcons";

/**
 * A row of tabs over one panel, as on the patron's page (brief 017, step 10)
 * and on the page "Catalogue lists" (brief 035, step 4). Only the chosen
 * tab's panel is drawn; the panel takes its accessible name from its tab.
 * `baseId` makes the ids of the tabs and the panel unique on the page.
 */
export function TabBar<Key extends string>({
  baseId,
  tabs,
  chosen,
  onChoose,
  children,
}: {
  baseId: string;
  tabs: readonly { key: Key; icon: ColourIcon; label: string }[];
  chosen: Key;
  onChoose: (key: Key) => void;
  /** The chosen tab's panel. */
  children: ReactNode;
}) {
  return (
    <>
      <div role="tablist" className="flex gap-1 border-b border-border">
        {tabs.map((each) => {
          const { icon: Icon } = each;
          const selected = each.key === chosen;
          return (
            <button
              key={each.key}
              type="button"
              role="tab"
              id={`${baseId}-${each.key}-tab`}
              aria-selected={selected}
              aria-controls={`${baseId}-panel`}
              className={
                selected
                  ? "-mb-px border-b-2 border-primary px-3 py-1.5 text-body font-semibold text-primary"
                  : "-mb-px border-b-2 border-transparent px-3 py-1.5 text-body text-muted-foreground hover:text-foreground"
              }
              onClick={() => {
                onChoose(each.key);
              }}
            >
              <span className="flex items-center gap-2">
                <Icon className="size-5" />
                {each.label}
              </span>
            </button>
          );
        })}
      </div>
      <div
        role="tabpanel"
        id={`${baseId}-panel`}
        aria-labelledby={`${baseId}-${chosen}-tab`}
      >
        {children}
      </div>
    </>
  );
}
