import { useCallback, useEffect, useId, useRef, useState } from "react";
import { LoadFailure } from "@/components/LoadFailure";
import { PagingLine } from "@/components/PagingLine";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import { ChoicesBox } from "@/components/ChoicesBox";
import { LinkedText } from "@/components/LinkedText";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import {
  NativeSelect,
  NativeSelectOption,
} from "@/components/ui/native-select";
import { TableBody, TableCell, TableRow } from "@/components/ui/table";
import { searchHistory } from "@/history/historyApi";
import {
  allEventsText,
  barcodeHint,
  barcodeMaxLength,
  cardNumberHint,
  chosenEvents,
  enterTexts,
  eventChoices,
  historyRows,
  historySearch,
  historyTotalLine,
  noEventsMessage,
  noEventMatchText,
  noFilters,
  noMatch,
  orderChoice,
  orderChoices,
  sameFilters,
  titleHint,
  titleMaxLength,
  type HistoryFilters,
} from "@/history/history";
import type { HistoryPage as HistoryAnswer } from "@/history/answers";
import { notDigitsMessage } from "@/home/findPatron";
import { isRefusal, shownData } from "@/lib/load";
import { rowNumber } from "@/lib/paging";
import { typingDelayMs } from "@/lib/searchList";
import { usePagedLoad, type Paged } from "@/lib/useLoad";
import { useWindowPageSize } from "@/lib/useWindowPageSize";

/**
 * A row holds one line of text: the line (20px), the cell's 6px above and
 * below it (brief 015, part 2, step 2), and the row's 1px line.
 */
const rowHeight = 20 + 2 * 6 + 1;

/** The columns of the history, each as wide as its content (FE-009). */
const historyColumns: TableColumn[] = [
  { key: "number", header: "#", className: "text-right" },
  { key: "when", header: "When" },
  { key: "event", header: "Event" },
  { key: "title", header: "Title" },
  { key: "barcode", header: "Barcode" },
  { key: "patron", header: "Patron" },
];

/**
 * What the field "Card number" shows under it, in red (brief 049, part 2,
 * steps 9 and 10): the frontend's message for text that is not digits, or
 * the backend's text when no patron has the card number.
 */
type CardMessage =
  | { kind: "none" }
  | { kind: "not-digits" }
  | { kind: "no-patron"; text: string };

/**
 * The page "History", `/history` (brief 034, part 2, steps 1 to 5, brief
 * 035, part 4, brief 049, part 2, steps 4 and 6 to 11, and brief 053, part
 * 2): one page of what happened in the library, in the chosen order, sized
 * to the window (FE-008), with the filters "Event", "Order", "From", "To",
 * "Card number", "Title", and "Barcode".
 */
