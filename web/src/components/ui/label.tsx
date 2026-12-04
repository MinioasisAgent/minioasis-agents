import type { ComponentProps } from "react";
import { cn } from "@/lib/utils";

// shadcn/ui's Label (style base-nova), a plain label element, restyled with
// the Minioasis tokens. The caller passes htmlFor.
function Label({ className, ...props }: ComponentProps<"label">) {
  return (
    <label
      data-slot="label"
      className={cn(
        "flex items-center gap-2 text-label text-foreground select-none",
        className,
      )}
      {...props}
    />
  );
}

export { Label };
