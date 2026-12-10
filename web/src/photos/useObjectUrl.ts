import { useEffect, useState } from "react";

/** An object URL for the blob, freed when the blob changes or the component goes. */
export function useObjectUrl(blob: Blob | undefined): string | undefined {
  const [url, setUrl] = useState<{ blob: Blob; url: string } | undefined>();

  useEffect(() => {
    if (blob === undefined) {
      return;
    }
    const created = URL.createObjectURL(blob);
    setUrl({ blob, url: created });
    return () => {
      URL.revokeObjectURL(created);
    };
  }, [blob]);

  return url !== undefined && url.blob === blob ? url.url : undefined;
}
