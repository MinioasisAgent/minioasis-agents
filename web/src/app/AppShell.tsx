import { useId, useRef, type KeyboardEvent, type PointerEvent } from "react";
import {
  MoonIcon,
  PanelLeftCloseIcon,
  PanelLeftOpenIcon,
  SunIcon,
} from "lucide-react";
import { Outlet } from "react-router";
import { Button } from "@/components/ui/button";
import { useTheme } from "@/theme/useTheme";
import { Sidebar } from "./Sidebar";
import {
  maxSidebarWidth,
  minSidebarWidth,
  widthAfterDrag,
  widthAfterKey,
} from "./sidebarLayout";
import { SignInNotice } from "./SignInNotice";
import { useSidebar } from "./useSidebar";

/** The version label beside the theme button (brief 052, part 2, step 9). */
const versionLabel = "v 0.1.0";

/**
 * The app shell: the sidebar, a 56px header, and the page. Staff can drag the
 * sidebar's right edge to resize it, and the button at the left of the header
 * closes and opens it (brief 015, part 2, step 1). While it is closed, the
 * page uses the whole width of the window.
 */
export function AppShell() {
  const { theme, toggleTheme } = useTheme();
  const sidebar = useSidebar();
  const sidebarId = useId();
  const dark = theme === "dark";

  return (
    <div className="flex min-h-dvh bg-background text-foreground">
      <aside
        id={sidebarId}
        hidden={sidebar.closed}
        style={{ width: sidebar.width }}
        className="relative shrink-0 border-r border-sidebar-border bg-sidebar text-sidebar-foreground"
      >
        <Sidebar />
        <ResizeHandle
          sidebarId={sidebarId}
          width={sidebar.width}
          onResize={sidebar.resize}
          onResizeEnd={sidebar.storeWidth}
        />
      </aside>

      <div className="flex min-w-0 flex-1 flex-col">
        <header className="flex h-14 items-center gap-2 border-b border-border px-4">
          <Button
            variant="ghost"
            size="icon"
            aria-label={
              sidebar.closed ? "Open the sidebar" : "Close the sidebar"
            }
            aria-expanded={!sidebar.closed}
            aria-controls={sidebarId}
            onClick={sidebar.toggle}
          >
            {sidebar.closed ? (
              <PanelLeftOpenIcon aria-hidden="true" />
            ) : (
              <PanelLeftCloseIcon aria-hidden="true" />
            )}
          </Button>
          {/* Fixed text, which no build, setting, or answer changes (brief 052, part 2, steps 8 and 9). */}
          <span className="ml-auto text-small text-muted-foreground">
            {versionLabel}
          </span>
          <Button
            variant="ghost"
            size="icon"
            aria-label={dark ? "Switch to light theme" : "Switch to dark theme"}
            onClick={toggleTheme}
          >
            {dark ? (
              <SunIcon aria-hidden="true" />
            ) : (
              <MoonIcon aria-hidden="true" />
            )}
          </Button>
        </header>

        <main className="flex flex-col gap-6 p-6">
          <SignInNotice />
          <Outlet />
        </main>
      </div>
    </div>
  );
}

/**
 * The sidebar's right edge, which staff drag to resize the sidebar. It is a
 * focusable separator, so the arrow keys, Home, and End resize it too.
 */
function ResizeHandle({
  sidebarId,
  width,
  onResize,
  onResizeEnd,
}: {
  sidebarId: string;
  width: number;
  onResize: (width: number) => void;
  onResizeEnd: (width: number) => void;
}) {
  // Where the drag started, while staff drag.
  const drag = useRef<{ x: number; width: number } | undefined>(undefined);
  // The width during the drag, which is stored when it ends.
  const dragged = useRef(width);

  function start(event: PointerEvent<HTMLDivElement>) {
    if (event.button !== 0) {
      return;
    }
    // No text is selected while staff drag.
    event.preventDefault();
    event.currentTarget.setPointerCapture(event.pointerId);
    drag.current = { x: event.clientX, width };
    dragged.current = width;
  }

  function move(event: PointerEvent<HTMLDivElement>) {
    if (drag.current === undefined) {
      return;
    }
    dragged.current = widthAfterDrag(
      drag.current.width,
      drag.current.x,
      event.clientX,
    );
    onResize(dragged.current);
  }

  function end() {
    if (drag.current === undefined) {
      return;
    }
    drag.current = undefined;
    onResizeEnd(dragged.current);
  }

  function key(event: KeyboardEvent<HTMLDivElement>) {
    const next = widthAfterKey(width, event.key);
    if (next === undefined) {
      return;
    }
    event.preventDefault();
    onResize(next);
    onResizeEnd(next);
  }

  return (
    <div
      role="separator"
      aria-orientation="vertical"
      aria-label="Resize the sidebar"
      aria-controls={sidebarId}
      aria-valuenow={width}
      aria-valuemin={minSidebarWidth}
      aria-valuemax={maxSidebarWidth}
      tabIndex={0}
      onPointerDown={start}
      onPointerMove={move}
      onPointerUp={end}
      onPointerCancel={end}
      onKeyDown={key}
      className="absolute top-0 -right-1 z-10 h-full w-2 cursor-col-resize touch-none hover:bg-brand/30 focus-visible:bg-brand/30"
    />
  );
}
