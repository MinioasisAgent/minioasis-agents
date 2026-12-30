import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import type { ColourIcon } from "@/components/ColourIcons";

/** The HTML that the server renderer draws for the colour icon `icon` (brief 015, part 2, steps 7 and 8). */
export function iconHtml(icon: ColourIcon, className = "size-5") {
  return renderToStaticMarkup(createElement(icon, { className }));
}

/** The same for the icon of a page's heading and of a section's heading. */
export const pageIconHtml = (icon: ColourIcon) =>
  iconHtml(icon, "size-8 self-start");
export const sectionIconHtml = (icon: ColourIcon) =>
  iconHtml(icon, "mt-0.5 size-6 self-start");
