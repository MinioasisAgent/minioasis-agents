import { useCallback, useEffect, useId, useRef, useState } from "react";
import { ChargesIcon, FinesIcon, MoneyIcon } from "@/components/ColourIcons";
import { PageHeading } from "@/components/IconHeading";
import { IconText } from "@/components/IconText";
import { LinkedText } from "@/components/LinkedText";
import { PagedSection } from "@/components/PagedSection";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { TableBody, TableCell, TableRow } from "@/components/ui/table";
import { isRefusal, notLoaded, type Loaded } from "@/lib/load";
import { typingDelayMs } from "@/lib/searchList";
import { usePagedLoad } from "@/lib/useLoad";
import { useWindowPageSize } from "@/lib/useWindowPageSize";
import type { MoneyTotals } from "@/money/answers";
import {
  canAskFor,
  dateMissingMessage,
  depositRows,
  depositsHeldNote,
  depositsTotalLine,
  entriesTotalLine,
  entryRows,
  samePeriod,
  stateForDates,
  todayOnly,
  totalGroups,
  type DepositRow,
  type EntryRow,
  type Period,
} from "@/money/money";
import { searchDepositsHeld, searchMoney } from "@/money/moneyApi";

/** A row holds one line of text, as on History: the line (20px), the cell's 6px above and below it, and the row's 1px line. */
const rowHeight = 20 + 2 * 6 + 1;

/**
 * The page "Money", `/money` (brief 061, part 2, steps 1 to 5): the totals of
 * a period with its entries, and the deposits held at the end of its last
 * day. The two parts are two requests, so each shows its own failure.
 */
export function MoneyPage() {
  // What the two fields show, and the period that the page last asked for. A
  // change of a date applies once staff stop typing, so that a date that is
  // only half typed is not sent.
  const [dates, setDates] = useState<Period>(() => todayOnly(new Date()));
  const [asked, setAsked] = useState<Period>(dates);
  // Both tables take the page size that fits below the top of "Entries" (FE-008).
  const [pageSize, setPageSize] = useState<number>();
  const listArea = useRef<HTMLDivElement>(null);

  const loadEntries = useCallback(
    async (page: number, size: number, signal: AbortSignal) => {
      const outcome = await searchMoney(
        { ...asked, page, pageSize: size },
        signal,
      );
      return outcome.ok
        ? {
            ok: true as const,
            data: {
              period: asked,
              totals: outcome.data.totals,
              total: outcome.data.total,
              rows: entryRows(outcome.data.entries),
            },
          }
        : outcome;
    },
    [asked],
  );
  const loadDeposits = useCallback(
    async (page: number, size: number, signal: AbortSignal) => {
      const outcome = await searchDepositsHeld(
        { on: asked.to, page, pageSize: size },
        signal,
      );
      return outcome.ok
        ? {
            ok: true as const,
            data: {
              period: asked,
              total: outcome.data.total,
              rows: depositRows(outcome.data.deposits),
            },
          }
        : outcome;
    },
    [asked],
  );
  const entries = usePagedLoad(loadEntries, pageSize);
  const deposits = usePagedLoad(loadDeposits, pageSize);
  const setEntriesPage = entries.setPage;
  const setDepositsPage = deposits.setPage;

  useWindowPageSize(listArea, rowHeight, (size) => {
    if (size !== pageSize) {
      setPageSize(size);
      setEntriesPage(1);
      setDepositsPage(1);
    }
  });

  // A change of a date loads both parts again at page 1 (step 1). A field
  // that holds no whole date sends nothing.
  useEffect(() => {
    if (samePeriod(dates, asked) || !canAskFor(dates)) {
      return undefined;
    }
    const timer = setTimeout(() => {
      setAsked(dates);
      setEntriesPage(1);
      setDepositsPage(1);
    }, typingDelayMs);
    return () => {
      clearTimeout(timer);
    };
  }, [dates, asked, setEntriesPage, setDepositsPage]);

  const entriesState = stateForDates(entries.state, asked, dates);
  // The refusal of the dates shows under the fields, and the totals and the
  // entries show nothing, as on History.
  const refusal =
    entriesState.state === "failed" && isRefusal(entriesState.failure)
      ? entriesState.failure
      : undefined;
  const shownEntries = refusal === undefined ? entriesState : notLoaded;

  const formId = useId();
  const refusalId = `${formId}-refusal`;

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-col gap-4">
        <PageHeading icon={MoneyIcon}>Money</PageHeading>
        <div
          role="search"
          aria-label="Period"
          className="flex flex-col gap-1.5"
        >
          <div className="flex flex-wrap items-start gap-4">
            <DateField
              id={`${formId}-from`}
              label="From"
              value={dates.from}
              refusalId={refusal === undefined ? undefined : refusalId}
              onChange={(from) => {
                setDates({ ...dates, from });
              }}
            />
            <DateField
              id={`${formId}-to`}
              label="To"
              value={dates.to}
              refusalId={refusal === undefined ? undefined : refusalId}
              onChange={(to) => {
                setDates({ ...dates, to });
              }}
            />
          </div>
          {refusal !== undefined && (
            <p id={refusalId} className="text-small text-destructive">
              <span className="font-medium">{refusal.title}</span>
              {refusal.detail !== undefined && ` ${refusal.detail}`}
            </p>
          )}
        </div>
      </div>

      <Totals state={shownEntries} to={asked.to} />

      <PagedSection
        icon={ChargesIcon}
        heading="Entries"
        totalLine={entriesTotalLine}
        emptyLine="No entries."
        paged={{ ...entries, state: shownEntries }}
        listArea={listArea}
        table={(rows, busy) => <EntriesTable rows={rows} busy={busy} />}
      />

      <div className="flex flex-col gap-4">
        <PagedSection
          icon={FinesIcon}
          heading="Deposits held"
          totalLine={depositsTotalLine}
          emptyLine="No deposits held."
          paged={{
            ...deposits,
            state: stateForDates(deposits.state, asked, dates),
          }}
          table={(rows, busy) => <DepositsTable rows={rows} busy={busy} />}
        />
        <p className="text-body text-muted-foreground">{depositsHeldNote}</p>
      </div>
    </div>
  );
}

