import type { ReactNode } from "react";
import { cn } from "@/lib/utils";

/**
 * The colour icons (brief 015, part 2, steps 7 and 8). They are drawn on a
 * grid of 32 by 32, and they keep their own colours in both themes, so the
 * design tokens do not apply to them. A colour icon never stands on an action
 * button or a message (brief 015, part 4, decision 7).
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

/** A white paper plane on a blue circle. */
export function TelegramIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <circle cx="16" cy="16" r="13" fill="#0EA5E9" />
      <path d="M6.5 15.5 25 8.5l-3.4 15-5.6-4-3.2 3.3-.9-5.2z" fill="#fff" />
      <path d="M11.9 17.6 25 8.5 16 19.5l-3.2 3.3z" fill="#BAE6FD" />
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

/** A blue cash drawer with a green banknote and a gold coin. */
export function MoneyIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="6" y="4" width="20" height="14" rx="2" fill="#22C55E" />
      <circle cx="16" cy="10.5" r="3.4" fill="#BBF7D0" />
      <path
        d="M4 15h24a2 2 0 0 1 2 2v9a3 3 0 0 1-3 3H5a3 3 0 0 1-3-3v-9a2 2 0 0 1 2-2z"
        fill="#2563EB"
      />
      <circle cx="16" cy="22" r="3.8" fill="#FBBF24" />
      <path
        d="M16 20.4v3.2"
        stroke="#78350F"
        strokeWidth="1.8"
        strokeLinecap="round"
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

/** A purple book. */
export function TitleIcon({ className }: ColourIconProps) {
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
    </Drawing>
  );
}

/** A purple book with a pencil. */
export function EditTitleIcon({ className }: ColourIconProps) {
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
      <path
        d="M17 25.5 26 16.5a2.3 2.3 0 0 1 3.3 0l.7.7a2.3 2.3 0 0 1 0 3.3L21 29.5l-5 1z"
        fill="#FBBF24"
      />
      <path d="M17 25.5l4 4-5 1z" fill="#78350F" />
      <path
        d="M26 16.5a2.3 2.3 0 0 1 3.3 0l.7.7a2.3 2.3 0 0 1 0 3.3l-1.3 1.3-4-4z"
        fill="#EC4899"
      />
    </Drawing>
  );
}

/** A purple book with a red minus. */
export function TitleRemovedIcon({ className }: ColourIconProps) {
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
      <circle cx="24" cy="24" r="7" fill="#DC2626" />
      <path
        d="M20.6 24h6.8"
        stroke="#fff"
        strokeWidth="2.4"
        strokeLinecap="round"
      />
    </Drawing>
  );
}

/** A light blue book with a barcode. */
export function CopiesIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="5" y="3" width="22" height="26" rx="3" fill="#38BDF8" />
      <path d="M8 3h3v26H8a3 3 0 0 1-3-3V6a3 3 0 0 1 3-3z" fill="#0369A1" />
      <rect x="13" y="7" width="12" height="9" rx="1" fill="#fff" />
      <path
        d="M15.5 9v5M18 9v5M20 9v5M22.5 9v5"
        stroke="#0F172A"
        strokeWidth="1.3"
      />
    </Drawing>
  );
}

/** A light blue book with a barcode and a green plus. */
export function CopyAddedIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="5" y="3" width="22" height="26" rx="3" fill="#38BDF8" />
      <path d="M8 3h3v26H8a3 3 0 0 1-3-3V6a3 3 0 0 1 3-3z" fill="#0369A1" />
      <rect x="13" y="7" width="12" height="9" rx="1" fill="#fff" />
      <path
        d="M15.5 9v5M18 9v5M20 9v5M22.5 9v5"
        stroke="#0F172A"
        strokeWidth="1.3"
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

