import {
  BookmarkCheckIcon,
  BookPlusIcon,
  HistoryIcon,
  ImageUpIcon,
  LibraryIcon,
  ListIcon,
  LayoutDashboardIcon,
  TagsIcon,
  Undo2Icon,
  UserPlusIcon,
  UsersIcon,
} from "lucide-react";
import { NavLink } from "react-router";
import { ElephantIcon } from "@/app/ElephantIcon";

const entryClassName =
  "flex h-8 items-center gap-2 overflow-hidden rounded-md px-2 text-body whitespace-nowrap text-sidebar-foreground hover:bg-sidebar-accent aria-[current=page]:bg-sidebar-accent aria-[current=page]:font-medium aria-[current=page]:text-foreground [&[aria-current=page]_svg]:text-brand";

// A group's heading names its list (aria-labelledby), so a screen reader
// announces the group, for example "Patrons, list, 1 item".
const groupHeadingClassName =
  "px-2 pt-4 pb-1 text-small font-medium text-muted-foreground";

/** The sidebar's content: the logo tile, Home, and the grouped entries. */
export function Sidebar() {
  return (
    <div className="flex flex-col gap-0.5 p-3">
      <div className="flex items-center gap-2 p-2 text-label font-semibold text-foreground">
        <span className="grid size-7 place-items-center rounded-lg bg-brand text-on-brand">
          <ElephantIcon aria-hidden="true" className="size-4" />
        </span>
        Minioasis
      </div>
      <nav aria-label="Main" className="flex flex-col gap-0.5">
        <NavLink to="/" end className={entryClassName}>
          <LayoutDashboardIcon aria-hidden="true" className="size-4" />
          Home
        </NavLink>

        <div id="sidebar-patrons" className={groupHeadingClassName}>
          Patrons
        </div>
        <ul aria-labelledby="sidebar-patrons" className="flex flex-col gap-0.5">
          <li>
            {/* end: the entry is not marked on the add patron page or a patron's page. */}
            <NavLink to="/patrons" end className={entryClassName}>
              <UsersIcon aria-hidden="true" className="size-4" />
              Patrons
            </NavLink>
          </li>
          <li>
            <NavLink to="/patrons/new" className={entryClassName}>
              <UserPlusIcon aria-hidden="true" className="size-4" />
              Add patron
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
              Check in
            </NavLink>
          </li>
          <li>
            <NavLink to="/ready-for-pickup" className={entryClassName}>
              <BookmarkCheckIcon aria-hidden="true" className="size-4" />
              Ready for pickup
            </NavLink>
          </li>
          <li>
            <NavLink to="/history" className={entryClassName}>
              <HistoryIcon aria-hidden="true" className="size-4" />
              History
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
            {/* end: the entry is not marked on the add title page or a title's page. */}
            <NavLink to="/titles" end className={entryClassName}>
              <LibraryIcon aria-hidden="true" className="size-4" />
              Titles
            </NavLink>
          </li>
          <li>
            <NavLink to="/titles/new" className={entryClassName}>
              <BookPlusIcon aria-hidden="true" className="size-4" />
              Add title
            </NavLink>
          </li>
          <li>
            <NavLink to="/batch-covers" className={entryClassName}>
              <ImageUpIcon aria-hidden="true" className="size-4" />
              Batch upload covers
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
            <NavLink to="/patron-types" className={entryClassName}>
              <TagsIcon aria-hidden="true" className="size-4" />
              Patron types
            </NavLink>
          </li>
          <li>
            <NavLink to="/catalogue-lists" className={entryClassName}>
              <ListIcon aria-hidden="true" className="size-4" />
              Catalogue lists
            </NavLink>
          </li>
        </ul>
      </nav>
    </div>
  );
}
