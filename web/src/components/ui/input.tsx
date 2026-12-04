import { Input as InputPrimitive } from "@base-ui/react/input";
import { cn } from "@/lib/utils";

// shadcn/ui's Input on Base UI (style base-nova), restyled with the
// Minioasis tokens: 36px high, radius-md, shadow-xs, border-input, and the
// design's focus ring from the base styles in index.css.
function Input({ className, type, ...props }: InputPrimitive.Props) {
  return (
    <InputPrimitive
      type={type}
      data-slot="input"
      className={cn(
        "h-9 w-full min-w-0 rounded-md border border-input bg-background px-3 text-body text-foreground shadow-xs placeholder:text-muted-foreground disabled:cursor-not-allowed disabled:opacity-50 aria-invalid:border-destructive",
        className,
      )}
      {...props}
    />
  );
}

export { Input };
