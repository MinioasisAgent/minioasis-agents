import { clsx, type ClassValue } from "clsx";
import { extendTailwindMerge } from "tailwind-merge";

/**
 * tailwind-merge, told the design's text sizes from index.css. Without them it
 * reads `text-label` as a colour, and drops it when a colour such as
 * `text-foreground` follows.
 */
const twMerge = extendTailwindMerge({
  extend: {
    theme: {
      text: [
        "page-title",
        "section-title",
        "card-title",
        "stat",
        "body",
        "label",
        "small",
        "mono",
      ],
    },
  },
});

/** Joins class names, and lets a later Tailwind class win over an earlier one. */
export function cn(...inputs: ClassValue[]): string {
  return twMerge(clsx(inputs));
}
