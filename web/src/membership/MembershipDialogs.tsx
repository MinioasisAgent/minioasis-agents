import { useEffect, useId, useRef, useState, type ReactNode } from "react";
import { TriangleAlertIcon, XIcon } from "lucide-react";
import {
  RenewMembershipIcon,
  TerminateIcon,
  UpgradeIcon,
} from "@/components/ColourIcons";
import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { FailureAlert } from "@/components/FailureAlert";
import { LoadFailure } from "@/components/LoadFailure";
import { LeaveGuard } from "@/components/LeaveGuard";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogClose,
  DialogContent,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Label } from "@/components/ui/label";
import {
  NativeSelect,
  NativeSelectOption,
} from "@/components/ui/native-select";
import { RadioGroup, RadioGroupItem } from "@/components/ui/radio-group";
import { TableBody, TableCell, TableRow } from "@/components/ui/table";
import type { PatronRecord, PatronType } from "@/patrons/answers";
import { editPageState, type EditPageState } from "@/patrons/editPatron";
import { patronLabels } from "@/patrons/labels";
import { loadPatron } from "@/patrons/patronApi";
import type { RenewalOptions, UpgradeOptions } from "./answers";
import {
  chooseRenewalLine,
  chooseUpgradeLine,
  firstRenewalChoice,
  leaveWhileRunningQuestion,
  renewalAnswerView,
  renewalLines,
  renewalRequest,
  renewingLine,
  upgradeAnswerView,
  upgradeCalculationRows,
  upgradeChoiceLabel,
  upgradeCollectLines,
  upgradeRequest,
  upgradeUnavailableLine,
  upgradingLine,
  type MembershipAnswerView,
} from "./membership";
import {
  loadRenewalOptions,
  loadUpgradeOptions,
  renewMembership,
  upgradeMembership,
} from "./membershipApi";

/**
 * The dialogs "Upgrade" and "Renew membership" (brief 029, part 2, steps 2
 * to 7). The patron's page mounts one when staff choose its button and
 * removes it when it closes, so that each opening reads the choices again.
 */
export interface MembershipDialogProps {
  patronId: string;
  /** The record that the page shows: its expiration date is what a request sends (rule 4). */
  record: PatronRecord;
  patronTypes: PatronType[];
  onClose: () => void;
  /**
   * Takes the patron as the dialog read it again while it stays open: after
   * a 409, or after a stop part-way.
   */
  onRecordRead: (next: EditPageState) => void;
  /**
   * The patron's amounts on the page. `changed` is called after a write that
   * may have changed the patron's account, with whether it stopped half-way or
   * its answer was lost, and after a 409, which can tell staff to act on the
   * Fines tab.
   */
  fines: { changed: (stopped: boolean) => void };
  /** After a success: the line above the summary card (step 5), and the patron as read again. */
  onDone: (line: string, next: EditPageState) => void;
}

/** The choices and the record that they were calculated for. */
type Choices<T> =
  | { state: "loading" }
  | { state: "failed"; failure: Failure }
  | { state: "loaded"; record: PatronRecord; options: T };

/**
 * Reads the choices when the dialog opens. `reload` reads the patron and the
 * choices again, after a 409 or for "Try again", so that the calculation and
 * the expiration date that a request sends belong together.
 */
export function useChoices<T>(
  patronId: string,
  record: PatronRecord,
  patronTypes: PatronType[],
  load: (id: string, signal: AbortSignal) => Promise<Outcome<T>>,
  onRecordRead: (next: EditPageState) => void,
): { choices: Choices<T>; reload: () => void } {
  const [choices, setChoices] = useState<Choices<T>>({ state: "loading" });
  const [attempt, setAttempt] = useState(0);
  // The first read uses the page's record; a reload reads the patron too.
  const [first] = useState(record);
  const latest = useRef({ onRecordRead, patronTypes });
  useEffect(() => {
    latest.current = { onRecordRead, patronTypes };
  });

  useEffect(() => {
    const controller = new AbortController();
    const { signal } = controller;
    if (attempt === 0) {
      void load(patronId, signal).then((outcome) => {
        if (!signal.aborted) {
          setChoices(
            outcome.ok
              ? { state: "loaded", record: first, options: outcome.data }
              : { state: "failed", failure: outcome.failure },
          );
        }
      });
    } else {
      void Promise.all([
        loadPatron(patronId, signal),
        load(patronId, signal),
      ]).then(([patron, outcome]) => {
        if (signal.aborted) {
          return;
        }
        latest.current.onRecordRead(
          editPageState(patron, {
            ok: true,
            data: latest.current.patronTypes,
          }),
        );
        if (!patron.ok) {
          setChoices({ state: "failed", failure: patron.failure });
        } else if (!outcome.ok) {
          setChoices({ state: "failed", failure: outcome.failure });
        } else {
          setChoices({
            state: "loaded",
            record: patron.data,
            options: outcome.data,
          });
        }
      });
    }
    return () => {
      controller.abort();
    };
  }, [patronId, load, first, attempt]);

  return {
    choices,
    reload: () => {
      setChoices({ state: "loading" });
      setAttempt((count) => count + 1);
    },
  };
}

