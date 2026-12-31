import {
  useCallback,
  useEffect,
  useId,
  useMemo,
  useRef,
  useState,
  type ReactNode,
  type SyntheticEvent,
} from "react";
import { Link, useNavigate } from "react-router";
import { BookPlusIcon, UserPlusIcon } from "lucide-react";
import { PageHeading } from "@/components/IconHeading";
import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import {
  CheckInIcon,
  CheckOutIcon,
  HistoryIcon,
  HomeIcon,
  PatronsIcon,
  ReadyForPickupIcon,
  TitlesIcon,
  type ColourIcon,
} from "@/components/ColourIcons";
import { FailureAlert } from "@/components/FailureAlert";
import { LinkedText } from "@/components/LinkedText";
import { LoadFailure } from "@/components/LoadFailure";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import { Button, buttonVariants } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { TableBody, TableCell, TableRow } from "@/components/ui/table";
import type { HistoryPage } from "@/history/answers";
import { EventText } from "@/history/EventText";
import { searchHistory } from "@/history/historyApi";
import {
  createPatronFinder,
  findPatronPlaceholder,
  noPatronMessage,
  notDigitsMessage,
  showFoundPatron,
  textAfterFound,
} from "@/home/findPatron";
import {
  countSearch,
  countText,
  deskRows,
  deskSearch,
  findText,
  longDateText,
  nothingYetTodayMessage,
  readyHomeRows,
  readyRowCount,
  seeAllText,
  todayText,
  type CountedEvent,
} from "@/home/home";
import {
  forgetRecentPatron,
  localStorageSource,
  noRecentPatronsMessage,
  notAvailableText,
  readRecentPatrons,
  recentPatronView,
  type RecentPatronView,
} from "@/home/recentPatrons";
import { newTab } from "@/lib/links";
import { shownData, type Loaded } from "@/lib/load";
import { useLoad } from "@/lib/useLoad";
import { loadPatron, searchPatrons } from "@/patrons/patronApi";
import { thumbnailHeight, thumbnailWidth } from "@/photos/thumbnailSize";
import { PortraitThumbnail } from "@/portraits/PortraitThumbnail";
import type { ReadyReservationPage } from "@/reservations/answers";
import { loadReadyReservations } from "@/reservations/reservationApi";
import { noReadyMessage } from "@/reservations/reservations";
import { ReturnForm } from "@/returns/ReturnForm";
import { titleSearchLabel, titlesMemory } from "@/titles/titlesList";

const linkClassName =
  "font-medium text-brand underline-offset-4 hover:underline";

/** The columns of "Today at the desk", each as wide as its content (FE-009). */
const deskColumns: TableColumn[] = [
  { key: "time", header: "Time" },
  { key: "event", header: "Event" },
  { key: "title", header: "Title" },
  { key: "patron", header: "Patron" },
];

/** The columns of the card "Ready for pickup", each as wide as its content (FE-009). */
const readyColumns: TableColumn[] = [
  { key: "title", header: "Title" },
  { key: "patron", header: "Patron" },
  { key: "mobile", header: "Mobile" },
  { key: "pickUpBy", header: "Pick up by" },
];

/**
 * Today's count of one event: the total of a history search for one row.
 * Today is read at each load, so that a reload after midnight counts the
 * new day (part 3, rule 1).
 */
async function loadCount(
  event: CountedEvent,
  signal: AbortSignal,
): Promise<Outcome<number>> {
  const outcome = await searchHistory(
    countSearch(event, todayText(new Date())),
    signal,
  );
  return outcome.ok ? { ok: true, data: outcome.data.total } : outcome;
}

function loadCheckedOut(signal: AbortSignal) {
  return loadCount("checkedOut", signal);
}

function loadReturned(signal: AbortSignal) {
  return loadCount("returned", signal);
}

function loadDesk(signal: AbortSignal) {
  return searchHistory(deskSearch(todayText(new Date())), signal);
}

function loadReady(signal: AbortSignal) {
  return loadReadyReservations({ page: 1, pageSize: readyRowCount }, signal);
}

