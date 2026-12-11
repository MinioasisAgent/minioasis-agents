import { useCallback, useEffect, useReducer, useRef, useState } from "react";
import { FailureAlert } from "@/components/FailureAlert";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent } from "@/components/ui/dialog";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import {
  TableBody,
  TableCell,
  TableHead,
  TableRow,
} from "@/components/ui/table";
import type { PatronType } from "@/patrons/answers";
import {
  AddPatronTypeForm,
  ChangePatronTypeForm,
} from "@/patronTypes/PatronTypeForms";
import { loadPatronTypes } from "@/patronTypes/patronTypeApi";
import { shownAmount, shownCount } from "@/patronTypes/patronTypes";
import {
  loadingList,
  nextList,
  pressChange,
  reloadsAfterClose,
  shownRows,
  typeToChangeAfterLoad,
} from "@/patronTypes/patronTypesList";

type OpenForm = { mode: "add" } | { mode: "change"; type: PatronType } | null;

/** The patron types page at /patron-types (brief 004, part 2, and brief 005, part 2). */
export function PatronTypesPage() {
  const [list, dispatch] = useReducer(nextList, loadingList);
  const [form, setForm] = useState<OpenForm>(null);
  const [busy, setBusy] = useState(false);
  // The load of the list that runs. A new load, and leaving the page, abort it,
  // so that only the answer of the latest load is shown.
  const loading = useRef<AbortController | undefined>(undefined);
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

  const load = useCallback(async () => {
    loading.current?.abort();
    const controller = new AbortController();
    loading.current = controller;
    dispatch({ kind: "load-started" });
    const outcome = await loadPatronTypes(controller.signal);
    if (controller.signal.aborted) {
      return;
    }
    dispatch({ kind: "load-ended", outcome });
    const type = typeToChangeAfterLoad(waitingChange.current, outcome);
    waitingChange.current = undefined;
    if (type !== undefined) {
      open({ mode: "change", type });
    }
  }, [open]);

  useEffect(() => {
    void load();
    return () => {
      loading.current?.abort();
    };
  }, [load]);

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
      void load();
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
      <h1 className="text-page-title">Patron types</h1>

      {list.state === "failed" && (
        <div className="flex flex-col items-start gap-4">
          <FailureAlert failure={list.failure} />
          <Button
            variant="outline"
            onClick={() => {
              void load();
            }}
          >
            Try again
          </Button>
        </div>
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

/** The columns of the table, with their normal widths (FE-009). */
const patronTypeColumns: TableColumn[] = [
  { key: "name", header: "Name", width: 200 },
  { key: "bookLimit", header: "Book limit", width: 104, className: right },
  {
    key: "enrolmentFee",
    header: "Enrolment fee",
    width: 124,
    className: right,
  },
  {
    key: "membershipMonths",
    header: "Membership (months)",
    width: 192,
    className: right,
  },
  { key: "loanDays", header: "Loan days", width: 104, className: right },
  { key: "renewals", header: "Renewals", width: 104, className: right },
  { key: "renewalDays", header: "Renewal days", width: 120, className: right },
  { key: "finePerDay", header: "Fine per day", width: 116, className: right },
  {
    key: "reservationsAllowed",
    header: "Reservations",
    width: 120,
    className: right,
  },
  { key: "pickupDays", header: "Pickup days", width: 112, className: right },
  {
    key: "actions",
    header: <span className="sr-only">Actions</span>,
    width: 104,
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
              {shownCount(type.membershipMonths)}
            </TableCell>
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
