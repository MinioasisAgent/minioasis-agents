import type * as React from "react";
import { cn } from "@/lib/utils";

// shadcn/ui's Label (style base-nova), restyled with the Minioasis tokens.
function Label({ className, ...props }: React.ComponentProps<"label">) {
  return (
    <label
      data-slot="label"
      className={cn(
        "flex items-center gap-2 text-label text-foreground select-none peer-disabled:cursor-not-allowed peer-disabled:opacity-50",
        className,
      )}
      {...props}
    />
  );
}

export { Label };