/** The total of the books ready for pickup, from the request that also fills the card's table (step 7). */
function readyTotal(ready: Loaded<ReadyReservationPage>): Loaded<number> {
  if (ready.state === "failed") {
    return ready;
  }
  if (ready.state === "loaded") {
    return { state: "loaded", data: ready.data.total };
  }
  return { state: "loading", data: ready.data?.total };
}

/**
 * The home page, `/` (brief 043, part 2): the boxes "Find a patron",
 * "Check in", and "Find a title", today's counts, today's events at the
 * desk, the books ready for pickup, and the patrons opened recently. Each
 * card loads and fails on its own, and the three boxes always work (step 7).
 */
export function HomePage() {
  // The date under the heading is the day the page opened (step 1).
  const [openedOn] = useState(() => new Date());
  const checkedOut = useLoad(loadCheckedOut);
  const returned = useLoad(loadReturned);
  const desk = useLoad(loadDesk);
  const ready = useLoad(loadReady);

  function reloadAfterReturn() {
    // After any answer, the counts and the tables load again (step 2).
    checkedOut.reload();
    returned.reload();
    desk.reload();
    ready.reload();
  }

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-wrap items-start justify-between gap-4">
        <div>
          <PageHeading icon={HomeIcon}>Home</PageHeading>
          <p className="text-body text-muted-foreground">
            {longDateText(openedOn)}
          </p>
        </div>
        <div className="flex gap-2">
          <Link to="/patrons/new" className={buttonVariants()}>
            <UserPlusIcon aria-hidden="true" />
            Add patron
          </Link>
          <Link
            to="/titles/new"
            className={buttonVariants({ variant: "outline" })}
          >
            <BookPlusIcon aria-hidden="true" />
            Add title
          </Link>
        </div>
      </div>

      <div className="grid gap-4 lg:grid-cols-3">
        <FindPatronBox />
        <HomeCard title="Check in" icon={CheckInIcon}>
          <ReturnForm place="home" onAnswer={reloadAfterReturn} />
        </HomeCard>
        <FindTitleBox />
      </div>

      <div className="grid gap-4 lg:grid-cols-3">
        <CountCard
          icon={CheckOutIcon}
          label="Checked out today"
          count={checkedOut.state}
          onTryAgain={checkedOut.reload}
        />
        <CountCard
          icon={CheckInIcon}
          label="Checked in today"
          count={returned.state}
          onTryAgain={returned.reload}
        />
        <CountCard
          icon={ReadyForPickupIcon}
          label="Ready for pickup"
          count={readyTotal(ready.state)}
          onTryAgain={ready.reload}
          to="/ready-for-pickup"
        />
      </div>

      <div className="grid items-start gap-4 lg:grid-cols-2">
        <DeskCard desk={desk.state} onTryAgain={desk.reload} />
        <div className="flex flex-col gap-4">
          <ReadyCard ready={ready.state} onTryAgain={ready.reload} />
          <RecentPatronsCard />
        </div>
      </div>
    </div>
  );
}

/** A card of the home page, with its icon and heading and, at its right, an optional link. */
function HomeCard({
  title,
  icon: Icon,
  link,
  children,
}: {
  title: string;
  icon: ColourIcon;
  link?: ReactNode;
  children: ReactNode;
}) {
  const headingId = useId();
  return (
    <section
      aria-labelledby={headingId}
      className="flex min-w-0 flex-col gap-3 rounded-xl border border-border bg-card p-4 shadow-xs"
    >
      <div className="flex items-center justify-between gap-4">
        <div className="flex items-center gap-2.5">
          <Icon className="size-7" />
          <h2 id={headingId} className="text-card-title">
            {title}
          </h2>
        </div>
        {link}
      </div>
      {children}
    </section>
  );
}

/**
 * "Find a title", a box that opens the Titles list with the typed text (step
 * 2). Enter opens the list; an empty field opens nothing (part 3, rule 3).
 */
function FindBox({
  title,
  icon,
  placeholder,
  onFind,
}: {
  title: string;
  icon: ColourIcon;
  placeholder: string;
  onFind: (text: string) => void;
}) {
  const [text, setText] = useState("");

  return (
    <HomeCard title={title} icon={icon}>
      <form
        role="search"
        aria-label={title}
        onSubmit={(event) => {
          event.preventDefault();
          const found = findText(text);
          if (found !== undefined) {
            onFind(found);
          }
        }}
        className="flex flex-col gap-1.5"
      >
        <Input
          type="text"
          autoComplete="off"
          placeholder={placeholder}
          aria-label={title}
          value={text}
          onChange={(event) => {
            setText(event.target.value);
          }}
        />
      </form>
    </HomeCard>
  );
}

