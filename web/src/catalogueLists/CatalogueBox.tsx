import {
  useEffect,
  useId,
  useMemo,
  useRef,
  useState,
  type ReactNode,
  type Ref,
} from "react";
import { Combobox } from "@base-ui/react/combobox";
import { FailureAlert } from "@/components/FailureAlert";
import {
  BoxChip,
  BoxItem,
  BoxPopup,
  BoxTrigger,
  boxGroupClassName,
  chipsInputClassName,
} from "@/components/BoxParts";
import { Button } from "@/components/ui/button";
import { typingDelayMs } from "@/lib/searchList";
import { cn } from "@/lib/utils";
import type { CatalogueList, ListValue } from "./answers";
import {
  addView,
  boxPlaceholder,
  boxChoices,
  boxPageSize,
  boxView,
  choiceLabel,
  listValueLabel,
  notInListMark,
  sameChoice,
  searchNearEnd,
  showsNotInListMark,
  valueChoice,
  withNextPage,
  type BoxChoice,
  type BoxSearch,
  type BoxView,
  type FailedSearch,
} from "./catalogueBox";
import { addCatalogueEntry, searchCatalogueList } from "./catalogueListApi";

/**
 * How far below the visible part of the list its end may be when the next
 * entries are asked for: about 25 lines, so that the arrow keys normally do
 * not reach the end, and jump to the top, before the entries arrive.
 */
const loadAheadPx = 800;

/** The marks that a form gives the box's text field: its identifier, its reference, and its state. */
export interface BoxInputMarks {
  id?: string;
  ref?: Ref<HTMLInputElement>;
  "aria-label"?: string;
  "aria-invalid"?: true | undefined;
  "aria-describedby"?: string | undefined;
  "data-changed"?: true | undefined;
}

/**
 * The search of a box's list (brief 026, part 2, step 5). Opening the box, or
 * typing in it, searches the list for the first 50 entries in alphabetical
 * order, and nearing the end of the list asks for the next 50. There is one
 * request at a time: a newer one, and closing the list, abort the older one,
 * so that its answer is ignored.
 */
function useListSearch(list: CatalogueList) {
  const [open, setOpen] = useState(false);
  const [search, setSearch] = useState<BoxSearch>({
    text: "",
    page: 1,
    delay: 0,
  });
  const [view, setView] = useState<BoxView>({ kind: "waiting" });

  useEffect(() => {
    if (!open) {
      return undefined;
    }
    const controller = new AbortController();
    const timer = setTimeout(() => {
      void searchCatalogueList(
        list,
        { text: search.text, page: search.page, pageSize: boxPageSize },
        controller.signal,
      ).then((outcome) => {
        if (!controller.signal.aborted) {
          setView((shown) =>
            search.page === 1
              ? boxView(list, search.text, outcome)
              : withNextPage(shown, search.page, outcome),
          );
        }
      });
    }, search.delay);
    return () => {
      clearTimeout(timer);
      controller.abort();
    };
  }, [list, open, search]);

  return {
    open,
    text: search.text,
    view,
    /**
     * Opening the list starts at its first entries. It shows every entry
     * until staff type; typing on a closed list opens it too, right after
     * `typed`, whose search then stays.
     */
    openChanged: (next: boolean, { reason }: { reason: string }) => {
      setOpen(next);
      if (next) {
        setView({ kind: "waiting" });
        if (reason !== "input-change") {
          setSearch({ text: "", page: 1, delay: 0 });
        }
      }
    },
    typed: (text: string) => {
      setSearch({ text, page: 1, delay: typingDelayMs });
    },
    nearEnd: () => {
      setSearch((current) => searchNearEnd(current, view));
    },
    /** Sends the last request again, for the page that failed. */
    tryAgain: () => {
      setSearch((current) => ({ ...current, delay: 0 }));
    },
  };
}

/**
 * The choice "Add "{text}"" (brief 032, part 2, step 4, and part 5). It adds
 * the name to the list at once, shows "Adding…" meanwhile, and gives the new
 * entry to `onAdded`. A name that the list holds, and any failure, show a
 * message under the box instead. Like every write, the request takes no
 * abort signal, so it always runs to its end.
 */