/** A light blue book with a barcode and a red minus. */
export function CopyRemovedIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="5" y="3" width="22" height="26" rx="3" fill="#38BDF8" />
      <path d="M8 3h3v26H8a3 3 0 0 1-3-3V6a3 3 0 0 1 3-3z" fill="#0369A1" />
      <rect x="13" y="7" width="12" height="9" rx="1" fill="#fff" />
      <path
        d="M15.5 9v5M18 9v5M20 9v5M22.5 9v5"
        stroke="#0F172A"
        strokeWidth="1.3"
      />
      <circle cx="24" cy="24" r="7" fill="#DC2626" />
      <path
        d="M20.6 24h6.8"
        stroke="#fff"
        strokeWidth="2.4"
        strokeLinecap="round"
      />
    </Drawing>
  );
}

/** A green book with a tick. */
export function AvailableIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="5" y="3" width="22" height="26" rx="3" fill="#22C55E" />
      <path d="M8 3h3v26H8a3 3 0 0 1-3-3V6a3 3 0 0 1 3-3z" fill="#166534" />
      <path
        d="M14.5 15.5l3.3 3.5 5.7-7"
        stroke="#fff"
        strokeWidth="2.6"
        strokeLinecap="round"
        strokeLinejoin="round"
        fill="none"
      />
    </Drawing>
  );
}

/** A red book with a question mark. */
export function LostIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="5" y="3" width="22" height="26" rx="3" fill="#F87171" />
      <path d="M8 3h3v26H8a3 3 0 0 1-3-3V6a3 3 0 0 1 3-3z" fill="#991B1B" />
      <path
        d="M15.8 11.5a3.3 3.3 0 1 1 5 2.8c-1.2.7-1.8 1.3-1.8 2.7"
        stroke="#fff"
        strokeWidth="2.6"
        strokeLinecap="round"
        strokeLinejoin="round"
        fill="none"
      />
      <circle cx="19" cy="21.5" r="1.6" fill="#fff" />
    </Drawing>
  );
}

/** A blue magnifying glass with a tick. */
export function FoundIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <path
        d="M20.5 20.5l7 7"
        stroke="#92400E"
        strokeWidth="5"
        strokeLinecap="round"
      />
      <circle cx="13" cy="13" r="10.5" fill="#2563EB" />
      <circle cx="13" cy="13" r="7.7" fill="#DCFCE7" />
      <path
        d="M9.3 13.2l2.7 2.8 4.8-5.7"
        stroke="#15803D"
        strokeWidth="2.6"
        strokeLinecap="round"
        strokeLinejoin="round"
        fill="none"
      />
    </Drawing>
  );
}

/** A brown box with an arrow down. */
export function WithdrawnIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="3" y="5" width="26" height="8" rx="2" fill="#92400E" />
      <path d="M5 13h22v12a3 3 0 0 1-3 3H8a3 3 0 0 1-3-3z" fill="#D9A066" />
      <path
        d="M16 15.5v8M12.5 20.2l3.5 3.5 3.5-3.5"
        stroke="#7F1D1D"
        strokeWidth="2.5"
        strokeLinecap="round"
        strokeLinejoin="round"
        fill="none"
      />
    </Drawing>
  );
}

/** A green box with an arrow up. */
export function PutBackIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="3" y="5" width="26" height="8" rx="2" fill="#166534" />
      <path d="M5 13h22v12a3 3 0 0 1-3 3H8a3 3 0 0 1-3-3z" fill="#86EFAC" />
      <path
        d="M16 24v-8M12.5 19.3l3.5-3.5 3.5 3.5"
        stroke="#166534"
        strokeWidth="2.5"
        strokeLinecap="round"
        strokeLinejoin="round"
        fill="none"
      />
    </Drawing>
  );
}

/** A yellow book with a crack. */
export function DamagedIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="5" y="3" width="22" height="26" rx="3" fill="#FBBF24" />
      <path d="M8 3h3v26H8a3 3 0 0 1-3-3V6a3 3 0 0 1 3-3z" fill="#B45309" />
      <path
        d="M20 3l-4 8 5 4-5 6 3 8"
        stroke="#78350F"
        strokeWidth="2.2"
        strokeLinejoin="round"
        fill="none"
      />
    </Drawing>
  );
}