/**
 * What "Find a patron" shows under its field (brief 047, part 2, steps 7, 8,
 * 10, and 11). After a patron is found, it shows nothing.
 */
type FindPatronView =
  | { kind: "none" }
  | { kind: "not-digits" }
  | { kind: "searching" }
  | { kind: "no-patron" }
  | { kind: "failed"; failure: Failure };

/**
 * "Find a patron" (brief 047, part 2, steps 5 to 11): Enter opens the page
 * of the patron with the typed card number in a new tab, and the home page
 * stays open for the next card. The card number goes only in the request
 * body, never in the address.
 */
function FindPatronBox() {
  const title = "Find a patron";
  const navigate = useNavigate();
  const messageId = useId();
  const input = useRef<HTMLInputElement>(null);
  const [text, setText] = useState("");
  const [view, setView] = useState<FindPatronView>({ kind: "none" });
  // One finder for the page's life: it ignores a press while a search runs (rule 6).
  const [find] = useState(() => createPatronFinder(searchPatrons));
  // The search that runs, which stops when staff leave the home page (rule 6).
  const running = useRef<AbortController>(undefined);
  useEffect(
    () => () => {
      running.current?.abort();
    },
    [],
  );

  async function submit(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    const controller = new AbortController();
    const pressed = find(text, controller.signal);
    if (pressed.kind === "not-digits") {
      setView({ kind: "not-digits" });
    }
    if (pressed.kind !== "sent") {
      return;
    }

    running.current = controller;
    setView({ kind: "searching" });
    const answer = await pressed.answer;
    switch (answer.kind) {
      case "left":
        return;
      case "found":
        showFoundPatron(answer.patronId, {
          openHere: (path) => void navigate(path),
          makeReady: () => {
            // `text` is the text of the search; the field may hold more by now.
            setText((current) => textAfterFound(text, current));
            setView({ kind: "none" });
            input.current?.focus();
          },
        });
        return;
      case "no-patron":
        setView({ kind: "no-patron" });
        return;
      case "failed":
        setView({ kind: "failed", failure: answer.failure });
        return;
    }
  }

  const message =
    view.kind === "not-digits"
      ? notDigitsMessage
      : view.kind === "no-patron"
        ? noPatronMessage
        : undefined;

  return (
    <HomeCard title={title} icon={PatronsIcon}>
      <form
        role="search"
        aria-label={title}
        noValidate
        onSubmit={(event) => {
          void submit(event);
        }}
        className="flex flex-col gap-1.5"
      >
        <Input
          ref={input}
          type="text"
          autoFocus
          autoComplete="off"
          placeholder={findPatronPlaceholder}
          aria-label={title}
          aria-describedby={message === undefined ? undefined : messageId}
          aria-invalid={message !== undefined || undefined}
          value={text}
          onChange={(event) => {
            setText(event.target.value);
            // The messages of steps 7 and 10 go as soon as staff change the text.
            if (message !== undefined) {
              setView({ kind: "none" });
            }
          }}
        />
        {message !== undefined && (
          <p id={messageId} className="text-small text-destructive">
            {message}
          </p>
        )}
        {view.kind === "searching" && (
          <p role="status" className="text-small text-muted-foreground">
            Searching…
          </p>
        )}
      </form>
      {view.kind === "failed" && <FailureAlert failure={view.failure} />}
    </HomeCard>
  );
}

/** "Find a title": the Titles list opens with the text in its field, which the navigation state hands over without putting it into the address. */
function FindTitleBox() {
  const navigate = useNavigate();
  return (
    <FindBox
      title="Find a title"
      icon={TitlesIcon}
      placeholder={titleSearchLabel}
      onFind={(text) => {
        void navigate("/titles", { state: titlesMemory.handOver(text) });
      }}
    />
  );
}

/**
 * One count of step 3: a dash while it loads, the number, or "Not available"
 * with "Try again", which reloads this count only. With `to`, the whole card
 * opens that page: the label's link covers the card, and "Try again" sits
 * above it.
 */
