import type { ComponentProps } from "react";
import { cn } from "@/lib/utils";

// shadcn/ui's Table (style base-nova), plain table elements, restyled with
// the Minioasis tokens. The table element itself is `ResizableTable`
// (FE-009), which every table uses. A cell keeps its text on one line and
// cuts what does not fit with "…", so that a narrowed column never makes a
// row taller (brief 020, part 2, step 9). A cell whose text may wrap, such as
// a patron's note, limits its lines itself.

function TableHeader({ className, ...props }: ComponentProps<"thead">) {
  return (
    <thead
      data-slot="table-header"
      className={cn("[&_tr]:border-b [&_tr]:border-border", className)}
      {...props}
    />
  );
}

function TableBody({ className, ...props }: ComponentProps<"tbody">) {
  return (
    <tbody
      data-slot="table-body"
      className={cn("[&_tr:last-child]:border-0", className)}
      {...props}
    />
  );
}

function TableRow({ className, ...props }: ComponentProps<"tr">) {
  return (
    <tr
      data-slot="table-row"
      className={cn("border-b border-border hover:bg-muted/50", className)}
      {...props}
    />
  );
}

function TableHead({ className, ...props }: ComponentProps<"th">) {
  return (
    <th
      data-slot="table-head"
      className={cn(
        "h-10 overflow-hidden px-3 text-left align-middle text-label text-ellipsis whitespace-nowrap text-muted-foreground",
        className,
      )}
      {...props}
    />
  );
}

function TableCell({ className, ...props }: ComponentProps<"td">) {
  return (
    <td
      data-slot="table-cell"
      // 6px above and below the text (brief 015, part 2, step 2).
      className={cn(
        "overflow-hidden px-3 py-1.5 align-middle text-ellipsis whitespace-nowrap",
        className,
      )}
      {...props}
    />
  );
}

export { TableBody, TableCell, TableHead, TableHeader, TableRow };
