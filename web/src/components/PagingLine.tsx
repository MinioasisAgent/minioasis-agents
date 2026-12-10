import { Button } from "@/components/ui/button";
import { pagingButtons, pagingLine, type ListPage } from "@/lib/paging";

/**
 * The line below a paged list, with "Previous" and "Next" (FE-008). `onPage`
 * receives the page to show.
 */
export function PagingLine({
  list,
  onPage,
}: {
  list: ListPage;
  onPage: (page: number) => void;
}) {
  const buttons = pagingButtons(list);

  return (
    <div className="flex items-center gap-3">
      <p className="text-body tabular-nums">{pagingLine(list)}</p>
      <Button
        variant="outline"
        disabled={!buttons.previous}
        onClick={() => {
          onPage(list.page - 1);
        }}
      >
        Previous
      </Button>
      <Button
        variant="outline"
        disabled={!buttons.next}
        onClick={() => {
          onPage(list.page + 1);
        }}
      >
        Next
      </Button>
    </div>
  );
}
