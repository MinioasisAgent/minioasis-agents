import { useEffect, useId, useRef, useState, type SyntheticEvent } from "react";
import { Link, useLocation } from "react-router";
import { FailureAlert } from "@/components/FailureAlert";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { searchPatrons } from "@/patrons/patronApi";
import {
  emptySearchMessage,
  isEmptySearch,
  noMatchMessage,
  rememberSearch,
  rememberedSearch,
  searchView,
  type ResultRow,
  type SearchView,
} from "@/patrons/patronSearch";

/**
 * The find patron page, `/patrons` (brief 006, part 2). Each history entry
 * gets its own page: choosing "Find patron" in the sidebar while the page
 * shows makes a new entry at the same address, which starts the search over,
 * and Back to an older entry shows that entry's remembered search (step 8).
 */
export function FindPatronPage() {
  const entry = useLocation().key;
  return <FindPatronSearch key={entry} entry={entry} />;
}

function FindPatronSearch({ entry }: { entry: string }) {
  const inputId = useId();
  const messageId = `${inputId}-message`;
  // Back from a patron's page shows the same text and result again (step 8).
  const [initial] = useState(() => rememberedSearch(entry));
  const [text, setText] = useState(initial?.text ?? "");
  const [view, setView] = useState<SearchView>(
    initial?.view ?? { kind: "none" },
  );
  const [searching, setSearching] = useState(false);
  const input = useRef<HTMLInputElement>(null);
  // The search that runs. Set at once, so that one press is one request.
  const running = useRef<AbortController | undefined>(undefined);
  // The text of the last search sent, which "Try again" sends again (step 7).
  const lastSearch = useRef(initial?.text ?? "");

  useEffect(
    () => () => {
      running.current?.abort();
    },
    [],
  );

  async function search(searchText: string) {
    if (running.current !== undefined) {
      return;
    }
    if (isEmptySearch(searchText)) {
      setView({ kind: "empty-text" });
      input.current?.focus();
      return;
    }

    const controller = new AbortController();
    running.current = controller;
    lastSearch.current = searchText;
    setView({ kind: "none" });
    setSearching(true);
    const outcome = await searchPatrons(searchText, controller.signal);
    if (controller.signal.aborted) {
      return;
    }
    running.current = undefined;
    const next = searchView(outcome);
    rememberSearch({ entry, text: searchText, view: next });
    setSearching(false);
    setView(next);
    if (next.kind === "invalid") {
      input.current?.focus();
    }
  }

  function submit(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    void search(text);
  }

  const boxMessage = view.kind === "empty-text" || view.kind === "invalid";

  return (
    <div className="flex max-w-7xl flex-col gap-4">
      <h1 className="text-page-title">Find patron</h1>

      <form
        noValidate
        role="search"
        aria-label="Find patron"
        onSubmit={submit}
        className="flex max-w-xl flex-col gap-1.5"
      >
        <Label htmlFor={inputId}>Card number, name, IC, or mobile</Label>
        <div className="flex items-center gap-3">
          <Input
            ref={input}
            id={inputId}
            type="text"
            autoFocus
            autoComplete="off"
            value={text}
            onChange={(event) => {
              setText(event.target.value);
              // The message for an empty box goes as soon as the box holds text (FE-007).
              if (
                view.kind === "empty-text" &&
                !isEmptySearch(event.target.value)
              ) {
                setView({ kind: "none" });
              }
            }}
            aria-invalid={boxMessage || undefined}
            aria-describedby={boxMessage ? messageId : undefined}
          />
          <Button type="submit">Search</Button>
        </div>
        {view.kind === "empty-text" && (
          <p id={messageId} className="text-small text-destructive">
            {emptySearchMessage}
          </p>
        )}
        {view.kind === "invalid" && (
          <p id={messageId} className="text-small text-destructive">
            <span className="font-medium">{view.failure.title}</span>
            {view.failure.detail !== undefined && ` ${view.failure.detail}`}
          </p>
        )}
        {searching && (
          <p role="status" className="text-muted-foreground">
            Searching…
          </p>
        )}
      </form>

      {view.kind === "failed" && (
        <div className="flex flex-col items-start gap-4">
          <FailureAlert failure={view.failure} />
          <Button
            variant="outline"
            onClick={() => {
              void search(lastSearch.current);
            }}
          >
            Try again
          </Button>
        </div>
      )}

      {view.kind === "found" &&
        (view.rows.length === 0 ? (
          <p className="text-body">{noMatchMessage}</p>
        ) : (
          <div className="flex flex-col gap-2">
            {view.moreLine !== undefined && (
              <p className="text-body">{view.moreLine}</p>
            )}
            <ResultsTable rows={view.rows} />
          </div>
        ))}
    </div>
  );
}

/** The patrons found, in the order of the answer. Choosing a row opens the patron's page. */
export function ResultsTable({ rows }: { rows: ResultRow[] }) {
  return (
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead>Card number</TableHead>
          <TableHead>Name</TableHead>
          <TableHead>Chinese name</TableHead>
          <TableHead>IC</TableHead>
          <TableHead>Mobile</TableHead>
          <TableHead>Patron type</TableHead>
          <TableHead>Expiry date</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {rows.map((row) => (
          // The link covers the whole row, so that a click anywhere on it opens the patron.
          <TableRow
            key={row.id}
            className="relative cursor-pointer has-[a:focus-visible]:bg-muted/50"
          >
            <TableCell className="tabular-nums">{row.cardNumber}</TableCell>
            <TableCell className="font-medium">
              <Link
                to={`/patrons/${encodeURIComponent(row.id)}`}
                className="outline-none after:absolute after:inset-0 focus-visible:underline"
              >
                {row.name}
              </Link>
            </TableCell>
            <TableCell>{row.chineseName}</TableCell>
            <TableCell>{row.ic}</TableCell>
            <TableCell>{row.mobile}</TableCell>
            <TableCell>{row.patronType}</TableCell>
            <TableCell className="tabular-nums">
              {row.expiryDate}
              {row.expired && (
                <span className="ml-2 rounded-md bg-destructive/10 px-1.5 py-0.5 text-small font-medium text-destructive">
                  Expired
                </span>
              )}
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}