function useAddEntry(list: CatalogueList) {
  const [adding, setAdding] = useState(false);
  const [message, setMessage] = useState<string | undefined>();
  // Set at once, so that one choice is one request (FE-007).
  const addingNow = useRef(false);

  return {
    adding,
    message,
    clearMessage: () => {
      setMessage(undefined);
    },
    add: async (name: string, onAdded: (value: ListValue) => void) => {
      if (addingNow.current) {
        return;
      }
      addingNow.current = true;
      setAdding(true);
      setMessage(undefined);
      const view = addView(name, await addCatalogueEntry(list, name));
      addingNow.current = false;
      setAdding(false);
      if (view.kind === "added") {
        onAdded(view.value);
      } else {
        setMessage(view.text);
      }
    },
  };
}

/** The lines under a box: "Adding…", or the message of the last "Add". */
function BoxNotes({
  id,
  adding,
  message,
}: {
  id: string;
  adding: boolean;
  message: string | undefined;
}) {
  if (adding) {
    return (
      <p id={id} role="status" className="text-small text-muted-foreground">
        Adding…
      </p>
    );
  }
  return message === undefined ? null : (
    <p id={id} role="alert" className="text-small text-destructive">
      {message}
    </p>
  );
}

/**
 * The last line of a list that has more entries. It calls `onNearEnd` when it
 * comes near the visible part of the list, the element that holds it.
 */
function LoadingMore({ onNearEnd }: { onNearEnd: () => void }) {
  const line = useRef<HTMLParagraphElement>(null);

  // Runs after every render on purpose: a new observer reports at once where
  // the line is, so loading continues when the entries that arrived do not
  // move the line away.
  useEffect(() => {
    if (line.current === null) {
      return undefined;
    }
    const observer = new IntersectionObserver(
      (changes) => {
        if (changes.some((change) => change.isIntersecting)) {
          onNearEnd();
        }
      },
      {
        root: line.current.parentElement,
        rootMargin: `0px 0px ${String(loadAheadPx)}px 0px`,
      },
    );
    observer.observe(line.current);
    return () => {
      observer.disconnect();
    };
  });

  return (
    <p ref={line} className="px-2 py-1.5 text-small text-muted-foreground">
      Loading…
    </p>
  );
}

/**
 * The open list: a text when nothing matches, the choices, and then
 * "Loading…" while more entries match, or the failure of the search or of
 * its next page with "Try again" (brief 003, part 2, step 9).
 */
function OpenList({
  view,
  choices,
  onNearEnd,
  onTryAgain,
}: {
  view: BoxView;
  choices: readonly BoxChoice[];
  onNearEnd: () => void;
  onTryAgain: () => void;
}) {
  const failed: FailedSearch | undefined =
    view.kind === "failed"
      ? view
      : view.kind === "entries"
        ? view.nextFailed
        : undefined;
  let before: ReactNode = null;
  let after: ReactNode = null;
  if (view.kind === "message") {
    before = (
      <p role="status" className="px-2 py-1.5 text-muted-foreground">
        {view.message}
      </p>
    );
  } else if (failed !== undefined) {
    after = (
      <div className="flex flex-col items-start gap-2 p-2">
        {/* "Try again" keeps the failure until the answer, so each answer is a new message (brief 040, step 5). */}
        <FailureAlert failure={failed.failure} message={failed} />
        {failed.canRetry && (
          <Button
            variant="outline"
            size="sm"
            // The focus stays in the box's field, so that the arrow keys go on
            // in the list after the button is gone.
            onMouseDown={(event) => {
              event.preventDefault();
            }}
            onClick={onTryAgain}
          >
            Try again
          </Button>
        )}
      </div>
    );
  } else if (view.kind === "entries" && view.nextPage !== undefined) {
    after = <LoadingMore onNearEnd={onNearEnd} />;
  }
  return (
    <BoxPopup>
      {before}
      <Combobox.List>
        {choices.map((choice, index) => (
          <BoxItem
            // Two entries may have the same name (brief 026, decision 4).
            key={choice.kind === "add" ? "add" : `value-${choice.value.id}`}
            index={index}
            value={choice}
          >
            {choiceLabel(choice)}
          </BoxItem>
        ))}
      </Combobox.List>
      {after}
    </BoxPopup>
  );
}

