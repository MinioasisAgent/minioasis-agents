import { useEffect, useId, useRef, useState, type SyntheticEvent } from "react";
import { CircleCheckIcon, TriangleAlertIcon } from "lucide-react";
import { FailureAlert } from "@/components/FailureAlert";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import type { Loan } from "./answers";
import { renewLoan, renewLoanByBarcode } from "./loanApi";
import { emptyBarcodeMessage, isEmptyBarcode } from "./loans";
import {
  keepsRenewalBarcode,
  mayHaveBeenRenewedSentence,
  noRenewalMessages,
  renewAll,
  renewAllMessages,
  renewalMessages,
  type RenewalBusy,
  type RenewalMessages,
} from "./renewals";

export interface Renewals {
  busy: RenewalBusy;
  messages: RenewalMessages;
  /** A row's "Renew" (step 2). */
  renewRow: (loan: Loan) => void;
  /** The tab's "Renew" (step 4). Resolves to the messages, or to undefined when another renewal runs and the press is ignored. */
  renewBarcode: (barcode: string) => Promise<RenewalMessages | undefined>;
  /** "Renew all" over the loans in the order of the table (step 3). */
  renewAll: (loans: Loan[]) => void;
}

/**
 * The three ways to renew of brief 021, part 2, which share one state, so
 * that while any renewal runs every renewal control ignores further presses
 * (FE-007), and a new renewal replaces the messages of the previous one.
 * `onLoansChanged` reloads "Books on loan" when a renewal ends, whatever its
 * outcome. Leaving the page stops "Renew all" before its next book (decision
 * 2); a request already sent runs to its end.
 */
export function useRenewals(
  patronId: string,
  onLoansChanged: () => void,
): Renewals {
  const [busy, setBusy] = useState<RenewalBusy>({ kind: "idle" });
  const [messages, setMessages] = useState<RenewalMessages>(noRenewalMessages);
  // Set at once, before React renders, so that one press is one request.
  const running = useRef(false);
  // True once the page has gone.
  const gone = useRef(false);

  useEffect(() => {
    gone.current = false;
    return () => {
      gone.current = true;
    };
  }, []);

  function start(next: RenewalBusy): boolean {
    if (running.current) {
      return false;
    }
    running.current = true;
    setBusy(next);
    setMessages(noRenewalMessages);
    return true;
  }

  function end(next: RenewalMessages) {
    running.current = false;
    if (gone.current) {
      return;
    }
    setBusy({ kind: "idle" });
    setMessages(next);
    onLoansChanged();
  }

  async function renewOne(
    busyNow: RenewalBusy,
    send: () => ReturnType<typeof renewLoan>,
  ): Promise<RenewalMessages | undefined> {
    if (!start(busyNow)) {
      return undefined;
    }
    const next = renewalMessages(await send());
    end(next);
    return next;
  }

  return {
    busy,
    messages,
    renewRow: (loan) => {
      void renewOne({ kind: "row", itemId: loan.itemId }, () =>
        renewLoan(patronId, loan.itemId),
      );
    },
    renewBarcode: (barcode) =>
      renewOne({ kind: "tab" }, () => renewLoanByBarcode(patronId, barcode)),
    renewAll: (loans) => {
      const total = loans.length;
      if (total === 0 || !start({ kind: "all", n: 1, total })) {
        return;
      }
      void renewAll(
        loans,
        (loan) => renewLoan(patronId, loan.itemId),
        (n) => {
          setBusy({ kind: "all", n, total });
        },
        () => gone.current,
      ).then((result) => {
        end(renewAllMessages(result));
      });
    },
  };
}

/** The messages of the latest renewal, above "Books on loan" (steps 3, 5, 6, and 7). */
export function RenewalMessagesView({
  messages,
}: {
  messages: RenewalMessages;
}) {
  switch (messages.kind) {
    case "none":
      return null;
    case "renewed":
      return (
        <Alert role="status" variant="success" className="max-w-2xl">
          <CircleCheckIcon aria-hidden="true" />
          <AlertTitle>{messages.line}</AlertTitle>
        </Alert>
      );
    case "refused":
      return (
        <div className="max-w-2xl">
          <FailureAlert failure={messages.failure} />
        </div>
      );
    case "failed":
      return (
        <div className="max-w-2xl">
          <FailureAlert failure={messages.failure}>
            <AlertDescription>{mayHaveBeenRenewedSentence}</AlertDescription>
          </FailureAlert>
        </div>
      );
    case "all-ended": {
      const allRenewed = messages.notRenewed.length === 0;
      return (
        <div className="flex max-w-2xl flex-col gap-4">
          {messages.failure !== undefined && (
            <FailureAlert failure={messages.failure} />
          )}
          <Alert role="status" variant={allRenewed ? "success" : "warning"}>
            {allRenewed ? (
              <CircleCheckIcon aria-hidden="true" />
            ) : (
              <TriangleAlertIcon aria-hidden="true" />
            )}
            <AlertTitle>{messages.line}</AlertTitle>
            {!allRenewed && (
              <AlertDescription>
                <ul className="list-disc pl-5">
                  {messages.notRenewed.map((line, index) => (
                    // A book can appear once only, but the line is not a
                    // stable key on its own, so the position is part of it.
                    <li key={`${String(index)}-${line}`}>{line}</li>
                  ))}
                </ul>
              </AlertDescription>
            )}
          </Alert>
        </div>
      );
    }
  }
}

/**
 * The tab "Renew" (brief 021, part 2, step 4): the barcode form of brief 007,
 * part 2, steps 2 to 4 and 6, with the button "Renew". Its messages show
 * above "Books on loan"; only "Scan or type a barcode." shows below the field.
 */
export function RenewBook({ renewals }: { renewals: Renewals }) {
  const inputId = useId();
  const messageId = `${inputId}-message`;
  const [barcode, setBarcode] = useState("");
  const [empty, setEmpty] = useState(false);
  const input = useRef<HTMLInputElement>(null);
  const renewing = renewals.busy.kind === "tab";

  async function renew() {
    if (isEmptyBarcode(barcode)) {
      setEmpty(true);
      input.current?.focus();
      return;
    }
    const next = await renewals.renewBarcode(barcode);
    if (next === undefined) {
      return;
    }
    if (keepsRenewalBarcode(next)) {
      // Selected, so that the next scan replaces it (brief 007, step 6).
      input.current?.focus();
      input.current?.select();
    } else {
      setBarcode("");
      input.current?.focus();
    }
  }

  function submit(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    void renew();
  }

  return (
    <form noValidate onSubmit={submit} className="flex flex-col gap-1.5">
      <Label htmlFor={inputId}>Barcode</Label>
      <div className="flex items-center gap-3">
        <Input
          ref={input}
          // A barcode field keeps 320px (brief 015, part 2, step 2).
          className="w-80"
          id={inputId}
          type="text"
          autoFocus
          autoComplete="off"
          // While a request runs, the field keeps the barcode that was sent.
          readOnly={renewing}
          value={barcode}
          onChange={(event) => {
            setBarcode(event.target.value);
            // The message for an empty field goes as soon as it holds text (FE-007).
            if (empty && !isEmptyBarcode(event.target.value)) {
              setEmpty(false);
            }
          }}
          aria-invalid={empty || undefined}
          aria-describedby={empty ? messageId : undefined}
        />
        <Button type="submit">Renew</Button>
      </div>
      {empty && (
        <p id={messageId} className="text-small text-destructive">
          {emptyBarcodeMessage}
        </p>
      )}
      {renewing && (
        <p role="status" className="text-muted-foreground">
          Renewing…
        </p>
      )}
    </form>
  );
}