function CountCard({
  icon: Icon,
  label,
  count,
  onTryAgain,
  to,
}: {
  icon: ColourIcon;
  label: string;
  count: Loaded<number>;
  onTryAgain: () => void;
  to?: string;
}) {
  return (
    <div className="relative flex min-w-0 items-center gap-4 rounded-xl border border-border bg-card p-4 shadow-xs has-[a:hover]:bg-accent">
      <Icon className="size-11" />
      <div className="flex min-w-0 flex-col gap-1">
        {to === undefined ? (
          <p className="text-label text-muted-foreground">{label}</p>
        ) : (
          <Link
            to={to}
            className="text-label text-muted-foreground after:absolute after:inset-0 after:rounded-xl"
          >
            {label}
          </Link>
        )}
        <p
          className="text-stat tabular-nums"
          aria-busy={count.state === "loading"}
        >
          {countText(count)}
        </p>
        {count.state === "failed" && (
          <Button
            type="button"
            variant="outline"
            size="sm"
            className="relative self-start"
            onClick={onTryAgain}
          >
            Try again
          </Button>
        )}
      </div>
    </div>
  );
}

/** "Today at the desk" (step 4): today's checkouts, returns, and renewals, newest first, at most 8. */
function DeskCard({
  desk,
  onTryAgain,
}: {
  desk: Loaded<HistoryPage>;
  onTryAgain: () => void;
}) {
  const shown = shownData(desk);

  let content;
  if (desk.state === "failed") {
    content = <LoadFailure failure={desk.failure} onTryAgain={onTryAgain} />;
  } else if (shown !== undefined && shown.events.length === 0) {
    content = <p className="text-body">{nothingYetTodayMessage}</p>;
  } else {
    // Before the first answer, the table shows its headings and no row.
    content = (
      <ResizableTable
        storageKey="homeToday"
        columns={deskColumns}
        framed={false}
        aria-busy={desk.state === "loading" || undefined}
      >
        <TableBody>
          {shown !== undefined &&
            deskRows(shown.events).map((row) => (
              <TableRow key={row.key}>
                <TableCell className="tabular-nums">{row.time}</TableCell>
                <TableCell>
                  <EventText kind={row.kind} text={row.event} />
                </TableCell>
                <TableCell>
                  <LinkedText cell={row.title} />
                </TableCell>
                <TableCell className="tabular-nums">
                  <LinkedText cell={row.patron} />
                </TableCell>
              </TableRow>
            ))}
        </TableBody>
      </ResizableTable>
    );
  }

  return (
    <HomeCard
      title="Today at the desk"
      icon={HistoryIcon}
      link={
        <Link to="/history" className={linkClassName}>
          Open History
        </Link>
      }
    >
      {content}
    </HomeCard>
  );
}

/** "Ready for pickup" (step 5): the first 5 books of the page "Ready for pickup", in its order. */
function ReadyCard({
  ready,
  onTryAgain,
}: {
  ready: Loaded<ReadyReservationPage>;
  onTryAgain: () => void;
}) {
  const shown = shownData(ready);

  let content;
  if (ready.state === "failed") {
    content = <LoadFailure failure={ready.failure} onTryAgain={onTryAgain} />;
  } else if (shown !== undefined && shown.total === 0) {
    content = <p className="text-body">{noReadyMessage}</p>;
  } else {
    content = (
      <ResizableTable
        storageKey="homeReady"
        columns={readyColumns}
        framed={false}
        aria-busy={ready.state === "loading" || undefined}
      >
        <TableBody>
          {shown !== undefined &&
            readyHomeRows(shown.reservations).map((row) => (
              <TableRow key={row.key}>
                <TableCell>
                  <LinkedText cell={row.title} />
                </TableCell>
                <TableCell className="tabular-nums">
                  <LinkedText cell={row.patron} />
                </TableCell>
                <TableCell className="tabular-nums">{row.mobile}</TableCell>
                <TableCell className="tabular-nums">{row.pickUpBy}</TableCell>
              </TableRow>
            ))}
        </TableBody>
      </ResizableTable>
    );
  }

  return (
    <HomeCard
      title="Ready for pickup"
      icon={ReadyForPickupIcon}
      link={
        shown !== undefined && (
          <Link to="/ready-for-pickup" className={linkClassName}>
            {seeAllText(shown.total)}
          </Link>
        )
      }
    >
      {content}
    </HomeCard>
  );
}

