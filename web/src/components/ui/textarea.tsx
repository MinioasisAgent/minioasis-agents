import type * as React from "react";
import { cn } from "@/lib/utils";

// shadcn/ui's Textarea (style base-nova), restyled with the Minioasis tokens
// like Input.
function Textarea({ className, ...props }: React.ComponentProps<"textarea">) {
  return (
    <textarea
      data-slot="textarea"
      className={cn(
        "flex field-sizing-content min-h-20 w-full rounded-md border border-input bg-background px-3 py-2 text-body text-foreground shadow-xs transition-colors placeholder:text-muted-foreground disabled:cursor-not-allowed disabled:opacity-50 aria-invalid:border-destructive data-changed:bg-changed",
        className,
      )}
      {...props}
    />
  );
}

export { Textarea };
