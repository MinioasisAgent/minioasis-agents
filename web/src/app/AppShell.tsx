import { useEffect, useState } from "react";
import { MenuIcon, MoonIcon, SunIcon } from "lucide-react";
import { Outlet } from "react-router";
import { Button } from "@/components/ui/button";
import {
  Sheet,
  SheetContent,
  SheetTitle,
  SheetTrigger,
} from "@/components/ui/sheet";
import { useTheme } from "@/theme/useTheme";
import { Sidebar } from "./Sidebar";
import { SignInNotice } from "./SignInNotice";

// The width from which the sidebar is shown: --breakpoint-shell in index.css.
const wideScreen = "(min-width: 47.5rem)";

/** The app shell of the design: a 248px sidebar, a 56px header, and the page. */
export function AppShell() {
  const { theme, toggleTheme } = useTheme();
  const [menuOpen, setMenuOpen] = useState(false);

  // The menu panel exists only below the breakpoint, so it closes when the window grows past it.
  useEffect(() => {
    const query = window.matchMedia(wideScreen);
    const closeWhenWide = () => {
      if (query.matches) {
        setMenuOpen(false);
      }
    };
    query.addEventListener("change", closeWhenWide);
    return () => {
      query.removeEventListener("change", closeWhenWide);
    };
  }, []);

  const dark = theme === "dark";

  return (
    <div className="grid min-h-dvh grid-cols-1 bg-background text-foreground shell:grid-cols-[248px_minmax(0,1fr)]">
      <aside className="hidden border-r border-sidebar-border bg-sidebar text-sidebar-foreground shell:block">
        <Sidebar />
      </aside>

      <div className="flex min-w-0 flex-col">
        <header className="flex h-14 items-center gap-2 border-b border-border px-6">
          <Sheet open={menuOpen} onOpenChange={setMenuOpen}>
            <SheetTrigger
              render={
                <Button
                  variant="ghost"
                  size="icon"
                  className="-ml-2 shell:hidden"
                  aria-label="Open menu"
                />
              }
            >
              <MenuIcon aria-hidden="true" />
            </SheetTrigger>
            <SheetContent className="w-62 border-r border-sidebar-border bg-sidebar text-sidebar-foreground">
              <SheetTitle className="sr-only">Menu</SheetTitle>
              <Sidebar
                onNavigate={() => {
                  setMenuOpen(false);
                }}
              />
            </SheetContent>
          </Sheet>

          <Button
            variant="ghost"
            size="icon"
            className="ml-auto"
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
