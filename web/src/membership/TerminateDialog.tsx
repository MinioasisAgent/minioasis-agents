import { useId, useState, type ReactNode } from "react";
import { LoadFailure } from "@/components/LoadFailure";
import { Label } from "@/components/ui/label";
import { RadioGroup, RadioGroupItem } from "@/components/ui/radio-group";
import {
  MembershipDialogFrame,
  useChoices,
  useMembershipWrite,
  type MembershipDialogProps,
} from "./MembershipDialogs";
import { loadTerminationFacts, terminatePatron } from "./membershipApi";
import {
  chooseReasonLine,
  loansOrReservationsLine,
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
 * and shows the new ones.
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
  const [reason, setReason] = useState<TerminationReason | undefined>();
  const labelId = useId();

  const facts = choices.state === "loaded" ? choices : undefined;
  const blocked = facts?.options.loansOrReservations === true;
  const lines =
    facts === undefined || reason === undefined
      ? []
      : terminationLines(
          reason,
          facts.record.status.deposit,
          facts.options.fines.owed,
        );

  function act() {
    if (facts === undefined || reason === undefined || blocked) {
      return;
    }
    const { owed } = facts.options.fines;
    void write.run(async () =>
      terminationAnswerView(
        await terminatePatron(patronId, { reason, owed }),
        owed,
      ),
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
              const chosen = terminationReasons.find(
                (entry) => entry.value === value,
              );
              if (chosen !== undefined && !write.runningNow.current) {
                setReason(chosen.value);
              }
            }}
            readOnly={write.running}
            aria-labelledby={labelId}
          >
            {terminationReasons.map((entry) => (
              <Label key={entry.value} className="cursor-pointer font-normal">
                <RadioGroupItem value={entry.value} />
                {entry.label}
              </Label>
            ))}
          </RadioGroup>
        </div>
        {write.answer?.kind !== "stopped" &&
          lines.map((line) => (
            <p key={line} className="text-body tabular-nums">
              {line}
            </p>
          ))}
      </div>
    );
  }

  let blockedLine: string | undefined;
  if (blocked) {
    blockedLine = loansOrReservationsLine;
  } else if (facts !== undefined && reason === undefined) {
    blockedLine = chooseReasonLine;
  }

  return (
    <MembershipDialogFrame
      title="Terminate"
      action="termination"
      actionLabel="Terminate"
      answer={write.answer}
      running={write.running}
      runningLine={terminatingLine}
      enabled={facts !== undefined && reason !== undefined && !blocked}
      blockedLine={blockedLine}
      onAct={act}
      onClose={onClose}
    >
      {body}
    </MembershipDialogFrame>
  );
}
