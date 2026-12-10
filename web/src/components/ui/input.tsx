import type * as React from "react";
import { Input as InputPrimitive } from "@base-ui/react/input";
import { cn } from "@/lib/utils";

// shadcn/ui's Input on Base UI (style base-nova), restyled with the Minioasis
// tokens like Button: 36px high, radius-md, shadow-xs, and the design's focus
// ring from the base styles in index.css.
function Input({ className, type, ...props }: React.ComponentProps<"input">) {
  return (
    <InputPrimitive
      type={type}
      data-slot="input"
      className={cn(
        "h-9 w-full min-w-0 rounded-md border border-input bg-background px-3 py-1 text-body text-foreground shadow-xs transition-colors placeholder:text-muted-foreground disabled:pointer-events-none disabled:cursor-not-allowed disabled:opacity-50 aria-invalid:border-destructive data-changed:bg-changed",
        className,
      )}
      {...props}
    />
  );
}

export { Input };