/**
 * "Patrons you opened recently" (step 6, and part 3, rule 2). The IDs are
 * read once, when the page opens. A patron whom the backend no longer has
 * leaves the list without a message.
 */
function RecentPatronsCard() {
  const [ids] = useState(() => readRecentPatrons(localStorageSource) ?? []);
  const [gone, setGone] = useState<readonly string[]>([]);
  const shownIds = ids.filter((id) => !gone.includes(id));
  const forget = useCallback((id: string) => {
    forgetRecentPatron(localStorageSource, id);
    setGone((current) => [...current, id]);
  }, []);

  return (
    <HomeCard title="Patrons you opened recently" icon={PatronsIcon}>
      {shownIds.length === 0 ? (
        <p className="text-body">{noRecentPatronsMessage}</p>
      ) : (
        <ul className="grid grid-cols-[repeat(auto-fill,minmax(7.5rem,1fr))] gap-4">
          {shownIds.map((id) => (
            <RecentPatronEntry key={id} id={id} onGone={forget} />
          ))}
        </ul>
      )}
    </HomeCard>
  );
}

function RecentPatronEntry({
  id,
  onGone,
}: {
  id: string;
  onGone: (id: string) => void;
}) {
  const load = useMemo(
    () => (signal: AbortSignal) => loadPatron(id, signal),
    [id],
  );
  const { state, reload } = useLoad(load);
  let view: RecentPatronView | undefined;
  if (state.state === "failed") {
    view = recentPatronView({ ok: false, failure: state.failure });
  } else if (state.data !== undefined) {
    view = recentPatronView({ ok: true, data: state.data });
  }
  const isGone = view?.kind === "gone";

  useEffect(() => {
    if (isGone) {
      onGone(id);
    }
  }, [isGone, id, onGone]);

  if (view?.kind === "gone") {
    return null;
  }

  return <RecentPatronItem id={id} view={view} onTryAgain={reload} />;
}

/**
 * One entry of "Patrons you opened recently" (step 6). The name and the card
 * number open the patron's page; the portrait is not inside that link,
 * because a click on it enlarges it (brief 018, part 2, step 10). The grey
 * tile of a patron that loads or that is not available stays inside the
 * link, as before. The link opens the patron's page in a new tab (brief 052,
 * part 2, step 10).
 */
export function RecentPatronItem({
  id,
  view,
  onTryAgain,
}: {
  id: string;
  view: RecentPatronView | undefined;
  onTryAgain: () => void;
}) {
  const path = `/patrons/${encodeURIComponent(id)}`;
  return (
    <li className="flex min-w-0 flex-col gap-1">
      {view?.kind === "patron" ? (
        <>
          <PortraitThumbnail patronId={id} name={view.name} />
          <Link to={path} className="flex min-w-0 flex-col gap-1" {...newTab}>
            <span
              className="truncate text-body font-medium text-brand"
              title={view.name}
            >
              {view.name}
            </span>
            {/* The card number has the brand colour too (brief 052, part 2, step 4). */}
            <span className="truncate text-small text-brand tabular-nums">
              {view.card}
            </span>
          </Link>
        </>
      ) : (
        <Link to={path} className="flex min-w-0 flex-col gap-1" {...newTab}>
          <EmptyTile text={view === undefined ? "" : notAvailableText} />
        </Link>
      )}
      {view?.kind === "unavailable" && (
        <Button
          type="button"
          variant="outline"
          size="sm"
          className="self-start"
          onClick={onTryAgain}
        >
          Try again
        </Button>
      )}
    </li>
  );
}

/** A grey tile of a thumbnail's size, while the patron loads, or with "Not available". */
function EmptyTile({ text }: { text: string }) {
  return (
    <div
      className="flex items-center justify-center rounded-sm border border-border bg-muted px-1.5 text-center text-small text-muted-foreground"
      style={{ width: thumbnailWidth, height: thumbnailHeight }}
    >
      {text}
    </div>
  );
}
