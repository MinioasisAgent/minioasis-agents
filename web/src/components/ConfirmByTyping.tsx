import { useId, useState, type ReactNode } from "react";
import { Button } from "@/components/ui/button";
import { DialogClose, DialogFooter } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";

/** The line above the field (brief 014, part 2, step 7). */
export const confirmWordLine = "Type confirm to continue.";

/**
 * Whether staff typed the word "confirm". Capital letters and spaces before
 * or after the word do not matter (brief 014, part 2, step 7).
 */
export function isConfirmWord(text: string): boolean {
  return text.trim().toLowerCase() === "confirm";
}

/**
 * Whether the action button is enabled: staff typed the word, and no other
 * field of the dialog blocks the action (`blockedBy`).
 */
export function canCarryOut(
  text: string,
  blockedBy: string | undefined,
): boolean {
  return isConfirmWord(text) && blockedBy === undefined;
}

/**
 * The field and the two buttons of a question that staff confirm by typing
 * (brief 014, part 2, step 7). It goes inside a dialog's `DialogContent`,
 * after the question. The dialog draws it anew each time it opens, so the
 * field starts empty. The action button stays disabled until the field holds
 * the word, and Enter in the field presses it then. The cancel button closes
 * the dialog, as Escape does.
 *
 * A dialog that needs another field, such as the reason of a waiver (brief
 * 022, part 2, step 5), gives it as `children`, which are drawn above the
 * confirmation field. While that field is not valid, `blockedBy` is the id of
 * the line that says why, and the action button stays disabled.
 */
export function ConfirmByTyping({
  actionLabel,
  destructive = false,
  cancelLabel = "Cancel",
  cancelDisabled = false,
  status,
  children,
  blockedBy,
  onConfirm,
}: {
  /** The text of the button that carries out the action. */
  actionLabel: string;
  destructive?: boolean;
  cancelLabel?: string;
  cancelDisabled?: boolean;
  /** A line before the buttons, such as what is happening while a request runs. */
  status?: ReactNode;
  children?: ReactNode;
  blockedBy?: string;
  onConfirm: () => void;
}) {
  const fieldId = useId();
  const lineId = `${fieldId}-line`;
  const [text, setText] = useState("");
  const enabled = canCarryOut(text, blockedBy);

  return (
    <form
      className="flex flex-col gap-4"
      onSubmit={(event) => {
        // The dialog's portal keeps it inside the page's React tree, so the
        // submit must not reach a form around the dialog's owner.
        event.preventDefault();
        event.stopPropagation();
        if (enabled) {
          onConfirm();
        }
      }}
    >
      {children}
      <div className="flex flex-col gap-2">
        <Label id={lineId} htmlFor={fieldId}>
          {confirmWordLine}
        </Label>
        <Input
          id={fieldId}
          type="text"
          autoComplete="off"
          spellCheck={false}
          value={text}
          onChange={(event) => {
            setText(event.target.value);
          }}
        />
      </div>
      <DialogFooter className="items-center">
        {status}
        <DialogClose
          render={<Button type="button" variant="outline" />}
          disabled={cancelDisabled}
        >
          {cancelLabel}
        </DialogClose>
        <Button
          type="submit"
          variant={destructive ? "destructive" : "default"}
          disabled={!enabled}
          aria-describedby={enabled ? undefined : (blockedBy ?? lineId)}
        >
          {actionLabel}
        </Button>
      </DialogFooter>
    </form>
  );
}