/**
 * Runs one write of a dialog: one press is one request (FE-007). After a
 * success or a stop part-way, it reads the patron again, so that the summary
 * card shows what Koha now holds.
 */
export function useMembershipWrite({
  patronId,
  patronTypes,
  onRecordRead,
  fines,
  onDone,
  reload,
}: Pick<
  MembershipDialogProps,
  "patronId" | "patronTypes" | "onRecordRead" | "fines" | "onDone"
> & { reload: () => void }) {
  const [running, setRunning] = useState(false);
  const [answer, setAnswer] = useState<MembershipAnswerView | undefined>();
  const runningNow = useRef(false);
  // Aborted when the dialog goes, so that an answer that comes later changes nothing.
  const mounted = useRef<AbortController | undefined>(undefined);

  useEffect(() => {
    const controller = new AbortController();
    mounted.current = controller;
    return () => {
      controller.abort();
    };
  }, []);

  async function run(send: () => Promise<MembershipAnswerView>) {
    const signal = mounted.current?.signal;
    if (runningNow.current || signal === undefined) {
      return;
    }
    /** Whether the dialog has gone since the write started. */
    const gone = () => signal.aborted;
    runningNow.current = true;
    setRunning(true);
    setAnswer(undefined);

    const view = await send();
    if (gone()) {
      return;
    }
    if (view.kind === "refused") {
      runningNow.current = false;
      setRunning(false);
      setAnswer(view);
      if (view.reload) {
        reload();
        fines.changed(false);
      }
      return;
    }

    fines.changed(view.kind === "stopped");
    const patron = await loadPatron(patronId, signal);
    if (gone()) {
      return;
    }
    const next = editPageState(patron, { ok: true, data: patronTypes });
    runningNow.current = false;
    setRunning(false);
    if (view.kind === "done") {
      onDone(view.line, next);
    } else {
      onRecordRead(next);
      setAnswer(view);
    }
  }

  return { running, runningNow, answer, run };
}

/** The answer to a write, shown in the dialog (steps 6 and 7). */
function AnswerPanel({ answer }: { answer: MembershipAnswerView }) {
  if (answer.kind === "refused") {
    return <FailureAlert failure={answer.failure} />;
  }
  if (answer.kind === "stopped" && answer.failure !== undefined) {
    return (
      <FailureAlert failure={answer.failure}>
        <AlertDescription>{answer.line}</AlertDescription>
      </FailureAlert>
    );
  }
  return answer.kind === "stopped" ? (
    <Alert variant="warning">
      <TriangleAlertIcon aria-hidden="true" />
      <AlertTitle>{answer.line}</AlertTitle>
    </Alert>
  ) : null;
}

/** The icon of each dialog's heading (brief 015, part 2, step 8). */
const dialogIcons = {
  upgrade: UpgradeIcon,
  renewal: RenewMembershipIcon,
  termination: TerminateIcon,
};

/**
 * The frame of the dialogs "Upgrade", "Renew membership", and "Terminate"
 * (brief 030): the title, the answer to the last write, the body, and the
 * action with its line. "Cancel", Escape, and the close button close the
 * dialog, except while a write runs. A click outside does nothing. After a
 * stop part-way, the action is gone and "Cancel" becomes "Close".
 */
