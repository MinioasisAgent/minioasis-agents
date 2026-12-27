import { useId, useRef, useState, type SyntheticEvent } from "react";
import {
  CircleAlertIcon,
  CircleCheckIcon,
  TriangleAlertIcon,
} from "lucide-react";
import { FailureAlert } from "@/components/FailureAlert";
import { LinkedText } from "@/components/LinkedText";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { emptyBarcodeMessage, isEmptyBarcode } from "@/loans/loans";
import type { BookReturn } from "./answers";
import { returnBook } from "./returnApi";
import {
  createReturnSender,
  damagedAfterPress,
  returnedPanel,
  type ReturnedTone,
  type ReturnPlace,
  type ReturnView,
} from "./returns";

/**
 * The return form and its result panel (brief 008, part 2, steps 3 to 9),
 * in three places. All three have the box "Damaged" (brief 044, part 2,
 * steps 1 and 2, and brief 047, part 2, step 2).
 *
 * - `returnBooks`: the page "Check in", with the label "Barcode" and the
 *   focus when the page opens.
 * - `home`: the card "Check in" of the home page (brief 043, part 2, step 2,
 *   and brief 047, part 2, step 1), with the placeholder "Scan a barcode",
 *   no focus when the page opens, and its own sentences after a server
 *   failure.
 * - `patron`: the tab "Check in" of the patron's page (brief 017, part 2,
 *   step 13), as `home`, except that it takes the focus when it is drawn,
 *   that is, when staff choose the tab.
 *
 * `onAnswer` receives each answer, so that the page reloads what it shows.
 */
export function ReturnForm({
  place,
  onAnswer,
}: {
  place: ReturnPlace;
  onAnswer: (view: ReturnView) => void;
}) {
  const onReturnBooks = place === "returnBooks";
  // On the home page, the cursor starts in "Find a patron" (brief 043, part 2, step 2).
  const takesFocus = place !== "home";
  const inputId = useId();
  const messageId = `${inputId}-message`;
  const [barcode, setBarcode] = useState("");
  const [damaged, setDamaged] = useState(false);
  const [empty, setEmpty] = useState(false);
  const [view, setView] = useState<ReturnView>({ kind: "none" });
  const [returning, setReturning] = useState(false);
  const input = useRef<HTMLInputElement>(null);
  // One sender for the page's life: it ignores a press while a return runs (step 4).
  const [press] = useState(() => createReturnSender(returnBook, place));

  async function submit(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    const pressed = press(barcode, damaged);
    setDamaged(damagedAfterPress(pressed, damaged));
    if (pressed.kind === "ignored") {
      return;
    }
    input.current?.focus();
    if (pressed.kind === "empty") {
      setEmpty(true);
      return;
    }

    // The box empties at once and keeps the focus (step 4).
    setBarcode("");
    setEmpty(false);
    setView({ kind: "none" });
    setReturning(true);
    const next = await pressed.answer;
    setReturning(false);
    setView(next);
    input.current?.focus();
    onAnswer(next);
  }

  return (
    <>
      <form
        noValidate
        aria-label={onReturnBooks ? "Check in a book" : "Check in"}
        onSubmit={(event) => {
          void submit(event);
        }}
        className="flex flex-col gap-1.5"
      >
        {onReturnBooks && <Label htmlFor={inputId}>Barcode</Label>}
        <div className="flex flex-wrap items-center gap-3">
          <Input
            ref={input}
            // A barcode field keeps 320px (brief 015, part 2, step 2).
            className="w-80"
            id={inputId}
            type="text"
            autoFocus={takesFocus}
            autoComplete="off"
            placeholder={onReturnBooks ? undefined : "Scan a barcode"}
            aria-label={onReturnBooks ? undefined : "Barcode"}
            value={barcode}
            onChange={(event) => {
              setBarcode(event.target.value);
              // The message for an empty box goes as soon as it holds text (FE-007).
              if (empty && !isEmptyBarcode(event.target.value)) {
                setEmpty(false);
              }
            }}
            aria-invalid={empty || undefined}
            aria-describedby={empty ? messageId : undefined}
          />
          <Button type="submit">Check in</Button>
          {/* Brief 044, part 2, step 1. A toggle gives the focus back to
              Barcode, so that the next scan goes there. The row wraps, so
              that the box moves to the next line in a narrow card. */}
          <label className="flex items-center gap-2 text-body">
            <input
              type="checkbox"
              className="size-4 accent-primary"
              checked={damaged}
              onChange={(event) => {
                setDamaged(event.target.checked);
                input.current?.focus();
              }}
            />
            Damaged
          </label>
        </div>
        {empty && (
          <p id={messageId} className="text-small text-destructive">
            {emptyBarcodeMessage}
          </p>
        )}
        {returning && (
          <p role="status" className="text-muted-foreground">
            Checking in…
          </p>
        )}
      </form>

      {view.kind === "returned" && (
        <ReturnedAlert bookReturn={view.bookReturn} />
      )}
      {view.kind === "refused" && <FailureAlert failure={view.failure} />}
      {view.kind === "failed" && (
        <FailureAlert failure={view.failure}>
          <AlertDescription>{view.sentence}</AlertDescription>
        </FailureAlert>
      )}
    </>
  );
}

/** The colour and icon of each tone of the panel (brief 044, part 2, step 3). */
const toneLooks = {
  "on-time": { variant: "success", Icon: CircleCheckIcon },
  damaged: { variant: "warning", Icon: TriangleAlertIcon },
  late: { variant: "destructive", Icon: CircleAlertIcon },
} as const satisfies Record<ReturnedTone, unknown>;

/** The panel "Checked in" (brief 008, steps 5 and 6, and brief 044, part 2, steps 3 and 4). */
export function ReturnedAlert({ bookReturn }: { bookReturn: BookReturn }) {
  const { tone, heading, notes, rows, reservation } = returnedPanel(bookReturn);
  const { variant, Icon } = toneLooks[tone];

  return (
    <Alert role="status" variant={variant} className="max-w-xl">
      <Icon aria-hidden="true" />
      <AlertTitle>{heading}</AlertTitle>
      {notes.map((note) => (
        <AlertDescription key={note} className="font-bold">
          {note}
        </AlertDescription>
      ))}
      <AlertDescription>
        <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1">
          {rows.map((row) => (
            <div key={row.label} className="contents">
              <dt className="text-muted-foreground">{row.label}</dt>
              <dd>
                <LinkedText cell={row.value} />
              </dd>
            </div>
          ))}
        </dl>
      </AlertDescription>
      {reservation !== undefined && (
        <AlertDescription
          className={
            reservation.kind === "set-aside"
              ? "font-bold"
              : "font-bold text-destructive"
          }
        >
          {reservation.kind === "set-aside"
            ? reservation.parts.map((part, index) => (
                // The parts never change order, so their place is their key.
                <LinkedText key={index} cell={part} />
              ))
            : reservation.text}
        </AlertDescription>
      )}
    </Alert>
  );
}
