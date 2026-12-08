import { useCallback, useEffect, useReducer, useRef, useState } from "react";
import { FailureAlert } from "@/components/FailureAlert";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent } from "@/components/ui/dialog";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import type { MemberType } from "@/members/answers";
import {
  AddMemberTypeForm,
  ChangeMemberTypeForm,
} from "@/memberTypes/MemberTypeForms";
import { loadMemberTypes } from "@/memberTypes/memberTypeApi";
import { shownAmount, shownCount } from "@/memberTypes/memberTypes";
import {
  loadingList,
  nextList,
  pressChange,
  reloadsAfterClose,
  shownRows,
  typeToChangeAfterLoad,
} from "@/memberTypes/memberTypesList";

type OpenForm = { mode: "add" } | { mode: "change"; type: MemberType } | null;

/** The member types page at /member-types (brief 004, part 2, and brief 005, part 2). */
export function MemberTypesPage() {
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
    const outcome = await loadMemberTypes(controller.signal);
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

  function change(type: MemberType) {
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
      <h1 className="text-page-title">Member types</h1>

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
            Add member type
          </Button>
          {list.state === "loaded" && rows.length === 0 ? (
            <p className="text-body">No member types yet.</p>
          ) : (
            <MemberTypesTable types={rows} onChange={change} />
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
          {form?.mode === "add" && <AddMemberTypeForm {...handlers} />}
          {form?.mode === "change" && (
            <ChangeMemberTypeForm {...handlers} type={form.type} />
          )}
        </DialogContent>
      </Dialog>
    </>
  );
}

export function MemberTypesTable({
  types,
  onChange,
}: {
  types: MemberType[];
  onChange: (type: MemberType) => void;
}) {
  const number = "text-right tabular-nums";
  return (
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead>Name</TableHead>
          <TableHead className="text-right">Book limit</TableHead>
          <TableHead className="text-right">Enrolment fee</TableHead>
          <TableHead className="text-right">Membership (months)</TableHead>
          <TableHead className="text-right">Loan days</TableHead>
          <TableHead className="text-right">Renewals</TableHead>
          <TableHead className="text-right">Renewal days</TableHead>
          <TableHead className="text-right">Fine per day</TableHead>
          <TableHead />
        </TableRow>
      </TableHeader>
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
    </Table>
  );
}
