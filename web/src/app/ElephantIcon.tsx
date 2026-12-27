import type { SVGProps } from "react";

/**
 * The Minioasis elephant, drawn in the style of the lucide icons (24 by 24,
 * a stroke of 2, round ends), because lucide has no elephant.
 * web/public/favicon.svg draws the same paths for the browser tab.
 */
export function ElephantIcon(props: SVGProps<SVGSVGElement>) {
  return (
    <svg
      xmlns="http://www.w3.org/2000/svg"
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth={2}
      strokeLinecap="round"
      strokeLinejoin="round"
      {...props}
    >
      <path d="M10 5h6.5a5.5 5.5 0 0 1 5.5 5.5V19h-3v-3h-5v3h-3v-6" />
      <path d="M10 5a5 5 0 0 0-5 5v7a1.5 1.5 0 0 1-3 0" />
      <path d="M10 5v5a3 3 0 0 0 3 3" />
      <path d="M7.5 9h.01" />
    </svg>
  );
}