export function MembershipDialogFrame({
  title,
  action,
  actionLabel,
  answer,
  running,
  runningLine,
  enabled,
  blockedLine,
  onAct,
  onClose,
  children,
}: {
  title: string;
  action: keyof typeof dialogIcons;
  /** The text of the button that sends the write. */
  actionLabel: string;
  answer: MembershipAnswerView | undefined;
  running: boolean;
  runningLine: string;
  enabled: boolean;
  blockedLine: string | undefined;
  onAct: () => void;
  onClose: () => void;
  children: ReactNode;
}) {
  const lineId = useId();
  const stopped = answer?.kind === "stopped";
  let line = "";
  if (running) {
    line = runningLine;
  } else if (!stopped && !enabled) {
    line = blockedLine ?? "";
  }

  return (
    <Dialog
      open
      disablePointerDismissal
      onOpenChange={(open, details) => {
        if (!open && details.reason !== "outside-press" && !running) {
          onClose();
        }
      }}
    >
      {running && <LeaveGuard question={leaveWhileRunningQuestion(action)} />}
      <DialogContent className="max-w-2xl">
        <DialogHeader>
          <DialogTitle icon={dialogIcons[action]}>{title}</DialogTitle>
        </DialogHeader>

        {answer !== undefined && <AnswerPanel answer={answer} />}

        {children}

        <div className="flex flex-wrap items-center gap-x-4 gap-y-2">
          {!stopped && (
            <Button
              disabled={!enabled || running}
              aria-describedby={lineId}
              onClick={onAct}
            >
              {actionLabel}
            </Button>
          )}
          <DialogClose render={<Button variant="outline" />} disabled={running}>
            {stopped ? "Close" : "Cancel"}
          </DialogClose>
          <p
            id={lineId}
            role="status"
            className="text-small text-muted-foreground"
          >
            {line}
          </p>
        </div>

        <DialogClose
          render={
            <Button
              variant="ghost"
              size="icon"
              className="absolute top-4 right-4"
            />
          }
          disabled={running}
          aria-label="Close"
        >
          <XIcon aria-hidden="true" />
        </DialogClose>
      </DialogContent>
    </Dialog>
  );
}

const calculationColumns: TableColumn[] = [
  { key: "line", header: "Line" },
  { key: "value", header: "Value" },
];

