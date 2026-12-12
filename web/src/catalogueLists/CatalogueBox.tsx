import { useEffect, useState, type Ref } from "react";
import { Combobox } from "@base-ui/react/combobox";
import { CheckIcon, ChevronDownIcon } from "lucide-react";
import { FailureAlert } from "@/components/FailureAlert";
import { Button } from "@/components/ui/button";
import { typingDelayMs } from "@/lib/searchList";
import { cn } from "@/lib/utils";
import type { CatalogueList } from "./answers";
import {
  boxChoices,
  boxPageSize,
  boxView,
  heldSearchText,
  markedHeldValue,
  notInListLabel,
  typeMoreText,
  type BoxView,
} from "./catalogueBox";
import { searchCatalogueList } from "./catalogueListApi";

/** The search that the open list runs, and how long it waits first. */
interface BoxSearch {
  text: string;
  delay: number;
}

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
 * The Publisher box and the Source box (brief 026, part 2, steps 5 and 6), on
 * the combobox of Base UI (decision 6). Opening the box, or typing in it,
 * searches the list: the box shows at most 50 entries in alphabetical order,
 * scrolls, and ends with "Type more to narrow the list." when more match.
 * Staff must choose an entry: text that is not an entry is not kept, and
 * emptying the box leaves the field empty. A failed search shows the failure
 * with "Try again" (brief 003, part 2, step 9).
 *
 * `held` is the value that the record holds now, on Edit title and on a
 * copy's edit row. When the list does not hold it, it is shown as the choice
 * "{name} (not in the list)" (step 6). `value` is the chosen name, or the
 * empty string for none.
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
  value: string;
  onChange: (name: string) => void;
  held?: string | null;
  readOnly?: boolean;
  className?: string;
  input: BoxInputMarks;
}) {
  const [open, setOpen] = useState(false);
  const [search, setSearch] = useState<BoxSearch>({ text: "", delay: 0 });
  const [view, setView] = useState<BoxView>({ kind: "waiting" });
  const [marked, setMarked] = useState<string | undefined>();

  // Step 6: the page searches the list for the record's value, cut to 100
  // characters, and marks the value when no returned entry has its name.
  useEffect(() => {
    if (held === null || held === undefined || held === "") {
      return undefined;
    }
    const controller = new AbortController();
    void searchCatalogueList(
      list,
      { text: heldSearchText(held), page: 1, pageSize: 100 },
      controller.signal,
    ).then((outcome) => {
      if (!controller.signal.aborted) {
        setMarked(markedHeldValue(held, outcome));
      }
    });
    return () => {
      controller.abort();
    };
  }, [list, held]);

  // While the list is open, it follows the search. A newer search, and
  // closing the list, abort the older one, so that its answer is ignored.
  useEffect(() => {
    if (!open) {
      return undefined;
    }
    const controller = new AbortController();
    const timer = setTimeout(() => {
      void searchCatalogueList(
        list,
        { text: search.text, page: 1, pageSize: boxPageSize },
        controller.signal,
      ).then((outcome) => {
        if (!controller.signal.aborted) {
          setView(boxView(list, search.text, outcome));
        }
      });
    }, search.delay);
    return () => {
      clearTimeout(timer);
      controller.abort();
    };
  }, [list, open, search]);

  const names = view.kind === "names" ? view.names : [];
  const choices = boxChoices(names, marked, search.text);
  const label = (name: string) =>
    name === marked ? notInListLabel(name) : name;

  return (
    <Combobox.Root<string>
      items={choices}
      value={value === "" ? null : value}
      onValueChange={(next) => {
        onChange(next ?? "");
      }}
      itemToStringLabel={label}
      // The backend chooses the entries; the box shows them as they come.
      filter={null}
      readOnly={readOnly}
      onOpenChange={(next) => {
        setOpen(next);
        if (next) {
          // An opened list shows every entry until staff type.
          setSearch({ text: "", delay: 0 });
        }
      }}
      onInputValueChange={(text, { reason }) => {
        if (reason === "input-change") {
          setSearch({ text, delay: typingDelayMs });
        }
      }}
    >
      <Combobox.InputGroup className={cn("relative w-full", className)}>
        <Combobox.Input
          {...input}
          autoComplete="off"
          className="h-9 w-full min-w-0 rounded-md border border-input bg-background py-1 pr-9 pl-3 text-body text-foreground shadow-xs transition-colors placeholder:text-muted-foreground aria-invalid:border-destructive data-changed:bg-changed"
        />
        <Combobox.Trigger
          aria-label="Open the list"
          // The field opens the list too, so the button stays out of the
          // order of the Tab key, which moves from field to field.
          tabIndex={-1}
          className="absolute top-0 right-0 flex h-9 w-9 items-center justify-center text-muted-foreground"
        >
          <ChevronDownIcon aria-hidden="true" className="size-4" />
        </Combobox.Trigger>
      </Combobox.InputGroup>
      <Combobox.Portal>
        <Combobox.Positioner sideOffset={4} align="start" className="z-50">
          <Combobox.Popup className="w-[var(--anchor-width)] min-w-60 max-w-[var(--available-width)] rounded-md border border-border bg-background text-body text-foreground shadow-md outline-none">
            <div className="max-h-[min(var(--available-height),20rem)] overflow-y-auto overscroll-contain py-1">
              <Combobox.List>
                {choices.map((name, index) => (
                  <Combobox.Item
                    // Two entries may have the same name (decision 4).
                    key={`${String(index)}-${name}`}
                    index={index}
                    value={name}
                    className="grid cursor-default grid-cols-[1rem_1fr] items-center gap-2 px-2 py-1.5 outline-none select-none data-highlighted:bg-muted"
                  >
                    <Combobox.ItemIndicator className="col-start-1">
                      <CheckIcon aria-hidden="true" className="size-4" />
                    </Combobox.ItemIndicator>
                    <span className="col-start-2 break-words">
                      {label(name)}
                    </span>
                  </Combobox.Item>
                ))}
              </Combobox.List>
              <BoxFooter
                view={view}
                onTryAgain={() => {
                  setSearch((current) => ({ text: current.text, delay: 0 }));
                }}
              />
            </div>
          </Combobox.Popup>
        </Combobox.Positioner>
      </Combobox.Portal>
    </Combobox.Root>
  );
}

/** What follows the entries: "Type more to narrow the list.", a text in their place, or a failure. */
function BoxFooter({
  view,
  onTryAgain,
}: {
  view: BoxView;
  onTryAgain: () => void;
}) {
  switch (view.kind) {
    case "waiting":
      return null;
    case "names":
      return view.more ? (
        <p className="px-2 py-1.5 text-small text-muted-foreground">
          {typeMoreText}
        </p>
      ) : null;
    case "message":
      return (
        <p role="status" className="px-2 py-1.5 text-muted-foreground">
          {view.text}
        </p>
      );
    case "failed":
      return (
        <div className="flex flex-col items-start gap-2 p-2">
          <FailureAlert failure={view.failure} />
          {view.canRetry && (
            <Button variant="outline" size="sm" onClick={onTryAgain}>
              Try again
            </Button>
          )}
        </div>
      );
  }
}
