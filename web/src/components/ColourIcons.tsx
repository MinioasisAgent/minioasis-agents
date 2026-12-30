import type { ReactNode } from "react";
import { cn } from "@/lib/utils";

/**
 * The colour icons of the pages and the events (brief 015, part 2, step 7).
 * They are drawn on a grid of 32 by 32, and they keep their own colours in
 * both themes, so the design tokens do not apply to them. A colour icon
 * never stands on a button or a message (brief 015, part 4, decision 7).
 */
export type ColourIcon = (props: ColourIconProps) => ReactNode;

interface ColourIconProps {
  /** The size, such as `size-5`. */
  className: string;
}

/** Words always stand beside the icon, so a screen reader does not announce it. */
function Drawing({
  className,
  children,
}: ColourIconProps & { children: ReactNode }) {
  return (
    <svg
      xmlns="http://www.w3.org/2000/svg"
      viewBox="0 0 32 32"
      aria-hidden="true"
      className={cn("shrink-0", className)}
    >
      {children}
    </svg>
  );
}

/** A blue house with an orange door. */
export function HomeIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <path d="M6 13h20v13a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2z" fill="#90CAF9" />
      <path
        d="M14.6 3.6a2 2 0 0 1 2.8 0l11.5 10.7a1.6 1.6 0 0 1-1.1 2.7H4.2a1.6 1.6 0 0 1-1.1-2.7z"
        fill="#1E88E5"
      />
      <path d="M13 28v-6a1 1 0 0 1 1-1h4a1 1 0 0 1 1 1v6z" fill="#F97316" />
    </Drawing>
  );
}

/** A teal person and an orange person. */
export function PatronsIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <circle cx="21.5" cy="10" r="4.5" fill="#FDBA74" />
      <path
        d="M13 27c0-6 3.5-10 8.5-10s8.5 4 8.5 10a1 1 0 0 1-1 1H14a1 1 0 0 1-1-1z"
        fill="#F97316"
      />
      <circle cx="11.5" cy="10.5" r="5.2" fill="#5EEAD4" />
      <path
        d="M2 27c0-5.8 4-9.5 9.5-9.5S21 21.2 21 27a1 1 0 0 1-1 1H3a1 1 0 0 1-1-1z"
        fill="#0D9488"
      />
    </Drawing>
  );
}

/** A teal person with a green plus. */
export function AddPatronIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <circle cx="13" cy="9.5" r="5.7" fill="#5EEAD4" />
      <path
        d="M3 27c0-6.3 4.2-10 10-10s10 3.7 10 10a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1z"
        fill="#0D9488"
      />
      <circle cx="24" cy="24" r="7" fill="#15803D" />
      <path
        d="M24 20.6v6.8M20.6 24h6.8"
        stroke="#fff"
        strokeWidth="2.4"
        strokeLinecap="round"
      />
    </Drawing>
  );
}

/** A blue book with an arrow down. */
export function CheckInIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="5" y="3" width="22" height="26" rx="3" fill="#2196F3" />
      <path d="M8 3h3v26H8a3 3 0 0 1-3-3V6a3 3 0 0 1 3-3z" fill="#0D47A1" />
      <path
        d="M19 9.5v12M14.5 17l4.5 4.5 4.5-4.5"
        stroke="#fff"
        strokeWidth="2.6"
        strokeLinecap="round"
        strokeLinejoin="round"
        fill="none"
      />
    </Drawing>
  );
}

/** An orange book with an arrow up. */
export function CheckOutIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="5" y="3" width="22" height="26" rx="3" fill="#F97316" />
      <path d="M8 3h3v26H8a3 3 0 0 1-3-3V6a3 3 0 0 1 3-3z" fill="#9A3412" />
      <path
        d="M19 21.5v-12M14.5 14l4.5-4.5 4.5 4.5"
        stroke="#fff"
        strokeWidth="2.6"
        strokeLinecap="round"
        strokeLinejoin="round"
        fill="none"
      />
    </Drawing>
  );
}

/** A teal circle with a turning arrow. */
export function RenewIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <circle cx="16" cy="16" r="13" fill="#0E8A9E" />
      <path
        d="M22 13a7 7 0 1 0 1 4.5M22.8 8v5.2h-5.2"
        stroke="#fff"
        strokeWidth="2.6"
        strokeLinecap="round"
        strokeLinejoin="round"
        fill="none"
      />
    </Drawing>
  );
}

