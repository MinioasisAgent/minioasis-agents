import { MoonIcon, SunIcon } from "lucide-react";
import { Outlet } from "react-router";
import { Button } from "@/components/ui/button";
import { useTheme } from "@/theme/useTheme";
import { Sidebar } from "./Sidebar";
import { SignInNotice } from "./SignInNotice";

/** The app shell of the design: a 248px sidebar, a 56px header, and the page. */
export function AppShell() {
  const { theme, toggleTheme } = useTheme();
  const dark = theme === "dark";

  return (
    <div className="grid min-h-dvh grid-cols-[248px_minmax(0,1fr)] bg-background text-foreground">
      <aside className="border-r border-sidebar-border bg-sidebar text-sidebar-foreground">
        <Sidebar />
      </aside>

      <div className="flex min-w-0 flex-col">
        <header className="flex h-14 items-center gap-2 border-b border-border px-6">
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