/** "From" or "To" (step 1). An empty field says so below it (FE-007). `refusalId` names the refusal of both dates while it shows. */
function DateField({
  id,
  label,
  value,
  refusalId,
  onChange,
}: {
  id: string;
  label: string;
  value: string;
  refusalId: string | undefined;
  onChange: (value: string) => void;
}) {
  const lineId = `${id}-line`;
  const empty = value === "";
  return (
    <div className="flex flex-col gap-1.5">
      <Label htmlFor={id}>{label}</Label>
      <Input
        id={id}
        type="date"
        value={value}
        aria-invalid={empty || refusalId !== undefined || undefined}
        aria-describedby={empty ? lineId : refusalId}
        onChange={(event) => {
          onChange(event.target.value);
        }}
      />
      {empty && (
        <p id={lineId} className="text-small text-destructive">
          {dateMissingMessage}
        </p>
      )}
    </div>
  );
}

/** The totals of the period (step 2). `to` is the last day that the page asked for. */
function Totals({
  state,
  to,
}: {
  state: Loaded<{ totals: MoneyTotals }>;
  to: string;
}) {
  return (
    <div
      aria-busy={state.state === "loading" || undefined}
      className="flex flex-wrap items-start gap-x-12 gap-y-4 rounded-xl border border-border p-4"
    >
      {totalGroups(state, to).map((rows) => (
        <dl
          key={rows[0]?.label}
          className="grid grid-cols-[max-content_minmax(6rem,max-content)] gap-x-6 gap-y-2"
        >
          {rows.map(({ label, value }) => (
            <div key={label} className="contents">
              <dt className="text-label text-muted-foreground">{label}</dt>
              <dd className="text-right font-medium tabular-nums">{value}</dd>
            </div>
          ))}
        </dl>
      ))}
    </div>
  );
}

const entryColumns: TableColumn[] = [
  { key: "when", header: "When" },
  { key: "entry", header: "Entry" },
  { key: "patron", header: "Patron" },
  { key: "amount", header: "Amount", className: "text-right" },
  { key: "cash", header: "Cash", className: "text-right" },
  { key: "deposit", header: "Deposit", className: "text-right" },
];

function EntriesTable({ rows, busy }: { rows: EntryRow[]; busy: boolean }) {
  return (
    <ResizableTable
      storageKey="moneyEntries"
      columns={entryColumns}
      aria-busy={busy || undefined}
    >
      <TableBody>
        {rows.map((row) => (
          <TableRow key={row.key}>
            <TableCell className="tabular-nums">{row.when}</TableCell>
            <TableCell>
              <IconText icon={row.icon} text={row.entry} />
            </TableCell>
            <TableCell className="tabular-nums">
              <LinkedText cell={row.patron} />
            </TableCell>
            <TableCell className="text-right tabular-nums">
              {row.amount}
            </TableCell>
            <TableCell className="text-right tabular-nums">
              {row.cash}
            </TableCell>
            <TableCell className="text-right tabular-nums">
              {row.deposit}
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </ResizableTable>
  );
}

const depositColumns: TableColumn[] = [
  { key: "patron", header: "Patron" },
  { key: "held", header: "Deposit held", className: "text-right" },
  { key: "owes", header: "Owes today", className: "text-right" },
];

function DepositsTable({ rows, busy }: { rows: DepositRow[]; busy: boolean }) {
  return (
    <ResizableTable
      storageKey="depositsHeld"
      columns={depositColumns}
      aria-busy={busy || undefined}
    >
      <TableBody>
        {rows.map((row) => (
          <TableRow key={row.id}>
            <TableCell className="tabular-nums">
              <LinkedText cell={row.patron} />
            </TableCell>
            <TableCell className="text-right tabular-nums">
              {row.held}
            </TableCell>
            <TableCell className="text-right tabular-nums">
              {row.owes}
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </ResizableTable>
  );
}