export function HistoryPage() {
  // What the filters show, and what the table was last asked for. A change of
  // "Event" or "Order" applies at once; a change of a date applies once staff
  // stop typing, so that a date that is only half typed is not sent. The card
  // number, the title, and the barcode apply together, only with Enter, so
  // `filters` holds the texts last applied, and `cardText`, `titleText`, and
  // `barcodeText` what the fields show. The texts go only in the request
  // body, never in the address.
  const [filters, setFilters] = useState<HistoryFilters>(noFilters);
  const [applied, setApplied] = useState<HistoryFilters>(noFilters);
  const [cardText, setCardText] = useState("");
  const [titleText, setTitleText] = useState("");
  const [barcodeText, setBarcodeText] = useState("");
  const [cardMessage, setCardMessage] = useState<CardMessage>({
    kind: "none",
  });
  // The backend's text when no copy, or too many copies, match the title
  // and the barcode (brief 053, steps 7 and 8).
  const [copyMessage, setCopyMessage] = useState<string>();
  // Whether the last answer said that nothing can match the texts applied:
  // no patron has the card number, or no copy or too many copies match. It
  // stays while the next search runs, so that the table and the total do
  // not flicker when staff change another filter (brief 049, step 10, and
  // brief 053, steps 7 and 8).
  const [noRows, setNoRows] = useState(false);
  // Whether staff changed "Card number", or "Title" or "Barcode", since they
  // last pressed Enter.
  const cardEdited = useRef(false);
  const copyEdited = useRef(false);
  const [pageSize, setPageSize] = useState<number>();
  const listArea = useRef<HTMLDivElement>(null);
  const load = useCallback(
    async (page: number, size: number, signal: AbortSignal) => {
      const outcome = await searchHistory(
        historySearch(applied, page, size),
        signal,
      );
      if (signal.aborted) {
        return outcome;
      }
      const found = outcome.ok ? undefined : noMatch(outcome.failure);
      setNoRows(found !== undefined);
      // The backend's text shows while the fields still hold the texts that
      // were applied (FE-002).
      if (found?.field === "card" && !cardEdited.current) {
        setCardMessage({ kind: "no-patron", text: found.text });
      }
      if (found?.field === "copies" && !copyEdited.current) {
        setCopyMessage(found.text);
      }
      return outcome;
    },
    [applied],
  );
  const { state: list, setPage, reload } = usePagedLoad(load, pageSize);
  const formId = useId();
  const refusalId = `${formId}-refusal`;
  const copyMessageId = `${formId}-copy-message`;

  // The page size fits the window; a changed size starts again at page 1 (FE-008).
  useWindowPageSize(listArea, rowHeight, (size) => {
    if (size !== pageSize) {
      setPageSize(size);
      setPage(1);
    }
  });

  // A change of "Event" or "Order" applies at once and shows page 1 (brief
  // 034, step 4, and brief 035, step 9).
  function change(next: HistoryFilters) {
    setFilters(next);
    setApplied(next);
    setPage(1);
  }

  useEffect(() => {
    if (sameFilters(filters, applied)) {
      return undefined;
    }
    const timer = setTimeout(() => {
      setApplied(filters);
      setPage(1);
    }, typingDelayMs);
    return () => {
      clearTimeout(timer);
    };
  }, [filters, applied]);

  // Enter in "Card number", "Title", or "Barcode" applies the three texts
  // and shows page 1, or shows the message for a card number that is not
  // digits and sends nothing (brief 049, steps 7 to 9, and brief 053, step 2).
  function applyTexts() {
    const entered = enterTexts(filters, {
      cardNumber: cardText,
      title: titleText,
      barcode: barcodeText,
    });
    if (entered.kind === "not-digits") {
      setCardMessage({ kind: "not-digits" });
      return;
    }
    cardEdited.current = false;
    copyEdited.current = false;
    setCardMessage({ kind: "none" });
    setCopyMessage(undefined);
    change(entered.filters);
  }

  // The messages of brief 053, steps 7 and 8, go as soon as staff change
  // "Title" or "Barcode".
  function changeCopyText() {
    copyEdited.current = true;
    setCopyMessage(undefined);
  }

  const shown = shownData(list);
  // "Too many copies" is a 400 too, but it shows as brief 053, step 8, says.
  const refusal =
    list.state === "failed" &&
    isRefusal(list.failure) &&
    noMatch(list.failure) === undefined
      ? list.failure
      : undefined;
  let cardMessageText: string | undefined;
  if (cardMessage.kind === "not-digits") {
    cardMessageText = notDigitsMessage;
  } else if (cardMessage.kind === "no-patron") {
    cardMessageText = cardMessage.text;
  }

  let content;
  if (refusal !== undefined) {
    // The refusal shows under the filters, and the table shows nothing.
    content = undefined;
  } else if (noRows && shown === undefined) {
    // Nothing can match the texts applied: the table shows no rows (brief
    // 049, step 10, and brief 053, steps 7 and 8).
    content = (
      <HistoryTable shown={undefined} busy={list.state === "loading"} />
    );
  } else if (list.state === "failed") {
    content = <LoadFailure failure={list.failure} onTryAgain={reload} />;
  } else if (shown === undefined) {
    // Before the first page arrives, the table shows its headings and no row.
    content = <HistoryTable shown={undefined} busy />;
  } else if (shown.total === 0) {
    content = <p className="text-body">{noEventsMessage}</p>;
  } else {
    content = (
      <div className="flex flex-col gap-3">
        <HistoryTable shown={shown} busy={list.state === "loading"} />
        <PagingLine
          list={{ ...shown, rowCount: shown.events.length }}
          onPage={setPage}
        />
      </div>
    );
  }

  return (
    <div className="flex flex-col gap-4">
      <div className="flex items-baseline gap-4">
        <h1 className="text-page-title">History</h1>
        {(shown !== undefined || noRows) && (
          <p className="text-body font-medium tabular-nums">
            {historyTotalLine(shown?.total ?? 0)}
          </p>
        )}
      </div>

      <div
        role="search"
        aria-label="Filter the history"
        className="flex flex-col gap-1.5"
      >
        <div className="flex flex-wrap items-start gap-4">
          <div className="flex flex-col gap-1.5">
            <Label htmlFor={`${formId}-event`}>Event</Label>
            <ChoicesBox
              className="w-80"
              choices={eventChoices}
              values={filters.events}
              onChange={(ids) => {
                change({ ...filters, events: chosenEvents(ids) });
              }}
              input={{ id: `${formId}-event` }}
              // "All events" shows only while no event is chosen (step 7).
              placeholder={
                filters.events.length === 0 ? allEventsText : undefined
              }
              noMatchText={noEventMatchText}
            />
          </div>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor={`${formId}-order`}>Order</Label>
            <NativeSelect
              id={`${formId}-order`}
              className="w-40"
              value={filters.order}
              onChange={(event) => {
                change({ ...filters, order: orderChoice(event.target.value) });
              }}
            >
              {orderChoices.map((choice) => (
                <NativeSelectOption key={choice.value} value={choice.value}>
                  {choice.label}
                </NativeSelectOption>
              ))}
            </NativeSelect>
          </div>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor={`${formId}-from`}>From</Label>
            <Input
              id={`${formId}-from`}
              type="date"
              value={filters.from}
              aria-invalid={refusal !== undefined || undefined}
              aria-describedby={refusal === undefined ? undefined : refusalId}
              onChange={(event) => {
                setFilters({ ...filters, from: event.target.value });
              }}
            />
          </div>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor={`${formId}-to`}>To</Label>
            <Input
              id={`${formId}-to`}
              type="date"
              value={filters.to}
              aria-invalid={refusal !== undefined || undefined}
              aria-describedby={refusal === undefined ? undefined : refusalId}
              onChange={(event) => {
                setFilters({ ...filters, to: event.target.value });
              }}
            />
          </div>
          <TextFilter
            id={`${formId}-card`}
            label="Card number"
            className="w-40"
            value={cardText}
            hint={cardNumberHint}
            message={cardMessageText}
            onChange={(text) => {
              setCardText(text);
              cardEdited.current = true;
              // The messages of brief 049, steps 9 and 10, go as soon as staff change the text.
              setCardMessage({ kind: "none" });
            }}
            onEnter={applyTexts}
          />
          <TextFilter
            id={`${formId}-title`}
            label="Title"
            className="w-64"
            value={titleText}
            maxLength={titleMaxLength}
            hint={titleHint}
            describedBy={copyMessage === undefined ? undefined : copyMessageId}
            onChange={(text) => {
              setTitleText(text);
              changeCopyText();
            }}
            onEnter={applyTexts}
          />
          <TextFilter
            id={`${formId}-barcode`}
            label="Barcode"
            className="w-40"
            value={barcodeText}
            maxLength={barcodeMaxLength}
            hint={barcodeHint}
            describedBy={copyMessage === undefined ? undefined : copyMessageId}
            onChange={(text) => {
              setBarcodeText(text);
              changeCopyText();
            }}
            onEnter={applyTexts}
          />
        </div>
        {copyMessage !== undefined && (
          <p id={copyMessageId} className="text-small text-destructive">
            {copyMessage}
          </p>
        )}
        {refusal !== undefined && (
          <p id={refusalId} className="text-small text-destructive">
            <span className="font-medium">{refusal.title}</span>
            {refusal.detail !== undefined && ` ${refusal.detail}`}
          </p>
        )}
      </div>

      <div ref={listArea}>{content}</div>
    </div>
  );
}

