import { useSyncExternalStore } from "react";
import { signInRecovery } from "@/api/api";
import { Button } from "@/components/ui/button";

/** Shows the notice of a 401 that did not reload the page (FE-004). */
export function SignInNotice() {
  const notice = useSyncExternalStore(
    signInRecovery.subscribe,
    signInRecovery.getNotice,
  );

  if (notice === null) {
    return null;
  }

  return (
    <div
      role="alert"
      className="flex flex-wrap items-center justify-between gap-4 rounded-xl border border-border bg-card p-4 shadow-xs"
    >
      <div>
        <p className="text-label text-foreground">{notice.title}</p>
        {notice.detail !== undefined && (
          <p className="text-body text-muted-foreground">{notice.detail}</p>
        )}
      </div>
      <Button
        variant="outline"
        onClick={() => {
          window.location.reload();
        }}
      >
        Reload page
      </Button>
    </div>
  );
}