/**
 * Whether a change is the Escape key on a closed box that chooses several
 * values, which Base UI takes as "clear every value". Staff press Escape to
 * close a list, so such a box keeps its values, and each value has its own
 * "×". The change is cancelled.
 */
export function keepsChosenOnEscape(details: {
  reason: string;
  cancel: () => void;
}): boolean {
  if (details.reason !== "escape-key") {
    return false;
  }
  details.cancel();
  return true;
}

/** The `aria-describedby` of the box's field: the form's message, the mark, and the notes under the box. */
function describedBy(...ids: (string | undefined)[]): string | undefined {
  return ids.filter((id) => id !== undefined).join(" ") || undefined;
}

/**
 * The Publisher box, the Series box, and the Source box (brief 026, part 2,
 * steps 5 and 6, and brief 032, part 2, steps 4 and 7), on the combobox of
 * Base UI (brief 026, decision 6). Staff must choose an entry: text that is
 * not an entry is not kept, and emptying the box leaves the field empty. When
 * the typed text is not the name of an entry, the list ends with the choice
 * "Add "{text}"", which adds the name to the list and selects the new entry.
 *
 * `value` is the chosen value, or `null` for none. `held` is the value that
 * the record holds, on Edit title and on a copy's edit row. A value that is
 * not an entry of the list shows as "{name} (not in the list)", and the list
 * offers `held` first while staff have not typed, so that they can choose it
 * again.
 */
export function CatalogueBox({
  list,
  value,
  onChange,
  held,
  readOnly = false,
  className,
  input,
}: {
  list: CatalogueList;
  value: ListValue | null;
  onChange: (value: ListValue | null) => void;
  held?: ListValue | null;
  readOnly?: boolean;
  className?: string;
  input: BoxInputMarks;
}) {
  const search = useListSearch(list);
  const entry = useAddEntry(list);
  // Whether staff have typed over the chosen value since they last chose
  // one or closed the list.
  const [typed, setTyped] = useState(false);
  const actions = useRef<Combobox.Root.Actions>(null);
  const markId = useId();
  const notesId = useId();
  // The same object while the value stays, so that the combobox does not
  // take a render for a new choice and put the name back over typed text.
  const selected = useMemo(
    () => (value === null ? null : valueChoice(value)),
    [value],
  );
  const choices = boxChoices(
    search.view,
    search.text,
    held === null || held === undefined ? [] : [held],
  );
  const showsMark = showsNotInListMark(value, typed);

  return (
    <>
      <Combobox.Root<BoxChoice>
        items={choices}
        value={selected}
        isItemEqualToValue={sameChoice}
        actionsRef={actions}
        onValueChange={(next, details) => {
          if (next?.kind === "add") {
            // The choice "Add" selects nothing itself: the new entry is
            // selected once the list holds it.
            details.cancel();
            actions.current?.close();
            void entry.add(next.name, (added) => {
              setTyped(false);
              onChange(added);
            });
            return;
          }
          setTyped(false);
          entry.clearMessage();
          onChange(next === null ? null : next.value);
        }}
        // The field shows the chosen name; the mark follows it as its own text.
        itemToStringLabel={(choice) =>
          choice.kind === "add" ? choice.name : choice.value.name
        }
        // The backend chooses the entries; the box shows them as they come.
        filter={null}
        readOnly={readOnly || entry.adding}
        onOpenChange={(next, details) => {
          search.openChanged(next, details);
          if (!next) {
            // Closing the list puts the chosen name back in the field.
            setTyped(false);
          }
        }}
        onInputValueChange={(text, { reason }) => {
          if (reason === "input-change") {
            setTyped(true);
            search.typed(text);
          }
        }}
      >
        <Combobox.InputGroup
          // Pointing at the box shows the whole value, mark included.
          title={value === null ? undefined : listValueLabel(value)}
          className={cn(boxGroupClassName, "h-9", className)}
        >
          <Combobox.Input
            {...input}
            aria-describedby={describedBy(
              input["aria-describedby"],
              showsMark ? markId : undefined,
              entry.adding || entry.message !== undefined ? notesId : undefined,
            )}
            autoComplete="off"
            placeholder={boxPlaceholder}
            className="h-full min-w-0 flex-1 bg-transparent py-1 pl-3 text-ellipsis text-foreground outline-none placeholder:text-muted-foreground"
          />
          {/* A long name is cut with an ellipsis instead of the mark. */}
          {showsMark && (
            <span
              id={markId}
              className="shrink-0 pl-1 text-small whitespace-nowrap text-muted-foreground"
            >
              {notInListMark}
            </span>
          )}
          <BoxTrigger />
        </Combobox.InputGroup>
        <OpenList
          view={search.view}
          choices={choices}
          onNearEnd={search.nearEnd}
          onTryAgain={search.tryAgain}
        />
      </Combobox.Root>
      <BoxNotes id={notesId} adding={entry.adding} message={entry.message} />
    </>
  );
}