/** The dialog "Upgrade" (steps 2, 3, and 5 to 7). */
export function UpgradeDialog(props: MembershipDialogProps) {
  const { patronId, patronTypes, onRecordRead, onClose } = props;
  const { choices, reload } = useChoices<UpgradeOptions>(
    patronId,
    props.record,
    patronTypes,
    loadUpgradeOptions,
    onRecordRead,
  );
  const write = useMembershipWrite({ ...props, reload });
  const [chosen, setChosen] = useState("");
  const labelId = useId();

  const options = choices.state === "loaded" ? choices.options : undefined;
  const option = options?.options.find(
    (entry) => entry.patronTypeId === chosen,
  );
  const unavailable =
    options === undefined
      ? undefined
      : upgradeUnavailableLine(options, patronTypes);
  const collect = option === undefined ? [] : upgradeCollectLines(option);

  function act() {
    if (choices.state !== "loaded" || option === undefined) {
      return;
    }
    const { record } = choices;
    void write.run(async () =>
      upgradeAnswerView(
        await upgradeMembership(patronId, upgradeRequest(option, record)),
        option,
      ),
    );
  }

  let body: ReactNode = null;
  if (choices.state === "failed") {
    body = <LoadFailure failure={choices.failure} onTryAgain={reload} />;
  } else if (unavailable !== undefined) {
    body = <p className="text-body">{unavailable}</p>;
  } else if (options !== undefined) {
    body = (
      <div className="flex flex-col gap-4">
        <div className="flex flex-col gap-1.5">
          <span id={labelId} className="text-label">
            Upgrade to
          </span>
          <RadioGroup
            value={chosen}
            onValueChange={(value: unknown) => {
              if (typeof value === "string" && !write.runningNow.current) {
                setChosen(value);
              }
            }}
            readOnly={write.running}
            aria-labelledby={labelId}
          >
            {options.options.map((entry) => (
              <Label
                key={entry.patronTypeId}
                className="cursor-pointer font-normal tabular-nums"
              >
                <RadioGroupItem value={entry.patronTypeId} />
                {upgradeChoiceLabel(entry)}
              </Label>
            ))}
          </RadioGroup>
        </div>
        {option !== undefined && (
          <ResizableTable
            storageKey="upgradeCalculation"
            columns={calculationColumns}
          >
            <TableBody>
              {upgradeCalculationRows(option).map(([label, value]) => (
                <TableRow key={label}>
                  <TableCell>{label}</TableCell>
                  <TableCell className="tabular-nums">{value}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </ResizableTable>
        )}
        {write.answer?.kind !== "stopped" &&
          collect.map((line) => (
            <p key={line} className="text-body tabular-nums">
              {line}
            </p>
          ))}
      </div>
    );
  }

  return (
    <MembershipDialogFrame
      title="Upgrade"
      action="upgrade"
      actionLabel="Upgrade and record payment"
      answer={write.answer}
      running={write.running}
      runningLine={upgradingLine}
      enabled={option !== undefined}
      blockedLine={
        options !== undefined && unavailable === undefined
          ? chooseUpgradeLine
          : undefined
      }
      onAct={act}
      onClose={onClose}
    >
      {body}
    </MembershipDialogFrame>
  );
}

/** The dialog "Renew membership" (steps 4 to 7). */
export function RenewDialog(props: MembershipDialogProps) {
  const { patronId, patronTypes, onRecordRead, onClose } = props;
  const { choices, reload } = useChoices<RenewalOptions>(
    patronId,
    props.record,
    patronTypes,
    loadRenewalOptions,
    onRecordRead,
  );
  const write = useMembershipWrite({ ...props, reload });
  // Undefined until staff choose, so that the list follows the last booked term.
  const [picked, setPicked] = useState<string | undefined>();
  const selectId = useId();

  const options = choices.state === "loaded" ? choices.options : undefined;
  const chosen =
    picked ?? (options === undefined ? "" : firstRenewalChoice(options));
  const option = options?.options.find(
    (entry) => entry.patronTypeId === chosen,
  );
  const lines =
    option === undefined || choices.state !== "loaded"
      ? undefined
      : renewalLines(option, choices.record, patronTypes);

  function act() {
    if (choices.state !== "loaded" || option === undefined) {
      return;
    }
    const { record } = choices;
    void write.run(async () =>
      renewalAnswerView(
        await renewMembership(patronId, renewalRequest(option, record)),
        option,
      ),
    );
  }

  let body: ReactNode = null;
  if (choices.state === "failed") {
    body = <LoadFailure failure={choices.failure} onTryAgain={reload} />;
  } else {
    body = (
      <div className="flex flex-col gap-4">
        <div className="flex flex-col gap-1.5">
          <Label htmlFor={selectId}>{patronLabels.patronType}</Label>
          <NativeSelect
            id={selectId}
            value={chosen}
            disabled={options === undefined}
            onChange={(event) => {
              if (!write.runningNow.current) {
                setPicked(event.target.value);
              }
            }}
          >
            <NativeSelectOption value="">
              Choose a patron type
            </NativeSelectOption>
            {options?.options.map((entry) => (
              <NativeSelectOption
                key={entry.patronTypeId}
                value={entry.patronTypeId}
              >
                {entry.patronTypeName}
              </NativeSelectOption>
            ))}
          </NativeSelect>
        </div>
        {lines !== undefined && (
          <div className="flex flex-col gap-2">
            <dl className="grid grid-cols-[max-content_minmax(0,1fr)] gap-x-6 gap-y-2">
              <dt className="text-label text-muted-foreground">New term</dt>
              <dd className="tabular-nums">{lines.term}</dd>
              <dt className="text-label text-muted-foreground">Fee</dt>
              <dd className="tabular-nums">{lines.fee}</dd>
            </dl>
            {lines.stays !== undefined && (
              <p className="text-body tabular-nums">{lines.stays}</p>
            )}
            {write.answer?.kind !== "stopped" &&
              lines.collect.map((line) => (
                <p key={line} className="text-body tabular-nums">
                  {line}
                </p>
              ))}
          </div>
        )}
      </div>
    );
  }

  return (
    <MembershipDialogFrame
      title="Renew membership"
      action="renewal"
      actionLabel="Renew and record payment"
      answer={write.answer}
      running={write.running}
      runningLine={renewingLine}
      enabled={option !== undefined}
      blockedLine={options !== undefined ? chooseRenewalLine : undefined}
      onAct={act}
      onClose={onClose}
    >
      {body}
    </MembershipDialogFrame>
  );
}