/**
 * A text field of the filters that applies with Enter, with its line under
 * it, and with `message` in red above that line. A field whose message is
 * shown elsewhere names it in `describedBy`.
 */
function TextFilter({
  id,
  label,
  className,
  value,
  maxLength,
  hint,
  message,
  describedBy,
  onChange,
  onEnter,
}: {
  id: string;
  label: string;
  className: string;
  value: string;
  maxLength?: number;
  hint: string;
  message?: string | undefined;
  describedBy?: string | undefined;
  onChange: (text: string) => void;
  onEnter: () => void;
}) {
  const hintId = `${id}-hint`;
  const messageId = `${id}-message`;
  const invalidBy = message === undefined ? describedBy : messageId;
  return (
    <div className="flex flex-col gap-1.5">
      <Label htmlFor={id}>{label}</Label>
      <Input
        id={id}
        type="text"
        className={className}
        autoComplete="off"
        maxLength={maxLength}
        value={value}
        aria-invalid={invalidBy !== undefined || undefined}
        aria-describedby={
          invalidBy === undefined ? hintId : `${invalidBy} ${hintId}`
        }
        onChange={(event) => {
          onChange(event.target.value);
        }}
        onKeyDown={(event) => {
          if (event.key === "Enter") {
            event.preventDefault();
            onEnter();
          }
        }}
      />
      {message !== undefined && (
        <p id={messageId} className="text-small text-destructive">
          {message}
        </p>
      )}
      <p id={hintId} className="text-small text-muted-foreground">
        {hint}
      </p>
    </div>
  );
}

function HistoryTable({
  shown,
  busy,
}: {
  shown: Paged<HistoryAnswer> | undefined;
  busy: boolean;
}) {
  return (
    <ResizableTable
      storageKey="history"
      columns={historyColumns}
      aria-busy={busy || undefined}
    >
      <TableBody>
        {shown !== undefined &&
          historyRows(shown.events).map((row, index) => (
            <TableRow key={row.key}>
              <TableCell className="text-right text-muted-foreground tabular-nums">
                {rowNumber(shown, index)}
              </TableCell>
              <TableCell className="tabular-nums">{row.when}</TableCell>
              <TableCell>{row.event}</TableCell>
              <TableCell>
                <LinkedText cell={row.title} />
              </TableCell>
              <TableCell>
                <LinkedText cell={row.barcode} />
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