/** A yellow book with a plaster. */
export function RepairedIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="5" y="3" width="22" height="26" rx="3" fill="#FBBF24" />
      <path d="M8 3h3v26H8a3 3 0 0 1-3-3V6a3 3 0 0 1 3-3z" fill="#B45309" />
      <g transform="rotate(-40 18 16)">
        <rect x="8" y="12" width="20" height="8" rx="4" fill="#FED7AA" />
        <rect x="14" y="12" width="8" height="8" fill="#FB923C" />
        <circle cx="16.5" cy="14.5" r=".9" fill="#fff" />
        <circle cx="19.5" cy="14.5" r=".9" fill="#fff" />
        <circle cx="16.5" cy="17.5" r=".9" fill="#fff" />
        <circle cx="19.5" cy="17.5" r=".9" fill="#fff" />
      </g>
    </Drawing>
  );
}

/** A purple building. */
export function LocalUseIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <path
        d="M15 3.6a2 2 0 0 1 2 0l11 6A1.3 1.3 0 0 1 27.4 12H4.6A1.3 1.3 0 0 1 4 9.6z"
        fill="#7C3AED"
      />
      <path d="M6 13h4v10H6zM14 13h4v10h-4zM22 13h4v10h-4z" fill="#A78BFA" />
      <rect x="3" y="24" width="26" height="4.5" rx="1.5" fill="#5B21B6" />
    </Drawing>
  );
}

/** A van. */
export function InTransitIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="1.5" y="7" width="18" height="15" rx="2" fill="#F97316" />
      <path d="M20.5 12h5l5 5.5V22h-10z" fill="#2196F3" />
      <path d="M23 14h2l2.6 3H23z" fill="#E0F2FE" />
      <circle cx="8.5" cy="23.5" r="3.5" fill="#334155" />
      <circle cx="24" cy="23.5" r="3.5" fill="#334155" />
      <circle cx="8.5" cy="23.5" r="1.3" fill="#fff" />
      <circle cx="24" cy="23.5" r="1.3" fill="#fff" />
    </Drawing>
  );
}

/** A red no-entry sign. */
export function NotForLoanIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <circle cx="16" cy="16" r="13" fill="#DC2626" />
      <rect x="8" y="13.5" width="16" height="5" rx="1.5" fill="#fff" />
    </Drawing>
  );
}

/** A bell. */
export function RecalledIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <path
        d="M16 3a2 2 0 0 1 2 2v1c4 1 6 4.3 6 8.5 0 5 2 6.5 3 8H5c1-1.5 3-3 3-8C8 10.3 10 7 14 6V5a2 2 0 0 1 2-2z"
        fill="#FBBF24"
      />
      <rect x="4" y="21.5" width="24" height="3" rx="1.5" fill="#B45309" />
      <path d="M12.5 26h7a3.5 3.5 0 0 1-7 0z" fill="#EC4899" />
    </Drawing>
  );
}

/** A padlock. */
export function RestrictedIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <path
        d="M10 15v-4.5a6 6 0 0 1 12 0V15"
        stroke="#64748B"
        strokeWidth="3.5"
        fill="none"
      />
      <rect x="5" y="14" width="22" height="15" rx="3" fill="#F59E0B" />
      <circle cx="16" cy="20" r="2.3" fill="#78350F" />
      <path
        d="M16 21v4"
        stroke="#78350F"
        strokeWidth="2.4"
        strokeLinecap="round"
      />
    </Drawing>
  );
}

/** A pencil. */
export function EditIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <path d="M5 21.5 20.5 6l5.5 5.5L10.5 27 4 28z" fill="#FBBF24" />
      <path d="M5 21.5l5.5 5.5L4 28z" fill="#78350F" />
      <path
        d="M20.5 6l1.8-1.8a2.6 2.6 0 0 1 3.7 0l1.8 1.8a2.6 2.6 0 0 1 0 3.7L26 11.5z"
        fill="#EC4899"
      />
    </Drawing>
  );
}

