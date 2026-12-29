import type { Ref } from "react";
import { photoFileTypes } from "./preparePhoto";

/**
 * The hidden file input behind "Add cover photo" and "Replace photo". It opens
 * the browser's file dialog for JPEG, PNG, and WebP files (brief 012, part 2,
 * step 2).
 */
export function PhotoFileInput({
  ref,
  onFile,
}: {
  ref: Ref<HTMLInputElement>;
  onFile: (file: File) => void;
}) {
  return (
    <PhotoFilesInput
      ref={ref}
      multiple={false}
      onFiles={([file]) => {
        if (file !== undefined) {
          onFile(file);
        }
      }}
    />
  );
}

/**
 * The hidden file input of one photo, or, with `multiple`, of many photos at
 * once (brief 059, part 2, step 2). Its value is cleared after each choice, so
 * that choosing the same file again is a new choice.
 */
export function PhotoFilesInput({
  ref,
  multiple,
  onFiles,
}: {
  ref: Ref<HTMLInputElement>;
  multiple: boolean;
  /** Takes at least one file. */
  onFiles: (files: File[]) => void;
}) {
  return (
    <input
      ref={ref}
      type="file"
      accept={photoFileTypes}
      multiple={multiple}
      hidden
      tabIndex={-1}
      onChange={(event) => {
        const files = [...(event.target.files ?? [])];
        event.target.value = "";
        if (files.length > 0) {
          onFiles(files);
        }
      }}
    />
  );
}
