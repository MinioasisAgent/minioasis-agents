import {
  useEffect,
  useId,
  useLayoutEffect,
  useRef,
  useState,
  type Ref,
} from "react";
import { Link, useLocation } from "react-router";
import { ArrowUpIcon, BookPlusIcon } from "lucide-react";
import {
  AvailableIcon,
  CopiesIcon,
  TitlesIcon,
} from "@/components/ColourIcons";
import { PageHeading } from "@/components/IconHeading";
import { LinkedText } from "@/components/LinkedText";
import { LoadFailure } from "@/components/LoadFailure";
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
import { useMoreTitles } from "@/titles/useMoreTitles";
import { useTitleCount } from "@/titles/useTitleCount";
import {
  emptyListMessage,
  endLine,
  moreThanOneScreen,
  orderLine,
  titleSearchLabel,
  titlesMemory,
  titlesPageSize,
  titlesPlaceMemory,
  titlesView,
  totalText,
  type TitleCard,
} from "@/titles/titlesList";

/**
 * How far below the window the end of the cards may be when the next titles
 * are asked for: about five rows of cards.
 */
const loadAheadPx = 800;

/** Reads the first titles and turns the answer into what the list shows. */
async function loadFirstTitles(search: Search, signal: AbortSignal) {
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
  // the same field or form and cards (step 8, and brief 025, step 8).
  const { query, change, tryAgain, state } = useSearchList({
    entry,
    navigationState,
    memory: titlesMemory,
    fixedPageSize: titlesPageSize,
    load: loadFirstTitles,
  });

  const { view, loading } = state;
  const first = view.kind === "list" ? view.list : undefined;
  // The first titles, and those that scrolling added to them (step 5).
  const { list, grown, loadingMore, loadMore } = useMoreTitles(entry, first);
  const emptyMessage = list === undefined ? undefined : emptyListMessage(list);
  // The total arrives after the rows, and only when the rows do not tell it
  // (step 6). "Try again" counts again; loading more titles does not.
  const { total, recount } = useTitleCount(entry, first);

  const searchArea = useRef<HTMLDivElement>(null);
  const cards = useRef<HTMLUListElement>(null);
  const cardsEnd = useRef<HTMLParagraphElement>(null);
  const [longList, setLongList] = useState(false);
  const [backToTop, setBackToTop] = useState(false);

  // The window scrolls, not an element of the app shell. Back shows the same
  // place again (step 8), after the field's autofocus has moved the window.
  useLayoutEffect(() => {
    const place = titlesPlaceMemory.recall(entry);
    if (place !== undefined) {
      window.scrollTo({ top: place.scrollY, behavior: "instant" });
    }
  }, [entry]);

  // Runs after every render on purpose, because new cards change the height.
  useLayoutEffect(() => {
    function measure() {
      const screen = window.innerHeight;
      setLongList(moreThanOneScreen(cards.current?.offsetHeight ?? 0, screen));
      setBackToTop(moreThanOneScreen(window.scrollY, screen));
      titlesPlaceMemory.remember({ entry, grown, scrollY: window.scrollY });
    }
    measure();
    window.addEventListener("scroll", measure);
    window.addEventListener("resize", measure);
    return () => {
      window.removeEventListener("scroll", measure);
      window.removeEventListener("resize", measure);
    };
  });

  const loadsAtEnd =
    list !== undefined &&
    list.hasMore &&
    list.nextFailed === undefined &&
    !loadingMore &&
    // A new search is on its way, and replaces these cards.
    !loading;

  // Runs after every render on purpose: a new observer reports at once where
  // the end is, so loading continues when the new cards do not fill the window.
  useEffect(() => {
    if (!loadsAtEnd || cardsEnd.current === null) {
      return undefined;
    }
    const observer = new IntersectionObserver(
      (changes) => {
        if (changes.some((change) => change.isIntersecting)) {
          loadMore();
        }
      },
      { rootMargin: `0px 0px ${String(loadAheadPx)}px 0px` },
    );
    observer.observe(cardsEnd.current);
    return () => {
      observer.disconnect();
    };
  });

  function showTop() {
    // The first box of the advanced search, or the only field.
    searchArea.current?.querySelector("input")?.focus({ preventScroll: true });
    window.scrollTo({
      top: 0,
      behavior: window.matchMedia("(prefers-reduced-motion: reduce)").matches
        ? "instant"
        : "smooth",
    });
  }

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
      // The space at the bottom keeps "Back to top" clear of the last card.
      <div className="flex flex-col gap-3 pb-10">
        <TitleCards ref={cards} cards={list.rows} busy={loading} />
        {list.nextFailed !== undefined && !loadingMore && (
          <LoadFailure failure={list.nextFailed} onTryAgain={loadMore} />
        )}
        <p
          ref={cardsEnd}
          role="status"
          className="min-h-5 text-body text-muted-foreground"
        >
          {endLine(list, loadingMore, longList)}
        </p>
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
        <PageHeading icon={TitlesIcon}>Titles</PageHeading>
        <Link to="/titles/new" className={buttonVariants()}>
          <BookPlusIcon aria-hidden="true" />
          Add title
        </Link>
      </div>

      <div
        ref={searchArea}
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

      {content}

      {backToTop && (
        <Button
          variant="outline"
          className="fixed right-6 bottom-6 z-10 shadow-md"
          onClick={showTop}
        >
          <ArrowUpIcon aria-hidden="true" />
          Back to top
        </Button>
      )}
    </div>
  );
}

/**
 * The loaded titles, as one card for each title, side by side (step 4). The
 * title is the link to the title's page.
 */
function TitleCards({
  ref,
  cards,
  busy,
}: {
  ref?: Ref<HTMLUListElement>;
  cards: readonly TitleCard[];
  busy: boolean;
}) {
  return (
    <ul
      ref={ref}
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
              <span className="inline-flex items-center gap-1 rounded-full border border-border px-2 py-0.5">
                {/* "No copies", for a title without copies, has no icon. */}
                {card.onShelf !== undefined && (
                  <CopiesIcon className="size-4" />
                )}
                {card.copies}
              </span>
              {card.onShelf !== undefined && (
                <span
                  className={cn(
                    "inline-flex items-center gap-1 rounded-full border border-transparent px-2 py-0.5",
                    card.onShelf.some
                      ? "bg-success/10 text-success"
                      : "bg-muted text-muted-foreground",
                  )}
                >
                  {card.onShelf.some && <AvailableIcon className="size-4" />}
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
