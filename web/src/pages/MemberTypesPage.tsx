import { useCallback, useEffect, useRef, useState } from "react";
import { api } from "@/api/api";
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
import { FailurePanel } from "@/failure/FailurePanel";
import { noAnswer, settle, type Failure } from "@/failure/failure";
import {
  AddMemberTypeForm,
  ChangeMemberTypeForm,
} from "@/memberTypes/MemberTypeForms";
import {
  readMemberTypes,
  shownAmount,
  shownCount,
  type MemberType,
} from "@/memberTypes/memberTypes";

type List =
  | { state: "loading" }
  | { state: "loaded"; types: MemberType[] }
  | { state: "failed"; failure: Failure };

type OpenForm = { mode: "add" } | { mode: "change"; type: MemberType } | null;

/** The member types page at /member-types (brief 004, part 2). */
export function MemberTypesPage() {
  const [list, setList] = useState<List>({ state: "loading" });
  const [form, setForm] = useState<OpenForm>(null);
  const [busy, setBusy] = useState(false);
  // Counts the loads of the list, so that only the answer of the latest is shown.
  const loads = useRef(0);
  // Whether the open form sent a request. After a failure the type may have
  // changed in Koha, so closing such a form loads the list again.
  const sent = useRef(false);

  const load = useCallback(async () => {
    const current = ++loads.current;
    const result = await settle(() => api.GET("/api/v1/member-types"));
    if (current !== loads.current) {
      return;
    }
    if (!result.ok) {
      setList({ state: "failed", failure: result.failure });
      return;
    }
    const types = readMemberTypes(result.data);
    setList(
      types === null
        ? { state: "failed", failure: noAnswer }
        : { state: "loaded", types },
    );
  }, []);

  useEffect(() => {
    void load();
    return () => {
      loads.current++;
    };
  }, [load]);

  function open(next: NonNullable<OpenForm>) {
    sent.current = false;
    setForm(next);
  }

  function close(saved: boolean) {
    setForm(null);
    if (saved || sent.current) {
      void load();
    }
  }

  const handlers = {
    busy,
    onBusyChange: setBusy,
    onSent: () => {
      sent.current = true;
    },
    onSaved: () => {
      close(true);
    },
  };

  return (
    <>
      <h1 className="text-page-title">Member types</h1>

      {list.state === "loading" && (
        <p className="text-body text-muted-foreground" role="status">
          Loading…
        </p>
      )}

      {list.state === "failed" && (
        <div className="flex flex-col items-start gap-4">
          <FailurePanel failure={list.failure} />
          <Button
            variant="outline"
            onClick={() => {
              setList({ state: "loading" });
              void load();
            }}
          >
            Try again
          </Button>
        </div>
      )}

      {list.state === "loaded" && (
        <div className="flex flex-col items-start gap-4">
          <Button
            onClick={() => {
              open({ mode: "add" });
            }}
          >
            Add member type
          </Button>
          {list.types.length === 0 ? (
            <p className="text-body">No member types yet.</p>
          ) : (
            <MemberTypesTable
              types={list.types}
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
            close(false);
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

function MemberTypesTable({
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
