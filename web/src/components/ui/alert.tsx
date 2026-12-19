import { useRef, useState, type ComponentProps } from "react";
import { cva, type VariantProps } from "class-variance-authority";
import { XIcon } from "lucide-react";
import { panelShows } from "@/components/closedPanel";
import { cn } from "@/lib/utils";
import { Button } from "./button";

// shadcn/ui's Alert (style base-nova), restyled with the Minioasis tokens:
// radius-xl and shadow-xs, like the shell's notice. The variants success and
// warning are ours, from the design's colours. The right padding leaves room
// for the cross (brief 040).
const alertVariants = cva(
  "group/alert relative grid w-full gap-1 rounded-xl border bg-card p-4 pr-12 text-left text-body shadow-xs has-[>svg]:grid-cols-[auto_1fr] has-[>svg]:gap-x-3 *:[svg]:row-span-3 *:[svg]:mt-0.5 *:[svg]:text-current *:[svg:not([class*='size-'])]:size-4",
  {
    variants: {
      variant: {
        default: "border-border text-foreground",
        destructive: "border-destructive text-destructive",
        success: "border-success text-success",
        warning: "border-warning text-warning",
      },
    },
    defaultVariants: {
      variant: "default",
    },
  },
);

/**
 * A message panel. Its cross, in the top right corner, closes the whole panel
 * and changes nothing else (brief 040, part 2, steps 1, 2, and 6).
 *
 * `message` is what makes a message new: the outcome object that the page
 * holds in its state, or the text of a notice that the page derives. A closed
 * panel shows again when `message` changes, even when its text stays the same
 * (step 5). A page that clears its last outcome while a request runs draws
 * the panel anew for each outcome, and needs no `message`.
 */
function Alert({
  className,
  variant,
  message,
  children,
  ...props
}: ComponentProps<"div"> &
  VariantProps<typeof alertVariants> & { message?: unknown }) {
  const [closed, setClosed] = useState<{ message: unknown }>();
  // The element that had the focus before the cross took it.
  const cameFrom = useRef<Element | null>(null);

  if (!panelShows(closed, message)) {
    return null;
  }

  return (
    <div
      data-slot="alert"
      role="alert"
      className={cn(alertVariants({ variant }), className)}
      {...props}
    >
      {children}
      <Button
        type="button"
        variant="ghost"
        size="icon"
        aria-label="Close message"
        className="absolute top-2 right-2 size-8 text-current"
        onFocus={(event) => {
          cameFrom.current = event.relatedTarget;
        }}
        onClick={(event) => {
          focusAfterClose(
            event.currentTarget.closest("[data-slot='alert']"),
            cameFrom.current,
          );
          setClosed({ message });
        }}
      >
        <XIcon aria-hidden="true" />
      </Button>
    </div>
  );
}

/**
 * Moves the focus out of a panel that closes, so that it never falls to the
 * page's body (brief 040, decision 3): back to the element that had it before
 * the cross, else to the dialog that holds the panel, else to the page's main
 * heading. A focus that is elsewhere on the page stays where it is.
 */
function focusAfterClose(panel: Element | null, cameFrom: Element | null) {
  const active = document.activeElement;
  if (
    panel === null ||
    (active !== null && active !== document.body && !panel.contains(active))
  ) {
    return;
  }
  const heading = document.querySelector("main h1");
  for (const target of [cameFrom, panel.closest("[role='dialog']"), heading]) {
    if (
      !(target instanceof HTMLElement) ||
      !target.isConnected ||
      panel.contains(target)
    ) {
      continue;
    }
    if (target === heading && !target.hasAttribute("tabindex")) {
      target.tabIndex = -1;
    }
    target.focus({ preventScroll: true });
    if (document.activeElement === target) {
      return;
    }
  }
}

function AlertTitle({ className, ...props }: ComponentProps<"div">) {
  return (
    <div
      data-slot="alert-title"
      className={cn("text-label group-has-[>svg]/alert:col-start-2", className)}
      {...props}
    />
  );
}

function AlertDescription({ className, ...props }: ComponentProps<"div">) {
  return (
    <div
      data-slot="alert-description"
      className={cn(
        "text-body text-foreground group-has-[>svg]/alert:col-start-2 [&_p:not(:last-child)]:mb-2",
        className,
      )}
      {...props}
    />
  );
}

export { Alert, AlertTitle, AlertDescription };
