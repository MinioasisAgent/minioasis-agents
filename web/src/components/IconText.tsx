import type { ColourIcon } from "./ColourIcons";

/**
 * Words with their colour icon before them, for a table's cell or a menu
 * (brief 015, part 2, steps 7 and 8). Words that do not fit are cut with "…"
 * (FE-009).
 */
export function IconText({
  icon: Icon,
  text,
}: {
  /** Undefined for a value that has no icon. */
  icon: ColourIcon | undefined;
  text: string;
}) {
  return (
    <span className="flex items-center gap-2">
      {Icon !== undefined && <Icon className="size-5" />}
      <span className="truncate">{text}</span>
    </span>
  );
}
