import { useCallback, useRef, useState } from "react";
import { PatronTypesIcon } from "@/components/ColourIcons";
import { PageHeading } from "@/components/IconHeading";
import { LoadFailure } from "@/components/LoadFailure";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent } from "@/components/ui/dialog";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import {
  TableBody,
  TableCell,
  TableHead,
  TableRow,
} from "@/components/ui/table";
import { useLoad } from "@/lib/useLoad";
import type { PatronType } from "@/patrons/answers";
import {
  AddPatronTypeForm,
  ChangePatronTypeForm,
} from "@/patronTypes/PatronTypeForms";
import { loadPatronTypes } from "@/patronTypes/patronTypeApi";
import {
  fineCapNotice,
  shownAmount,
  shownCount,
  shownFineCap,
  shownMembership,
} from "@/patronTypes/patronTypes";
import {
  pressChange,
  reloadsAfterClose,
  shownRows,
  typeToChangeAfterLoad,
} from "@/patronTypes/patronTypesList";

type OpenForm = { mode: "add" } | { mode: "change"; type: PatronType } | null;

/** The patron types page at /patron-types (brief 004, part 2, and brief 005, part 2). */
export function PatronTypesPage() {
  const [form, setForm] = useState<OpenForm>(null);
  const [busy, setBusy] = useState(false);
  // Whether the open form sent a request.
  const sent = useRef(false);
  // The type whose "Change" was pressed last while a load ran (brief 005,
  // part 2, step 7). Its form opens when the load ends.
  const waitingChange = useRef<string | undefined>(undefined);

  const open = useCallback((next: NonNullable<OpenForm>) => {
    waitingChange.current = undefined;
    sent.current = false;
    setForm(next);
  }, []);

  const load = useCallback(
    async (signal: AbortSignal) => {
      const outcome = await loadPatronTypes(signal);
      if (!signal.aborted) {
        const type = typeToChangeAfterLoad(waitingChange.current, outcome);
        waitingChange.current = undefined;
        if (type !== undefined) {
          open({ mode: "change", type });
        }
      }
      return outcome;
    },
    [open],
  );
  const { state: list, reload } = useLoad(load);

  const rows = shownRows(list);

  function change(type: PatronType) {
    const press = pressChange(list, type);
    if (press.kind === "open") {
      open({ mode: "change", type: press.type });
    } else {
      waitingChange.current = press.id;
    }
  }

  function close() {
    setForm(null);
    if (reloadsAfterClose(sent.current)) {
      reload();
    }
  }

  const handlers = {
    busy,
    onBusyChange: setBusy,
    onSent: () => {
      sent.current = true;
    },
    onSaved: close,
  };

  return (
    <>
      <PageHeading icon={PatronTypesIcon}>Patron types</PageHeading>

      {list.state === "failed" && (
        <LoadFailure failure={list.failure} onTryAgain={reload} />
      )}

      {rows !== undefined && (
        <div className="flex flex-col items-start gap-4">
          <Button
            onClick={() => {
              open({ mode: "add" });
            }}
          >
            Add patron type
          </Button>
          {list.state === "loaded" && rows.length === 0 ? (
            <p className="text-body">No patron types yet.</p>
          ) : (
            <PatronTypesTable types={rows} onChange={change} />
          )}
        </div>
      )}

      <Dialog
        open={form !== null}
        onOpenChange={(isOpen) => {
          // While the form waits for an answer, it stays open: "Close" and
          // Escape do nothing (brief 005, part 2, step 6).
          if (!isOpen && !busy) {
            close();
          }
        }}
        disablePointerDismissal
      >
        <DialogContent>
          {form?.mode === "add" && <AddPatronTypeForm {...handlers} />}
          {form?.mode === "change" && (
            <ChangePatronTypeForm {...handlers} type={form.type} />
          )}
        </DialogContent>
      </Dialog>
    </>
  );
}

const right = "text-right";

/** The columns of the table, each as wide as its content (FE-009). */
const patronTypeColumns: TableColumn[] = [
  { key: "name", header: "Name" },
  { key: "bookLimit", header: "Book limit", className: right },
  {
    key: "enrolmentFee",
    header: "Enrolment fee",
    className: right,
  },
  { key: "deposit", header: "Deposit", className: right },
  { key: "membershipMonths", header: "Membership" },
  { key: "loanDays", header: "Loan days", className: right },
  { key: "renewals", header: "Renewals", className: right },
  { key: "renewalDays", header: "Renewal days", className: right },
  { key: "finePerDay", header: "Fine per day", className: right },
  { key: "fineCap", header: "Fine cap per book", className: right },
  {
    key: "reservationsAllowed",
    header: "Reservations",
    className: right,
  },
  { key: "pickupDays", header: "Pickup days", className: right },
  {
    key: "actions",
    header: <span className="sr-only">Actions</span>,
  },
];

export function PatronTypesTable({
  types,
  onChange,
}: {
  types: PatronType[];
  onChange: (type: PatronType) => void;
}) {
  const number = "text-right tabular-nums";
  return (
    <ResizableTable storageKey="patronTypes" columns={patronTypeColumns}>
      <TableBody>
        {types.map((type) => (
          <TableRow key={type.id}>
            <TableHead
              scope="row"
              className="text-body font-medium text-foreground"
            >
              {type.name}
            </TableHead>
            <TableCell className={number}>
              {shownCount(type.bookLimit)}
            </TableCell>
            <TableCell className={number}>
              {shownAmount(type.enrolmentFee)}
            </TableCell>
            <TableCell className={number}>
              {shownAmount(type.deposit)}
            </TableCell>
            <TableCell>{shownMembership(type.membershipMonths)}</TableCell>
            <TableCell className={number}>
              {shownCount(type.loanDays)}
            </TableCell>
            <TableCell className={number}>
              {shownCount(type.renewals)}
            </TableCell>
            <TableCell className={number}>
              {shownCount(type.renewalDays)}
            </TableCell>
            <TableCell className={number}>
              {shownAmount(type.finePerDay)}
            </TableCell>
            <FineCapCell type={type} />
            <TableCell className={number}>
              {shownCount(type.reservationsAllowed)}
            </TableCell>
            <TableCell className={number}>
              {shownCount(type.pickupDays)}
            </TableCell>
            <TableCell className="text-right">
              <Button
                variant="outline"
                size="sm"
                onClick={() => {
                  onChange(type);
                }}
              >
                Change
              </Button>
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </ResizableTable>
  );
}

/**
 * The cell of the column "Fine cap per book": the cap that Koha holds, and below it, in
 * yellow, what a save would set when the cap or the price limit differs
 * (brief 051, part 2, steps 1 and 2).
 */
function FineCapCell({ type }: { type: PatronType }) {
  const notice = fineCapNotice(type);
  return (
    <TableCell className="text-right tabular-nums">
      <div className="truncate">{shownFineCap(type.fineCap)}</div>
      {notice !== undefined && (
        // The yellow of brief 051 is the warning colour, as on the panel
        // "Checked in" (brief 044).
        <div className="truncate text-small text-warning">{notice}</div>
      )}
    </TableCell>
  );
}
