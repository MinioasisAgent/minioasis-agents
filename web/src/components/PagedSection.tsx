import { useId, type ReactNode, type RefObject } from "react";
import type { ColourIcon } from "@/components/ColourIcons";
import { SectionHeading } from "@/components/IconHeading";
import { LoadFailure } from "@/components/LoadFailure";
import { PagingLine } from "@/components/PagingLine";
import { shownData } from "@/lib/load";
import type { usePagedLoad } from "@/lib/useLoad";

/** One page of a table, with its rows as staff see them. */
export interface RowsPage<Row> {
  total: number;
  rows: Row[];
}

/**
 * A paged table with its heading, its total, its paging line, and, in place
 * of the table, the line for an empty list or the failure with "Try again"
 * (FE-008). The Fines tab (brief 022, part 2, steps 8, 9, 11, and 12) and the
 * page "Money" (brief 061, part 2, steps 3 to 5) use it.
 */
export function PagedSection<Row>({
  icon,
  heading,
  totalLine,
  emptyLine,
  paged,
  listArea,
  table,
}: {
  icon: ColourIcon;
  heading: string;
  totalLine: (total: number) => string;
  emptyLine: string;
  paged: ReturnType<typeof usePagedLoad<RowsPage<Row>>>;
  listArea?: RefObject<HTMLDivElement | null>;
  table: (rows: Row[], busy: boolean) => ReactNode;
}) {
  const headingId = useId();
  const { state } = paged;
  const list = shownData(state);

  let content: ReactNode;
  if (state.state === "failed") {
    content = <LoadFailure failure={state.failure} onTryAgain={paged.reload} />;
  } else if (list !== undefined && list.total === 0) {
    content = <p className="text-body">{emptyLine}</p>;
  } else {
    content = (
      <div className="flex flex-col gap-4">
        {table(list?.rows ?? [], state.state === "loading")}
        {list !== undefined && (
          <PagingLine
            list={{ ...list, rowCount: list.rows.length }}
            onPage={paged.setPage}
          />
        )}
      </div>
    );
  }

  return (
    <section aria-labelledby={headingId} className="flex flex-col gap-2">
      <SectionHeading id={headingId} icon={icon}>
        {heading}
      </SectionHeading>
      <p className="text-body text-muted-foreground tabular-nums">
        {list !== undefined ? totalLine(list.total) : ""}
      </p>
      <div ref={listArea}>{content}</div>
    </section>
  );
}
