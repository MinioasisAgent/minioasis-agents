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
  offersActions,
  reloadsAfterClose,
  shownRows,
} from "@/memberTypes/memberTypesList";

type OpenForm = { mode: "add" } | { mode: "change"; type: MemberType } | null;

/** The member types page at /member-types (brief 004, part 2). */
export function MemberTypesPage() {
  const [list, dispatch] = useReducer(nextList, loadingList);
  const [form, setForm] = useState<OpenForm>(null);
  const [busy, setBusy] = useState(false);
  // The load of the list that runs. A new load, and leaving the page, abort it,
  // so that only the answer of the latest load is shown.
  const loading = useRef<AbortController | undefined>(undefined);
  // Whether the open form sent a request.
  const sent = useRef(false);
  // Where the focus goes when a form closes and a load starts: the button
  // that opened the form is then disabled, and cannot take the focus.
  const heading = useRef<HTMLHeadingElement>(null);
  const reloading = useRef(false);

  // Every load first disables the actions, so that none is offered on rows
  // that the load is about to replace.
  const load = useCallback(async () => {
    loading.current?.abort();
    const controller = new AbortController();
    loading.current = controller;
    dispatch({ kind: "load-started" });
    const outcome = await loadMemberTypes(controller.signal);
    if (!controller.signal.aborted) {
      dispatch({ kind: "load-ended", outcome });
    }
  }, []);

  useEffect(() => {
    void load();
    return () => {
      loading.current?.abort();
    };
  }, [load]);

  const rows = shownRows(list);
  const actions = offersActions(list);

  function open(next: NonNullable<OpenForm>) {
    if (!actions) {
      return;
    }
    sent.current = false;
    setForm(next);
  }

  function close() {
    setForm(null);
    reloading.current = reloadsAfterClose(sent.current);
    if (reloading.current) {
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
      <h1 ref={heading} tabIndex={-1} className="text-page-title">
        Member types
      </h1>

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
            disabled={!actions}
            onClick={() => {
              open({ mode: "add" });
            }}
          >
            Add member type
          </Button>
          {list.state === "loaded" && rows.length === 0 ? (
            <p className="text-body">No member types yet.</p>
          ) : (
            <MemberTypesTable
              types={rows}
              actions={actions}
              onChange={(type) => {
                open({ mode: "change", type });
              }}
            />
          )}
        </div>
      )}

      <Dialog
        open={form !== null}
        onOpenChange={(isOpen) => {
          // While the form waits for an answer, it stays open.
          if (!isOpen && !busy) {
            close();
          }
        }}
        disablePointerDismissal
      >
        <DialogContent
          // The trigger is disabled while the list loads again; the focus
          // then goes to the page's heading, where Enter does nothing.
          finalFocus={() => (reloading.current ? heading.current : true)}
        >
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
  actions,
  onChange,
}: {
  types: MemberType[];
  actions: boolean;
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
                disabled={!actions}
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
