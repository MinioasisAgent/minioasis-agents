import { useSyncExternalStore } from "react";
import { signInRecovery } from "@/api/api";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";

/**
 * Shows the notice of a 401 that did not reload the page (FE-004), with
 * "Reload page" below it, which stays when staff close the notice (brief 040,
 * part 2, step 3).
 */
export function SignInNotice() {
  const notice = useSyncExternalStore(
    signInRecovery.subscribe,
    signInRecovery.getNotice,
  );

  if (notice === null) {
    return null;
  }

  return (
    <div className="flex flex-col items-start gap-4">
      <Alert message={notice}>
        <AlertTitle>{notice.title}</AlertTitle>
        {notice.detail !== undefined && (
          <AlertDescription className="text-muted-foreground">
            {notice.detail}
          </AlertDescription>
        )}
      </Alert>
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
