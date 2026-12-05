import {
  BookOpenIcon,
  LayoutDashboardIcon,
  TagsIcon,
  UserPlusIcon,
} from "lucide-react";
import { NavLink } from "react-router";

/** The sidebar's content: the logo tile and the entries. */
export function Sidebar() {
  return (
    <div className="flex flex-col gap-0.5 p-3">
      <div className="flex items-center gap-2 p-2 text-label font-semibold text-foreground">
        <span className="grid size-7 place-items-center rounded-lg bg-brand text-on-brand">
          <BookOpenIcon aria-hidden="true" className="size-4" />
        </span>
        Minioasis
      </div>
      <nav aria-label="Main" className="flex flex-col gap-0.5">
        <NavLink
          to="/"
          end
          className="flex h-8 items-center gap-2 rounded-md px-2 text-body text-sidebar-foreground hover:bg-sidebar-accent aria-[current=page]:bg-sidebar-accent aria-[current=page]:font-medium aria-[current=page]:text-foreground [&[aria-current=page]_svg]:text-brand"
        >
          <LayoutDashboardIcon aria-hidden="true" className="size-4" />
          Home
        </NavLink>
        <NavLink
          to="/members/new"
          className="flex h-8 items-center gap-2 rounded-md px-2 text-body text-sidebar-foreground hover:bg-sidebar-accent aria-[current=page]:bg-sidebar-accent aria-[current=page]:font-medium aria-[current=page]:text-foreground [&[aria-current=page]_svg]:text-brand"
        >
          <UserPlusIcon aria-hidden="true" className="size-4" />
          Add member
        </NavLink>
        <NavLink
          to="/member-types"
          className="flex h-8 items-center gap-2 rounded-md px-2 text-body text-sidebar-foreground hover:bg-sidebar-accent aria-[current=page]:bg-sidebar-accent aria-[current=page]:font-medium aria-[current=page]:text-foreground [&[aria-current=page]_svg]:text-brand"
        >
          <TagsIcon aria-hidden="true" className="size-4" />
          Member types
        </NavLink>
      </nav>
    </div>
  );
}
