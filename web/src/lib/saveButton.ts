/**
 * When the save button of a form that adds or changes a record is enabled,
 * and which field messages show (FE-007, brief 015, part 2, step 6). Each
 * form checks its fields with its own checks; this module only turns their
 * result into what the form shows.
 */

/** The message of each field that fails a check. A field without a problem has no entry. */
export type Problems<Field extends string> = Partial<Record<Field, string>>;

/** The lines of FE-007 beside a disabled save button. */
export const fillInFieldsReason = "Fill in the fields marked * to save.";
export const noChangesReason = "No changes to save.";
export const correctFieldsReason = "Correct the fields marked in red to save.";

/**
 * An add form starts empty. An edit form starts with the saved record, and
 * `changed` says whether at least one field differs from it.
 */
export type FormKind = { kind: "add" } | { kind: "edit"; changed: boolean };

/**
 * The line that says why the save button is disabled, or `undefined` when
 * the button is enabled. An add form is enabled when every field is valid;
 * an edit form also needs a changed field.
 */
export function saveBlockedReason(
  form: FormKind,
  problems: Problems<string>,
): string | undefined {
  const valid = Object.keys(problems).length === 0;
  if (form.kind === "add") {
    return valid ? undefined : fillInFieldsReason;
  }
  if (!form.changed) {
    return noChangesReason;
  }
  return valid ? undefined : correctFieldsReason;
}

/** The fields, of `fields`, whose value in `values` differs from the value in `saved`. */
export function changedFields<Field extends string>(
  fields: readonly Field[],
  values: Readonly<Record<Field, unknown>>,
  saved: Readonly<Record<Field, unknown>>,
): Set<Field> {
  return new Set(fields.filter((field) => values[field] !== saved[field]));
}

/**
 * The messages that the form shows. A field shows its message once staff
 * have changed it. On an edit form, once any field differs from the saved
 * record, every field shows its message.
 */
export function shownProblems<Field extends string>(
  problems: Problems<Field>,
  changedByStaff: ReadonlySet<Field>,
  form: FormKind,
): Problems<Field> {
  if (form.kind === "edit" && form.changed) {
    return problems;
  }
  const shown: Problems<Field> = {};
  for (const field of changedByStaff) {
    if (problems[field] !== undefined) {
      shown[field] = problems[field];
    }
  }
  return shown;
}
