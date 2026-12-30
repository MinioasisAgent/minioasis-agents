import type { ReactNode } from "react";
import type { ColourIcon } from "./ColourIcons";

/**
 * The headings of a page and of a section, each with its colour icon at the
 * left (brief 015, part 2, step 8). The icon stays beside the first line of
 * the words, and the baseline of a heading is that of its words, so that a
 * text beside the heading lines up with them.
 */
export function PageHeading({
  icon: Icon,
  children,
}: {
  icon: ColourIcon;
  children: ReactNode;
}) {
  return (
    <h1 className="flex items-baseline gap-3 text-page-title">
      <Icon className="size-8 self-start" />
      {children}
    </h1>
  );
}

export function SectionHeading({
  id,
  icon: Icon,
  children,
}: {
  /** The id by which the section takes its accessible name from the heading. */
  id: string;
  icon: ColourIcon;
  children: ReactNode;
}) {
  return (
    <h2 id={id} className="flex items-baseline gap-2.5 text-section-title">
      <Icon className="mt-0.5 size-6 self-start" />
      {children}
    </h2>
  );
}
