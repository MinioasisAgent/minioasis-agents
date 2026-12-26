import { useId, useState, type ReactNode } from "react";
import { RequiredMark } from "@/components/FormParts";
import { LoadFailure } from "@/components/LoadFailure";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { RadioGroup, RadioGroupItem } from "@/components/ui/radio-group";
import { Textarea } from "@/components/ui/textarea";
import {
  MembershipDialogFrame,
  useChoices,
  useMembershipWrite,
  type MembershipDialogProps,
} from "./MembershipDialogs";
import { loadTerminationFacts, terminatePatron } from "./membershipApi";
import {
  checkTermination,
  chooseReasonLine,
  donatedLabel,
  explanationLabel,
  initialDonated,
  loansOrReservationsLine,
  offeredReasons,
  terminatingLine,
  terminationAnswerView,
  terminationLines,
  terminationReasons,
  type TerminationFacts,
  type TerminationReason,
} from "./termination";

/**
 * The dialog "Terminate" (brief 030, part 2, step 8, and part 5). The
 * patron's page mounts it when staff choose "Terminate" and removes it when
 * it closes, so that each opening reads the amounts again. The deposit is
 * the one of the patron's status, and the amount owed is the one of brief
 * 022, which the request sends (rule 7). After a refusal with 409, such as
 * `patrons.owed_changed`, the dialog reads the patron and the amounts again
 * and shows the new ones. The field "Donated" follows deposit − owed until
 * staff change it.
 */
export function TerminateDialog(props: MembershipDialogProps) {
  const { patronId, patronTypes, onRecordRead, onClose } = props;
  const { choices, reload } = useChoices<TerminationFacts>(
    patronId,
    props.record,
    patronTypes,
    loadTerminationFacts,
    onRecordRead,
  );
  const write = useMembershipWrite({ ...props, reload });
  const [picked, setPicked] = useState<TerminationReason | undefined>();
  // Undefined until staff change it, so that it follows the amounts read last.
  const [donatedText, setDonatedText] = useState<string | undefined>();
  const [explanation, setExplanation] = useState("");
  const labelId = useId();
  const fieldId = useId();
  const messageId = useId();

  const facts = choices.state === "loaded" ? choices : undefined;
  const deposit = facts?.record.status.deposit;
  const owed = facts?.options.fines.owed;
  const blocked = facts?.options.loansOrReservations === true;
  const reasons =
    deposit === undefined || owed === undefined
      ? terminationReasons
      : offeredReasons(deposit, owed);
  // A reason that the amounts read again no longer offer is no longer chosen.
  const reason = reasons.some((entry) => entry.value === picked)
    ? picked
    : undefined;
  const lines =
    deposit === undefined || owed === undefined || reason === undefined
      ? []
      : terminationLines(reason, deposit, owed);
  const donated =
    donatedText ??
    (deposit === undefined || owed === undefined
      ? ""
      : initialDonated(deposit, owed));
  const check =
    deposit === undefined || owed === undefined || reason === undefined
      ? undefined
      : checkTermination(reason, deposit, owed, { donated, explanation });
  const request = check?.request;

  function act() {
    if (request === undefined || blocked) {
      return;
    }
    void write.run(async () =>
      terminationAnswerView(
        await terminatePatron(patronId, request),
        request.owed,
      ),
    );
  }

  const fieldMarks = {
    id: fieldId,
    "aria-required": true,
    "aria-invalid": check?.message !== undefined,
    "aria-describedby": check?.message === undefined ? undefined : messageId,
    readOnly: write.running,
  };
  let field: ReactNode;
  if (reason === "deposit_donated") {
    field = (
      <Input
        {...fieldMarks}
        type="number"
        inputMode="decimal"
        step="any"
        className="max-w-40"
        value={donated}
        onChange={(event) => {
          setDonatedText(event.target.value);
        }}
      />
    );
  } else if (reason === "rules_broken") {
    field = (
      <Textarea
        {...fieldMarks}
        rows={3}
        value={explanation}
        onChange={(event) => {
          setExplanation(event.target.value);
        }}
      />
    );
  }

  let body: ReactNode;
  if (choices.state === "failed") {
    body = <LoadFailure failure={choices.failure} onTryAgain={reload} />;
  } else {
    body = (
      <div className="flex flex-col gap-4">
        <div className="flex flex-col gap-1.5">
          <span id={labelId} className="text-label">
            Reason
          </span>
          <RadioGroup
            value={reason ?? ""}
            onValueChange={(value: unknown) => {
              const chosen = reasons.find((entry) => entry.value === value);
              if (chosen !== undefined && !write.runningNow.current) {
                setPicked(chosen.value);
              }
            }}
            readOnly={write.running}
            aria-labelledby={labelId}
          >
            {reasons.map((entry) => (
              <Label key={entry.value} className="cursor-pointer font-normal">
                <RadioGroupItem value={entry.value} />
                {entry.label}
              </Label>
            ))}
          </RadioGroup>
        </div>
        {write.answer?.kind !== "stopped" && (
          <>
            {lines.map((line) => (
              <p key={line} className="text-body tabular-nums">
                {line}
              </p>
            ))}
            {field !== undefined && (
              <div className="flex flex-col gap-1.5">
                <Label htmlFor={fieldId}>
                  {reason === "deposit_donated"
                    ? donatedLabel
                    : explanationLabel}
                  <RequiredMark />
                </Label>
                {field}
                {check?.message !== undefined && (
                  <p id={messageId} className="text-small text-destructive">
                    {check.message}
                  </p>
                )}
                {check?.handBack !== undefined && (
                  <p className="text-body tabular-nums">{check.handBack}</p>
                )}
              </div>
            )}
          </>
        )}
      </div>
    );
  }

  let blockedLine: string | undefined;
  if (blocked) {
    blockedLine = loansOrReservationsLine;
  } else if (facts !== undefined && reason === undefined) {
    blockedLine = chooseReasonLine;
  } else {
    blockedLine = check?.blockedLine;
  }

  return (
    <MembershipDialogFrame
      title="Terminate"
      action="termination"
      actionLabel="Terminate"
      answer={write.answer}
      running={write.running}
      runningLine={terminatingLine}
      enabled={request !== undefined && !blocked}
      blockedLine={blockedLine}
      onAct={act}
      onClose={onClose}
    >
      {body}
    </MembershipDialogFrame>
  );
}