/** A red bin. */
export function RemoveIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <path
        d="M7 11h18l-1.3 16a2.2 2.2 0 0 1-2.2 2h-11a2.2 2.2 0 0 1-2.2-2z"
        fill="#F87171"
      />
      <rect x="4" y="6.5" width="24" height="4" rx="1.5" fill="#B91C1C" />
      <rect x="12" y="3" width="8" height="4.5" rx="1.5" fill="#B91C1C" />
      <path
        d="M13 15v9M19 15v9"
        stroke="#fff"
        strokeWidth="2.2"
        strokeLinecap="round"
      />
    </Drawing>
  );
}

/** One teal person. */
export function PatronIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <circle cx="16" cy="9.5" r="6" fill="#5EEAD4" />
      <path
        d="M5 27.5C5 21 9.5 17 16 17s11 4 11 10.5a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1z"
        fill="#0D9488"
      />
    </Drawing>
  );
}

/** A teal person with a pencil. */
export function EditPatronIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <circle cx="13" cy="9.5" r="5.7" fill="#5EEAD4" />
      <path
        d="M3 27c0-6.3 4.2-10 10-10s10 3.7 10 10a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1z"
        fill="#0D9488"
      />
      <path
        d="M17 25.5 26 16.5a2.3 2.3 0 0 1 3.3 0l.7.7a2.3 2.3 0 0 1 0 3.3L21 29.5l-5 1z"
        fill="#FBBF24"
      />
      <path d="M17 25.5l4 4-5 1z" fill="#78350F" />
      <path
        d="M26 16.5a2.3 2.3 0 0 1 3.3 0l.7.7a2.3 2.3 0 0 1 0 3.3l-1.3 1.3-4-4z"
        fill="#EC4899"
      />
    </Drawing>
  );
}

/** A blue bag. */
export function BooksOnLoanIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <path
        d="M11 11V8.5a5 5 0 0 1 10 0V11"
        stroke="#1E40AF"
        strokeWidth="2.6"
        fill="none"
      />
      <rect x="12" y="6.5" width="8" height="10" rx="1" fill="#F97316" />
      <path
        d="M5 11h22l1.5 15.5a2.3 2.3 0 0 1-2.3 2.5H5.8a2.3 2.3 0 0 1-2.3-2.5z"
        fill="#3B82F6"
      />
      <path
        d="M11 19.5h10"
        stroke="#fff"
        strokeWidth="2.5"
        strokeLinecap="round"
      />
    </Drawing>
  );
}

/** A trolley of books. */
export function ToFetchIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <path
        d="M2.5 5h3l3.5 16h16"
        stroke="#475569"
        strokeWidth="2.5"
        strokeLinecap="round"
        strokeLinejoin="round"
        fill="none"
      />
      <rect x="10" y="7" width="5" height="11" rx="1" fill="#8B5CF6" />
      <rect x="16" y="4" width="5" height="14" rx="1" fill="#F97316" />
      <rect x="22" y="8" width="5" height="10" rx="1" fill="#14B8A6" />
      <circle cx="12" cy="26" r="2.7" fill="#2196F3" />
      <circle cx="23" cy="26" r="2.7" fill="#2196F3" />
    </Drawing>
  );
}

/** A receipt. */
export function ChargesIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <path
        d="M6 3h20v26l-3.3-2.5L19.3 29 16 26.5 12.7 29l-3.4-2.5L6 29z"
        fill="#FDE68A"
      />
      <path
        d="M11 10h10M11 15h10M11 20h5"
        stroke="#B45309"
        strokeWidth="2.2"
        strokeLinecap="round"
      />
      <circle cx="21" cy="20" r="1.5" fill="#DC2626" />
    </Drawing>
  );
}

/** A green banknote. */
export function PaymentIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="2" y="8" width="28" height="17" rx="2.5" fill="#22C55E" />
      <rect
        x="4.5"
        y="10.5"
        width="23"
        height="12"
        rx="1.5"
        fill="none"
        stroke="#BBF7D0"
        strokeWidth="1.5"
      />
      <circle cx="16" cy="16.5" r="4.2" fill="#166534" />
      <circle cx="16" cy="16.5" r="1.7" fill="#BBF7D0" />
    </Drawing>
  );
}

