import { useId } from "react";
import { Link, useLocation } from "react-router";
import { BookPlusIcon } from "lucide-react";
import { LinkedText } from "@/components/LinkedText";
import { LoadFailure } from "@/components/LoadFailure";
import { PagingLine } from "@/components/PagingLine";
import { Button, buttonVariants } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { showCutText } from "@/components/cutText";
import { CoverThumbnail } from "@/covers/CoverThumbnail";
import type { Search } from "@/lib/searchList";
import { useSearchList } from "@/lib/useSearchList";
import { cn } from "@/lib/utils";
import { searchTitles } from "@/titles/titleApi";
import { TitleAdvancedSearch } from "@/titles/TitleAdvancedSearch";
import { titleSearchRequest } from "@/titles/titleSearch";
import { useTitleCount } from "@/titles/useTitleCount";
import {
  emptyListMessage,
  orderLine,
  titleSearchLabel,
  titlesMemory,
  titlesPageSize,
  titlesView,
  totalText,
  type TitleCard,
} from "@/titles/titlesList";

/** Reads one page of titles and turns the answer into what the list shows. */
async function loadTitlesPage(search: Search, signal: AbortSignal) {
  return titlesView(
    search,
    await searchTitles(titleSearchRequest(search), signal),
  );
}

/**
 * The titles list, `/titles` (brief 010, part 2). Each history entry gets its
 * own page, as on the patrons list: choosing "Titles" in the sidebar while the
 * page shows starts the list over, and Back to an older entry shows that
 * entry's remembered list (step 8).
 */
export function TitlesPage() {
  const location = useLocation();
  // The navigation state is the browser's, so its type is not known.
  const navigationState: unknown = location.state;
  return (
    <TitlesList
      key={location.key}
      entry={location.key}
      navigationState={navigationState}
    />
  );
}

function TitlesList({
  entry,
  navigationState,
}: {
  entry: string;
  navigationState: unknown;
}) {
  const inputId = useId();
  const messageId = `${inputId}-message`;
  // The list follows the typing in the field (step 3) or the form's "Search"
  // (brief 025, step 5), "Try again" repeats the last request, and Back shows
  // the same field or form, page, and cards (step 8, and brief 025, step 8).
  const { query, change, setPage, tryAgain, state, listArea } = useSearchList({
    entry,
    navigationState,
    memory: titlesMemory,
    fixedPageSize: titlesPageSize,
    load: loadTitlesPage,
  });

  const { view, loading } = state;
  const list = view.kind === "list" ? view.list : undefined;
  const emptyMessage = list === undefined ? undefined : emptyListMessage(list);
  // The total arrives after the rows, and only when the rows do not tell it
  // (step 6). "Try again" counts again.
  const { total, recount } = useTitleCount(entry, list);

  let content;
  if (view.kind === "failed") {
    content = (
      <LoadFailure
        failure={view.failure}
        onTryAgain={() => {
          recount();
          tryAgain();
        }}
      />
    );
  } else if (view.kind === "waiting") {
    // Before the first page arrives, the list holds no card.
    content = <TitleCards cards={[]} busy />;
  } else if (emptyMessage !== undefined) {
    content = <p className="text-body">{emptyMessage}</p>;
  } else if (list !== undefined) {
    content = (
      <div className="flex flex-col gap-3">
        <TitleCards cards={list.rows} busy={loading} />
        <PagingLine
          list={
            total === undefined
              ? { ...list, rowCount: list.rows.length }
              : { ...list, rowCount: list.rows.length, total }
          }
          onPage={(page) => {
            setPage(page);
            // The page scrolls, so it shows the top of the list (step 5).
            listArea.current?.scrollIntoView({
              block: "start",
              behavior: "instant",
            });
          }}
        />
      </div>
    );
  }

  // The total, once known, and the order of the list, beside the field or
  // the form's buttons (step 2), as on the patrons list.
  const summary = (
    <p className="flex flex-wrap gap-x-3 text-body">
      {total !== undefined && (
        <span className="font-medium tabular-nums">{totalText(total)}</span>
      )}
      <span className="text-muted-foreground">{orderLine}</span>
    </p>
  );

  return (
    <div className="flex flex-col gap-4">
      <div className="flex items-center justify-between gap-4">
        <h1 className="text-page-title">Titles</h1>
        <Link to="/titles/new" className={buttonVariants()}>
          <BookPlusIcon aria-hidden="true" />
          Add title
        </Link>
      </div>

      <div
        role="search"
        aria-label="Find titles"
        className="flex flex-col gap-1.5"
      >
        {query.advancedOpen ? (
          <TitleAdvancedSearch
            query={query}
            change={change}
            refusal={view.kind === "invalid" ? view.failure : undefined}
            beside={summary}
          />
        ) : (
          <>
            <Label htmlFor={inputId}>{titleSearchLabel}</Label>
            <div className="flex flex-wrap items-center gap-x-4 gap-y-1">
              <div className="flex gap-2">
                <Input
                  id={inputId}
                  className="w-80"
                  type="text"
                  autoFocus
                  autoComplete="off"
                  value={query.text}
                  onChange={(event) => {
                    change({ kind: "typed", text: event.target.value });
                  }}
                  aria-invalid={view.kind === "invalid" || undefined}
                  aria-describedby={
                    view.kind === "invalid" ? messageId : undefined
                  }
                />
                <Button
                  variant="outline"
                  onClick={() => {
                    change({ kind: "advanced-opened" });
                  }}
                >
                  Advanced search
                </Button>
              </div>
              {summary}
            </div>
            {view.kind === "invalid" && (
              <p id={messageId} className="text-small text-destructive">
                <span className="font-medium">{view.failure.title}</span>
                {view.failure.detail !== undefined && ` ${view.failure.detail}`}
              </p>
            )}
          </>
        )}
      </div>

      <div ref={listArea}>{content}</div>
    </div>
  );
}

