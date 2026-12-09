import { useEffect, useState } from "react";
import { CircleCheckIcon } from "lucide-react";
import { useLocation } from "react-router";
import { FailureAlert } from "@/components/FailureAlert";
import { Alert, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { readTitleRemoved, titleRemovedText } from "@/titles/editTitle";
import { RecentTitles } from "@/titles/RecentTitles";
import { TitleForm } from "@/titles/TitleForm";
import { loadTitleLists } from "@/titles/titleApi";
import {
  noMaterialTypesMessage,
  titleListsState,
  type TitleListsState,
} from "@/titles/titleForm";

/**
 * The add title page, `/titles/new` (brief 013, part 2, steps 2 to 9). After
 * a title is removed, it shows the panel "Title removed" (brief 014, part 2,
 * step 6).
 */
export function AddTitlePage() {
  const removed = readTitleRemoved(useLocation().state);
  const [attempt, setAttempt] = useState(0);
  const [lists, setLists] = useState<TitleListsState | undefined>(undefined);
  // A new number loads "Recently added titles" again (step 9).
  const [recentLoad, setRecentLoad] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    void loadTitleLists(controller.signal).then(
      ([materialTypes, languages]) => {
        if (!controller.signal.aborted) {
          setLists(titleListsState(materialTypes, languages));
        }
      },
    );
    return () => {
      controller.abort();
    };
  }, [attempt]);

  function tryAgain() {
    setLists(undefined);
    setAttempt((count) => count + 1);
  }

  return (
    <div className="flex max-w-5xl flex-col gap-6">
      <h1 className="text-page-title">Add title</h1>
      {removed && (
        <Alert role="status" variant="success" className="max-w-2xl">
          <CircleCheckIcon aria-hidden="true" />
          <AlertTitle>{titleRemovedText}</AlertTitle>
        </Alert>
      )}
      <AddTitleContent
        lists={lists}
        onTryAgain={tryAgain}
        onTitleMayHaveBeenAdded={() => {
          setRecentLoad((count) => count + 1);
        }}
      />
      <RecentTitles reloadKey={recentLoad} />
    </div>
  );
}

/**
 * What the page shows for the state of its two lists (step 4). The form keeps
 * its place in the tree while the lists load, fail, and load again, so that
 * what staff typed meanwhile stays.
 */
export function AddTitleContent({
  lists,
  onTryAgain,
  onTitleMayHaveBeenAdded,
}: {
  lists: TitleListsState | undefined;
  onTryAgain: () => void;
  onTitleMayHaveBeenAdded: () => void;
}) {
  if (lists?.kind === "empty") {
    return (
      <Alert>
        <AlertTitle>{noMaterialTypesMessage}</AlertTitle>
      </Alert>
    );
  }

  const ready = lists?.kind === "ready" ? lists : undefined;
  return (
    <>
      {lists?.kind === "failed" && (
        <div className="flex flex-col items-start gap-4">
          <FailureAlert failure={lists.failure} />
          <Button variant="outline" onClick={onTryAgain}>
            Try again
          </Button>
        </div>
      )}
      <TitleForm
        materialTypes={ready?.materialTypes ?? []}
        languages={ready?.languages ?? []}
        onTitleMayHaveBeenAdded={onTitleMayHaveBeenAdded}
      />
    </>
  );
}