/** A receipt with a green tick. */
export function WaiverIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <path
        d="M6 3h20v26l-3.3-2.5L19.3 29 16 26.5 12.7 29l-3.4-2.5L6 29z"
        fill="#FDE68A"
      />
      <path
        d="M11 9.5h10M11 14h6"
        stroke="#B45309"
        strokeWidth="2.2"
        strokeLinecap="round"
      />
      <circle cx="24" cy="24" r="7" fill="#15803D" />
      <path
        d="M20.8 24.2l2.3 2.3 4-4.7"
        stroke="#fff"
        strokeWidth="2.3"
        strokeLinecap="round"
        strokeLinejoin="round"
        fill="none"
      />
    </Drawing>
  );
}

/** A medal. */
export function UpgradeIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <path d="M9 3h5l3 9h-5zM23 3h-5l-3 9h5z" fill="#DC2626" />
      <circle cx="16" cy="19.5" r="9.5" fill="#FBBF24" />
      <path
        d="M16 24.5v-9M12.3 18.7l3.7-3.7 3.7 3.7"
        stroke="#78350F"
        strokeWidth="2.6"
        strokeLinecap="round"
        strokeLinejoin="round"
        fill="none"
      />
    </Drawing>
  );
}

/** A membership card with a turning arrow. */
export function RenewMembershipIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="2" y="6" width="28" height="20" rx="3" fill="#0EA5A4" />
      <rect x="2" y="6" width="28" height="5" rx="2.5" fill="#0F766E" />
      <circle cx="10" cy="16" r="2.8" fill="#fff" />
      <path d="M5.5 23c0-2.6 1.9-4 4.5-4s4.5 1.4 4.5 4z" fill="#fff" />
      <path
        d="M18 15.5h8M18 20h5"
        stroke="#fff"
        strokeWidth="2"
        strokeLinecap="round"
      />
      <circle cx="24" cy="24" r="7" fill="#2563EB" />
      <path
        d="M26.8 22.3a3.3 3.3 0 1 0 .4 2.7M27.4 20.5v2.3h-2.3"
        stroke="#fff"
        strokeWidth="1.9"
        strokeLinecap="round"
        strokeLinejoin="round"
        fill="none"
      />
    </Drawing>
  );
}

/** A membership card with a red cross. */
export function TerminateIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="2" y="6" width="28" height="20" rx="3" fill="#0EA5A4" />
      <rect x="2" y="6" width="28" height="5" rx="2.5" fill="#0F766E" />
      <circle cx="10" cy="16" r="2.8" fill="#fff" />
      <path d="M5.5 23c0-2.6 1.9-4 4.5-4s4.5 1.4 4.5 4z" fill="#fff" />
      <path
        d="M18 15.5h8M18 20h5"
        stroke="#fff"
        strokeWidth="2"
        strokeLinecap="round"
      />
      <circle cx="24" cy="24" r="7" fill="#DC2626" />
      <path
        d="M21.6 21.6l4.8 4.8M26.4 21.6l-4.8 4.8"
        stroke="#fff"
        strokeWidth="2.2"
        strokeLinecap="round"
      />
    </Drawing>
  );
}

/** A yellow standing card with a red cross. */
export function CancelReservationIcon({ className }: ColourIconProps) {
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
      <circle cx="24" cy="24" r="7" fill="#DC2626" />
      <path
        d="M21.6 21.6l4.8 4.8M26.4 21.6l-4.8 4.8"
        stroke="#fff"
        strokeWidth="2.2"
        strokeLinecap="round"
      />
    </Drawing>
  );
}

