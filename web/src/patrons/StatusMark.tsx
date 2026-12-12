import { cn } from "@/lib/utils";

/**
 * A dot and "Active" in green, or "Expired" in red, from Koha's own `expired`
 * value (brief 016, part 2, step 4, and brief 017, part 2, step 1).
 */
export function StatusMark({ expired }: { expired: boolean }) {
  return (
    <span
      className={cn(
        "inline-flex items-center gap-1.5 font-medium",
        expired ? "text-destructive" : "text-success",
      )}
    >
      <span
        aria-hidden="true"
        className={cn(
          "size-2 rounded-full",
          expired ? "bg-destructive" : "bg-success",
        )}
      />
      {expired ? "Expired" : "Active"}
    </span>
  );
}
