import type { Ref } from "react";
import { photoFileTypes } from "./preparePhoto";

/**
 * The hidden file input behind "Add cover photo" and "Replace photo". It opens
 * the browser's file dialog for JPEG, PNG, and WebP files (brief 012, part 2,
 * step 2). Its value is cleared after each choice, so that choosing the same
 * file again is a new choice.
 */
export function PhotoFileInput({
  ref,
  onFile,
}: {
  ref: Ref<HTMLInputElement>;
  onFile: (file: File) => void;
}) {
  return (
    <input
      ref={ref}
      type="file"
      accept={photoFileTypes}
      hidden
      tabIndex={-1}
      onChange={(event) => {
        const file = event.target.files?.[0];
        event.target.value = "";
        if (file !== undefined) {
          onFile(file);
        }
      }}
    />
  );
}