/** Two buildings. */
export function PublishersIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="5" y="4" width="14" height="25" rx="1.5" fill="#6366F1" />
      <rect x="18" y="12" width="10" height="17" rx="1.5" fill="#A5B4FC" />
      <path
        d="M8.5 8.5h2.5M13 8.5h2.5M8.5 13.5h2.5M13 13.5h2.5M8.5 18.5h2.5M13 18.5h2.5"
        stroke="#FEF08A"
        strokeWidth="2.6"
      />
      <path d="M21.5 16.5h3.5M21.5 21h3.5" stroke="#3730A3" strokeWidth="2.4" />
      <rect x="10" y="23" width="4" height="6" fill="#FB923C" />
    </Drawing>
  );
}

/** A gift. */
export function SourcesIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="4" y="13" width="24" height="16" rx="2" fill="#EC4899" />
      <rect x="2.5" y="8.5" width="27" height="6" rx="1.5" fill="#F472B6" />
      <rect x="13.5" y="8.5" width="5" height="20.5" fill="#FDE047" />
      <path
        d="M16 8.5c-5 0-8-1.5-7.5-4S14 3 16 8.5c2-5.5 7-6.5 7.5-4s-2.5 4-7.5 4z"
        fill="#FACC15"
      />
    </Drawing>
  );
}

/** Three stacked books. */
export function SeriesIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="4" y="22" width="24" height="6.5" rx="1.5" fill="#8B5CF6" />
      <rect x="6" y="14" width="22" height="6.5" rx="1.5" fill="#14B8A6" />
      <rect x="4" y="6" width="22" height="6.5" rx="1.5" fill="#F97316" />
      <path
        d="M8 9.2h2M10 17.2h2M14 17.2h1M8 25.2h2M12 25.2h2M16 25.2h1"
        stroke="#fff"
        strokeWidth="2.4"
        strokeLinecap="round"
      />
    </Drawing>
  );
}

/** Two tags. */
export function TagsIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <path
        d="M10 5h7a2.5 2.5 0 0 1 1.8.7l9.5 9.5a2.5 2.5 0 0 1 0 3.6l-7 7z"
        fill="#22C55E"
      />
      <path
        d="M3 9.5A2.5 2.5 0 0 1 5.5 7H13a2.5 2.5 0 0 1 1.8.7l8.5 8.5a2.5 2.5 0 0 1 0 3.6l-7 7a2.5 2.5 0 0 1-3.6 0l-9-9A2.5 2.5 0 0 1 3 16z"
        fill="#0EA5E9"
      />
      <circle cx="8.5" cy="12.5" r="2.2" fill="#fff" />
    </Drawing>
  );
}

/** A picture of a sun and hills with a red cross. */
export function FailedPhotosIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <rect x="2" y="5" width="28" height="22" rx="3" fill="#7DD3FC" />
      <circle cx="10" cy="12" r="3" fill="#FACC15" />
      <path
        d="M2 23l8-6.5 6 5 6-6.5 8 8v1a3 3 0 0 1-3 3H5a3 3 0 0 1-3-3z"
        fill="#16A34A"
      />
      <circle cx="24" cy="24" r="7" fill="#DC2626" />
      <path
        d="M21.6 21.6l4.8 4.8M26.4 21.6l-4.8 4.8"
        stroke="#fff"
        strokeWidth="2.2"
        strokeLinecap="round"
      />
    </Drawing>
  );
}

/** A red magnifying glass with a question mark. */
export function NotFoundIcon({ className }: ColourIconProps) {
  return (
    <Drawing className={className}>
      <path
        d="M20.5 20.5l7 7"
        stroke="#92400E"
        strokeWidth="5"
        strokeLinecap="round"
      />
      <circle cx="13" cy="13" r="10.5" fill="#DC2626" />
      <circle cx="13" cy="13" r="7.7" fill="#FEE2E2" />
      <path
        d="M10.7 11a2.4 2.4 0 1 1 3.5 2.1c-.8.4-1.2.9-1.2 1.9"
        stroke="#991B1B"
        strokeWidth="2"
        strokeLinecap="round"
        fill="none"
      />
      <circle cx="13" cy="17.6" r="1.2" fill="#991B1B" />
    </Drawing>
  );
}
