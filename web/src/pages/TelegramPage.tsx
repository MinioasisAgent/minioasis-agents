import { useCallback, useEffect, useId, useRef, useState } from "react";
import { CircleCheckIcon } from "lucide-react";
import type { Outcome } from "@/api/settle";
import { RemoveIcon, TelegramIcon } from "@/components/ColourIcons";
import { ConfirmByTyping } from "@/components/ConfirmByTyping";
import { FailureAlert } from "@/components/FailureAlert";
import { PageHeading } from "@/components/IconHeading";
import { LinkedText } from "@/components/LinkedText";
import { LoadFailure } from "@/components/LoadFailure";
import { PagingLine } from "@/components/PagingLine";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import { TextFilter } from "@/components/TextFilter";
import { Alert, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { TableBody, TableCell, TableRow } from "@/components/ui/table";
import { shownData } from "@/lib/load";
import { rowNumber } from "@/lib/paging";
import { usePagedLoad, type Paged } from "@/lib/useLoad";
import { useWindowPageSize } from "@/lib/useWindowPageSize";
import type { TelegramLinkPage } from "@/telegram/answers";
import {
  deleteTelegramLink,
  searchTelegramLinks,
} from "@/telegram/telegramLinkApi";
import {
  enterSearch,
  noLinksMessage,
  notNumberMessage,
  pageInsteadOf,
  removalView,
  searchMaxLength,
  telegramLinkRow,
  telegramLinkSearch,
  telegramTotalLine,
  type RemovalView,
  type TelegramLinkRow,
} from "@/telegram/telegramLinks";

/** A row holds one line of text and a small button: 32px, the cell's 6px above and below it, and the row's 1px line. */
const rowHeight = 32 + 2 * 6 + 1;

/** The columns of the list, each as wide as its content (FE-009). The last has no heading (step 2). */
const columns: TableColumn[] = [
  { key: "number", header: "#", className: "text-right" },
  { key: "patron", header: "Patron" },
  { key: "chatId", header: "Chat ID" },
  { key: "reminder", header: "Reminder" },
  { key: "registered", header: "Registered" },
  {
    key: "actions",
    header: <span className="sr-only">Actions</span>,
  },
];

/** One page of links, with the text that it was searched with. */
type FoundLinks = TelegramLinkPage & { text: string };

/**
 * The page "Telegram", `/telegram` (brief 062, part 2): the Telegram chats
 * that are linked to patrons, one page at a time, sized to the window
 * (FE-008), with a search by card number or chat ID and "Remove" on each row.
 */
export function TelegramPage() {
  const [typed, setTyped] = useState("");
  const [notNumber, setNotNumber] = useState(false);
  // The text last applied with Enter. Each Enter makes a new object, so that
  // the same text searches again. The text goes only in the request body,
  // never in the address.
  const [applied, setApplied] = useState({ text: "" });
  const [pageSize, setPageSize] = useState<number>();
  const listArea = useRef<HTMLDivElement>(null);
  const load = useCallback(
    async (
      page: number,
      size: number,
      signal: AbortSignal,
    ): Promise<Outcome<FoundLinks>> => {
      const { text } = applied;
      const outcome = await searchTelegramLinks(
        telegramLinkSearch(text, page, size),
        signal,
      );
      return outcome.ok
        ? { ok: true, data: { ...outcome.data, text } }
        : outcome;
    },
    [applied],
  );
  const { state: list, setPage, reload } = usePagedLoad(load, pageSize);
  const searchId = useId();

  const [view, setView] = useState<RemovalView>({ kind: "none" });
  // The chat whose removal runs, whose button reads "Removing…".
  const [pending, setPending] = useState<string>();
  // The row whose "Remove" asks first. It stays set while the dialog closes,
  // so that the question keeps its text.
  const [toRemove, setToRemove] = useState<TelegramLinkRow>();
  const [asking, setAsking] = useState(false);
  // Set at once, so that one press is one request (FE-007).
  const running = useRef(false);

  // The page size fits the window; a changed size starts again at page 1 (FE-008).
  useWindowPageSize(listArea, rowHeight, (size) => {
    if (size !== pageSize) {
      setPageSize(size);
      setPage(1);
    }
  });

  const shown = shownData(list);
  const otherPage = shown === undefined ? undefined : pageInsteadOf(shown);

  // A page past the end, such as after the removal of its only link, gives
  // way to the last page (step 6).
  useEffect(() => {
    if (otherPage !== undefined) {
      setPage(otherPage);
    }
  }, [otherPage, setPage]);

  function search() {
    const entered = enterSearch(typed);
    if (entered.kind === "not-number") {
      setNotNumber(true);
      return;
    }
    setApplied({ text: entered.text });
    setPage(1);
  }

  async function remove(row: TelegramLinkRow) {
    if (running.current) {
      return;
    }
    running.current = true;
    setView({ kind: "none" });
    setPending(row.chatId);
    const next = removalView(await deleteTelegramLink(row.chatId), row);
    running.current = false;
    setPending(undefined);
    setView(next);
    if (next.reloads) {
      reload();
    }
  }

  let content;
  if (list.state === "failed") {
    content = <LoadFailure failure={list.failure} onTryAgain={reload} />;
  } else if (shown?.total === 0) {
    content = <p className="text-body">{noLinksMessage(shown.text)}</p>;
  } else {
    // Before the first page arrives, the table shows its headings and no row.
    content = (
      <div className="flex flex-col gap-3">
        <LinksTable
          shown={shown}
          busy={list.state === "loading"}
          pending={pending}
          onRemove={(row) => {
            if (!running.current) {
              setToRemove(row);
              setAsking(true);
            }
          }}
        />
        {shown !== undefined && otherPage === undefined && (
          <PagingLine
            list={{ ...shown, rowCount: shown.links.length }}
            onPage={setPage}
          />
        )}
      </div>
    );
  }

  return (
    <div className="flex flex-col gap-4">
      <div className="flex items-baseline gap-4">
        <PageHeading icon={TelegramIcon}>Telegram</PageHeading>
        {shown !== undefined && (
          <p className="text-body font-medium tabular-nums">
            {telegramTotalLine(shown.total)}
          </p>
        )}
      </div>

      <div role="search" aria-label="Find a Telegram chat">
        <TextFilter
          id={searchId}
          label="Card number or chat ID"
          className="w-64"
          value={typed}
          maxLength={searchMaxLength}
          message={notNumber ? notNumberMessage : undefined}
          onChange={(text) => {
            setTyped(text);
            // The message goes as soon as staff change the text, as on the page History.
            setNotNumber(false);
          }}
          onEnter={search}
        />
      </div>

      <RemovalPanel view={view} />

      <div ref={listArea}>{content}</div>

      <Dialog
        open={asking}
        onOpenChange={(open) => {
          if (!open) {
            setAsking(false);
          }
        }}
      >
        <DialogContent>
          <DialogHeader>
            <DialogTitle icon={RemoveIcon}>
              Remove this Telegram chat?
            </DialogTitle>
            <DialogDescription>{toRemove?.removeText}</DialogDescription>
          </DialogHeader>
          <ConfirmByTyping
            actionLabel="Remove"
            destructive
            onConfirm={() => {
              setAsking(false);
              if (toRemove !== undefined) {
                void remove(toRemove);
              }
            }}
          />
        </DialogContent>
      </Dialog>
    </div>
  );
}

/** What the last "Remove" did (steps 6, 8, and 9). */
function RemovalPanel({ view }: { view: RemovalView }) {
  switch (view.kind) {
    case "none":
      return null;
    case "removed":
      return (
        <Alert role="status" variant="success" className="max-w-2xl">
          <CircleCheckIcon aria-hidden="true" />
          <AlertTitle>{view.line}</AlertTitle>
        </Alert>
      );
    case "failed":
      return <FailureAlert failure={view.failure} />;
  }
}

function LinksTable({
  shown,
  busy,
  pending,
  onRemove,
}: {
  shown: Paged<FoundLinks> | undefined;
  busy: boolean;
  pending: string | undefined;
  onRemove: (row: TelegramLinkRow) => void;
}) {
  return (
    <ResizableTable
      storageKey="telegramLinks"
      columns={columns}
      aria-busy={busy || undefined}
    >
      <TableBody>
        {shown !== undefined &&
          shown.links.map(telegramLinkRow).map((row, index) => (
            <TableRow key={row.chatId}>
              <TableCell className="text-right text-muted-foreground tabular-nums">
                {rowNumber(shown, index)}
              </TableCell>
              <TableCell className="tabular-nums">
                <LinkedText cell={row.patron} />
              </TableCell>
              <TableCell className="tabular-nums">{row.chatId}</TableCell>
              <TableCell>{row.reminder}</TableCell>
              <TableCell className="tabular-nums">{row.registered}</TableCell>
              <TableCell className="text-right">
                <Button
                  variant="outline"
                  size="sm"
                  onClick={() => {
                    onRemove(row);
                  }}
                >
                  {pending === row.chatId ? "Removing…" : "Remove"}
                </Button>
              </TableCell>
            </TableRow>
          ))}
      </TableBody>
    </ResizableTable>
  );
}