/** A yellow standing card. */
export function ReadyForPickupIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <path d="M7 7l4.5 18H3.2a1 1 0 0 1-1-1.3z" fill="#B45309" />
      <path
        d="M7 7h17.2a1.5 1.5 0 0 1 1.5 1.2L29.8 23.5a1.2 1.2 0 0 1-1.2 1.5H11.5z"
        fill="#FBBF24"
      />
      <path
        d="M14 16.5h9"
        stroke="#78350F"
        strokeWidth="2.6"
        strokeLinecap="round"
      />
    </Drawing>
  );
}

/** An indigo clock. */
export function HistoryIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <circle cx="16" cy="16" r="13" fill="#6366F1" />
      <circle cx="16" cy="16" r="9.2" fill="#EEF2FF" />
      <path
        d="M16 10.5V16l4 2.6"
        stroke="#312E81"
        strokeWidth="2.5"
        strokeLinecap="round"
        strokeLinejoin="round"
        fill="none"
      />
    </Drawing>
  );
}

/** Coloured books on a shelf. */
export function TitlesIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="3" y="7" width="6" height="19" rx="1" fill="#8B5CF6" />
      <rect x="10" y="4" width="5.5" height="22" rx="1" fill="#F97316" />
      <rect x="16.5" y="9" width="5" height="17" rx="1" fill="#14B8A6" />
      <rect
        x="23"
        y="8"
        width="5"
        height="18"
        rx="1"
        transform="rotate(-9 25.5 26)"
        fill="#2196F3"
      />
      <rect x="2" y="26" width="28" height="3" rx="1.5" fill="#78716C" />
    </Drawing>
  );
}

/** A purple book with a green plus. */
export function AddTitleIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="5" y="3" width="22" height="26" rx="3" fill="#A78BFA" />
      <path d="M8 3h3v26H8a3 3 0 0 1-3-3V6a3 3 0 0 1 3-3z" fill="#6D28D9" />
      <path
        d="M15 9.5h7.5M15 14h5"
        stroke="#fff"
        strokeWidth="2.4"
        strokeLinecap="round"
      />
      <circle cx="24" cy="24" r="7" fill="#15803D" />
      <path
        d="M24 20.6v6.8M20.6 24h6.8"
        stroke="#fff"
        strokeWidth="2.4"
        strokeLinecap="round"
      />
    </Drawing>
  );
}

/** A picture of a sun and hills. */
export function BatchCoversIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="2" y="5" width="28" height="22" rx="3" fill="#7DD3FC" />
      <circle cx="10" cy="12" r="3" fill="#FACC15" />
      <path
        d="M2 23l8-6.5 6 5 6-6.5 8 8v1a3 3 0 0 1-3 3H5a3 3 0 0 1-3-3z"
        fill="#16A34A"
      />
    </Drawing>
  );
}

/** A pink tag. */
export function PatronTypesIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <path
        d="M4 7a3 3 0 0 1 3-3h8a3 3 0 0 1 2.1.9l10 10a3 3 0 0 1 0 4.2l-8 8a3 3 0 0 1-4.2 0l-10-10A3 3 0 0 1 4 15z"
        fill="#EC4899"
      />
      <circle cx="10.5" cy="10.5" r="2.5" fill="#fff" />
    </Drawing>
  );
}

/** A grey clipboard with coloured lines. */
export function CatalogueListsIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="5" y="4" width="22" height="25" rx="3" fill="#64748B" />
      <rect x="8" y="8" width="16" height="18" rx="1" fill="#F8FAFC" />
      <rect x="11" y="2" width="10" height="5" rx="1.5" fill="#94A3B8" />
      <circle cx="11.8" cy="12.5" r="1.6" fill="#8B5CF6" />
      <circle cx="11.8" cy="17" r="1.6" fill="#F97316" />
      <circle cx="11.8" cy="21.5" r="1.6" fill="#0D9488" />
      <path
        d="M15.5 12.5h6M15.5 17h6M15.5 21.5h6"
        stroke="#64748B"
        strokeWidth="1.8"
        strokeLinecap="round"
      />
    </Drawing>
  );
}

/** Gold coins. */
export function FinesIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <circle cx="20" cy="19" r="10" fill="#B45309" />
      <circle cx="13" cy="13" r="10" fill="#FBBF24" />
      <circle
        cx="13"
        cy="13"
        r="6.5"
        fill="none"
        stroke="#B45309"
        strokeWidth="1.8"
      />
      <path
        d="M13 10v6"
        stroke="#78350F"
        strokeWidth="2.4"
        strokeLinecap="round"
      />
    </Drawing>
  );
}