/**
 * One page of titles, as one card for each title, side by side (step 4). The
 * title is the link to the title's page.
 */
function TitleCards({
  cards,
  busy,
}: {
  cards: readonly TitleCard[];
  busy: boolean;
}) {
  return (
    <ul
      className="grid grid-cols-[repeat(auto-fill,minmax(320px,1fr))] gap-3"
      onMouseOver={showCutText}
      aria-busy={busy || undefined}
    >
      {cards.map((card) => (
        <li
          key={card.id}
          className="flex gap-3 rounded-lg border border-border bg-card p-2.5"
        >
          <div className="shrink-0">
            <CoverThumbnail titleId={card.id} title={card.title.text} />
          </div>
          <div className="flex min-w-0 flex-1 flex-col gap-0.5">
            {/* The padding leaves room for the link's focus ring, which the box would cut. */}
            <div className="-my-1 -ml-1 truncate p-1">
              <LinkedText cell={card.title} />
            </div>
            <div className="truncate text-small text-muted-foreground">
              {card.authorAndIsbn}
            </div>
            <div className="truncate text-small">{card.materialType}</div>
            <div className="flex flex-wrap gap-1.5 text-small font-medium tabular-nums">
              <span className="rounded-full border border-border px-2 py-0.5">
                {card.copies}
              </span>
              {card.onShelf !== undefined && (
                <span
                  className={cn(
                    "rounded-full border border-transparent px-2 py-0.5",
                    card.onShelf.some
                      ? "bg-success/10 text-success"
                      : "bg-muted text-muted-foreground",
                  )}
                >
                  {card.onShelf.text}
                </span>
              )}
            </div>
            <div className="mt-auto truncate text-small text-muted-foreground tabular-nums">
              {card.checkouts}
            </div>
            <div className="truncate text-small text-muted-foreground tabular-nums">
              {card.lastModified}
            </div>
          </div>
        </li>
      ))}
    </ul>
  );
}
