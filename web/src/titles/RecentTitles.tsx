import { useEffect, useId, useState } from "react";
import { Link } from "react-router";
import type { Failure } from "@/api/failure";
import { FailureAlert } from "@/components/FailureAlert";
import { Button } from "@/components/ui/button";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { dash } from "@/patrons/display";
import type { TitleSummary } from "./answers";
import { loadRecentTitles } from "./titleApi";

export const noTitlesText = "No titles yet.";
export const untitledText = "No title";

type RecentList =
  | { state: "loading"; titles?: TitleSummary[] }
  | { state: "loaded"; titles: TitleSummary[] }
  | { state: "failed"; failure: Failure };

/**
 * The list "Recently added titles" of the add title page (brief 013, part 2,
 * step 3): the 10 titles that Koha added last, newest first, in the order of
 * the answer. A new `reloadKey` loads the list again, and the last list stays
 * on screen meanwhile.
 */
export function RecentTitles({ reloadKey }: { reloadKey: number }) {
  const headingId = useId();
  const [list, setList] = useState<RecentList>({ state: "loading" });
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    void loadRecentTitles(controller.signal).then((outcome) => {
      if (!controller.signal.aborted) {
        setList(
          outcome.ok
            ? { state: "loaded", titles: outcome.data }
            : { state: "failed", failure: outcome.failure },
        );
      }
    });
    return () => {
      controller.abort();
    };
  }, [reloadKey, attempt]);

  // A reload keeps the last list on screen until the new one arrives.
  const [shownKey, setShownKey] = useState(reloadKey);
  if (shownKey !== reloadKey) {
    setShownKey(reloadKey);
    setList((current) =>
      current.state === "loaded"
        ? { state: "loading", titles: current.titles }
        : { state: "loading" },
    );
  }

  let content;
  if (list.state === "failed") {
    content = (
      <div className="flex flex-col items-start gap-4">
        <FailureAlert failure={list.failure} />
        <Button
          variant="outline"
          onClick={() => {
            setList({ state: "loading" });
            setAttempt((count) => count + 1);
          }}
        >
          Try again
        </Button>
      </div>
    );
  } else if (list.state === "loaded" && list.titles.length === 0) {
    content = <p className="text-body">{noTitlesText}</p>;
  } else {
    // Before the first list arrives, the table shows its headings and no row.
    content = (
      <Table aria-busy={list.state === "loading" || undefined}>
        <TableHeader>
          <TableRow>
            <TableHead>Title</TableHead>
            <TableHead>Author</TableHead>
            <TableHead>ISBN</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {(list.titles ?? []).map((title) => (
            <TableRow key={title.id}>
              <TableCell className="font-medium whitespace-normal">
                <Link
                  to={`/titles/${encodeURIComponent(title.id)}`}
                  className="text-brand underline-offset-4 hover:underline"
                >
                  {title.title === null || title.title === ""
                    ? untitledText
                    : title.title}
                </Link>
              </TableCell>
              <TableCell className="whitespace-normal">
                {title.author ?? dash}
              </TableCell>
              <TableCell className="tabular-nums">
                {title.isbn ?? dash}
              </TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    );
  }

  return (
    <section aria-labelledby={headingId} className="flex flex-col gap-4">
      <h2 id={headingId} className="text-section-title">
        Recently added titles
      </h2>
      {content}
    </section>
  );
}
