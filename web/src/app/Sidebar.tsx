import {
  BookOpenIcon,
  BookPlusIcon,
  LayoutDashboardIcon,
  SearchIcon,
  TagsIcon,
  Undo2Icon,
  UserPlusIcon,
} from "lucide-react";
import { NavLink } from "react-router";

const entryClassName =
  "flex h-8 items-center gap-2 rounded-md px-2 text-body text-sidebar-foreground hover:bg-sidebar-accent aria-[current=page]:bg-sidebar-accent aria-[current=page]:font-medium aria-[current=page]:text-foreground [&[aria-current=page]_svg]:text-brand";

// A group's heading names its list (aria-labelledby), so a screen reader
// announces the group, for example "Members, list, 1 item".
const groupHeadingClassName =
  "px-2 pt-4 pb-1 text-small font-medium text-muted-foreground";

/** The sidebar's content: the logo tile, Home, and the grouped entries. */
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
        <NavLink to="/" end className={entryClassName}>
          <LayoutDashboardIcon aria-hidden="true" className="size-4" />
          Home
        </NavLink>

        <div id="sidebar-members" className={groupHeadingClassName}>
          Members
        </div>
        <ul aria-labelledby="sidebar-members" className="flex flex-col gap-0.5">
          <li>
            {/* end: the entry is not marked on the add member page or a member's page. */}
            <NavLink to="/members" end className={entryClassName}>
              <SearchIcon aria-hidden="true" className="size-4" />
              Find member
            </NavLink>
          </li>
          <li>
            <NavLink to="/members/new" className={entryClassName}>
              <UserPlusIcon aria-hidden="true" className="size-4" />
              Add member
            </NavLink>
          </li>
        </ul>

        <div id="sidebar-circulation" className={groupHeadingClassName}>
          Circulation
        </div>
        <ul
          aria-labelledby="sidebar-circulation"
          className="flex flex-col gap-0.5"
        >
          <li>
            <NavLink to="/returns" className={entryClassName}>
              <Undo2Icon aria-hidden="true" className="size-4" />
              Return books
            </NavLink>
          </li>
        </ul>

        <div id="sidebar-catalogue" className={groupHeadingClassName}>
          Catalogue
        </div>
        <ul
          aria-labelledby="sidebar-catalogue"
          className="flex flex-col gap-0.5"
        >
          <li>
            <NavLink to="/titles/new" className={entryClassName}>
              <BookPlusIcon aria-hidden="true" className="size-4" />
              Add title
            </NavLink>
          </li>
        </ul>

        <div id="sidebar-settings" className={groupHeadingClassName}>
          Settings
        </div>
        <ul
          aria-labelledby="sidebar-settings"
          className="flex flex-col gap-0.5"
        >
          <li>
            <NavLink to="/member-types" className={entryClassName}>
              <TagsIcon aria-hidden="true" className="size-4" />
              Member types
            </NavLink>
          </li>
        </ul>
      </nav>
    </div>
  );
}
