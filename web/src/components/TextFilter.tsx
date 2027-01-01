import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";

/**
 * A text field above a list that applies with Enter, with `message` in red
 * under it. A field whose message is shown elsewhere names it in
 * `describedBy`.
 */
export function TextFilter({
  id,
  label,
  className,
  value,
  maxLength,
  message,
  describedBy,
  onChange,
  onEnter,
}: {
  id: string;
  label: string;
  className: string;
  value: string;
  maxLength?: number;
  message?: string | undefined;
  describedBy?: string | undefined;
  onChange: (text: string) => void;
  onEnter: () => void;
}) {
  const messageId = `${id}-message`;
  const invalidBy = message === undefined ? describedBy : messageId;
  return (
    <div className="flex flex-col gap-1.5">
      <Label htmlFor={id}>{label}</Label>
      <Input
        id={id}
        type="text"
        className={className}
        autoComplete="off"
        maxLength={maxLength}
        value={value}
        aria-invalid={invalidBy !== undefined || undefined}
        aria-describedby={invalidBy}
        onChange={(event) => {
          onChange(event.target.value);
        }}
        onKeyDown={(event) => {
          if (event.key === "Enter") {
            event.preventDefault();
            onEnter();
          }
        }}
      />
      {message !== undefined && (
        <p id={messageId} className="text-small text-destructive">
          {message}
        </p>
      )}
    </div>
  );
}