/**
 * The Tags box (brief 032, part 2, step 5): the box of `CatalogueBox`, but
 * staff may choose several entries. Each chosen entry is a label with a "×"
 * that removes it, in the order chosen, and choosing a chosen entry again
 * removes it. `held` is what the record holds, on Edit title.
 */
export function CatalogueMultiBox({
  list,
  values,
  onChange,
  held,
  readOnly = false,
  className,
  input,
}: {
  list: CatalogueList;
  values: readonly ListValue[];
  onChange: (values: ListValue[]) => void;
  held?: readonly ListValue[];
  readOnly?: boolean;
  className?: string;
  input: BoxInputMarks;
}) {
  const search = useListSearch(list);
  const entry = useAddEntry(list);
  const actions = useRef<Combobox.Root.Actions>(null);
  const notesId = useId();
  // The same array while the values stay (see `CatalogueBox`).
  const selected = useMemo(() => values.map(valueChoice), [values]);
  const choices = boxChoices(search.view, search.text, held ?? []);

  return (
    <>
      <Combobox.Root<BoxChoice, true>
        multiple
        items={choices}
        value={selected}
        isItemEqualToValue={sameChoice}
        actionsRef={actions}
        onValueChange={(next, details) => {
          if (keepsChosenOnEscape(details)) {
            return;
          }
          const add = next.find((choice) => choice.kind === "add");
          if (add !== undefined) {
            details.cancel();
            actions.current?.close();
            void entry.add(add.name, (added) => {
              onChange([...values, added]);
            });
            return;
          }
          entry.clearMessage();
          onChange(
            next.flatMap((choice) =>
              choice.kind === "value" ? [choice.value] : [],
            ),
          );
        }}
        itemToStringLabel={choiceLabel}
        filter={null}
        readOnly={readOnly || entry.adding}
        onOpenChange={search.openChanged}
        onInputValueChange={(text, { reason }) => {
          if (reason === "input-change") {
            search.typed(text);
          }
        }}
      >
        <Combobox.InputGroup className={cn(boxGroupClassName, className)}>
          <Combobox.Chips className="flex min-w-0 flex-1 flex-wrap items-center gap-1 py-[3px] pl-1.5">
            {values.map((value) => (
              <BoxChip key={value.id} label={listValueLabel(value)} />
            ))}
            <Combobox.Input
              {...input}
              aria-describedby={describedBy(
                input["aria-describedby"],
                entry.adding || entry.message !== undefined
                  ? notesId
                  : undefined,
              )}
              autoComplete="off"
              // The grey text shows only while no tag is chosen (brief 035,
              // step 6).
              placeholder={values.length === 0 ? boxPlaceholder : undefined}
              className={chipsInputClassName}
            />
          </Combobox.Chips>
          <BoxTrigger />
        </Combobox.InputGroup>
        <OpenList
          view={search.view}
          choices={choices}
          onNearEnd={search.nearEnd}
          onTryAgain={search.tryAgain}
        />
      </Combobox.Root>
      <BoxNotes id={notesId} adding={entry.adding} message={entry.message} />
    </>
  );
}
