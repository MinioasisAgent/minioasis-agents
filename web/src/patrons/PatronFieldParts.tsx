import { useId } from "react";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import {
  NativeSelect,
  NativeSelectOption,
} from "@/components/ui/native-select";
import { RadioGroup, RadioGroupItem } from "@/components/ui/radio-group";
import { Textarea } from "@/components/ui/textarea";
import { RequiredMark } from "@/components/FormParts";
import type { Problems } from "@/lib/saveButton";
import {
  listChoices,
  type PatronDetailsField,
  type PatronDetailsValues,
  type PatronField,
  type PatronFormValues,
} from "./addPatronForm";
import { patronLabels } from "./labels";

/**
 * The fields of the patron form, one by one, which Add patron (brief 003) and
 * the patron's page (brief 017) place in their own order and layout. Each
 * field shows its message directly below it and is marked with
 * `aria-invalid` (FE-007). A changed field is tinted. The patron type is a
 * field of Add patron only (brief 028), which builds it with `marks` and
 * `message`.
 */

/** Marks the element that holds a field's label, control, and message. */
export const fieldAttribute = "data-patron-field";

export interface PatronFieldPartsProps {
  values: PatronDetailsValues;
  /** The message that each field shows (FE-007). */
  problems: Problems<PatronField>;
  /** The field that the backend's answer named (brief 003, part 2, step 5). */
  invalidField: PatronField | undefined;
  /** The fields that differ from the saved record, which are tinted. */
  changed: ReadonlySet<PatronField>;
  /**
   * The state and country that the saved record holds. One that is not in
   * its list shows as an extra choice (brief 024, step 8).
   */
  stored: Pick<PatronDetailsValues, "state" | "country">;
  /** Whether every field is read-only, with its normal look. */
  readOnly: boolean;
  onChange: <Field extends PatronDetailsField>(
    field: Field,
    value: PatronFormValues[Field],
  ) => void;
  register: (field: PatronField) => (element: HTMLElement | null) => void;
}

export function usePatronFieldParts({
  values,
  problems,
  invalidField,
  changed,
  stored,
  readOnly,
  onChange,
  register,
}: PatronFieldPartsProps) {
  const formId = useId();
  const controlId = (field: PatronField) => `${formId}-${field}`;
  const messageId = (field: PatronField) => `${formId}-${field}-message`;
  const isInvalid = (field: PatronField) =>
    problems[field] !== undefined || field === invalidField ? true : undefined;
  /** The props that mark a control: invalid, and described by its message. */
  const marks = (field: PatronField, described: string[] = []) => {
    const describedBy = [
      ...described,
      ...(problems[field] === undefined ? [] : [messageId(field)]),
    ];
    return {
      id: controlId(field),
      ref: register(field),
      "data-changed": changed.has(field) || undefined,
      "aria-invalid": isInvalid(field),
      "aria-describedby":
        describedBy.length > 0 ? describedBy.join(" ") : undefined,
    };
  };
  const message = (field: PatronField) =>
    problems[field] === undefined ? null : (
      <p id={messageId(field)} className="text-small text-destructive">
        {problems[field]}
      </p>
    );

  const text = (
    field: Exclude<PatronDetailsField, "gender">,
    label: string,
    required: boolean,
    className = "",
  ) => (
    <div
      className={`flex flex-col gap-1.5 ${className}`}
      {...{ [fieldAttribute]: field }}
    >
      <Label htmlFor={controlId(field)}>
        {label}
        {required && <RequiredMark />}
      </Label>
      <Input
        type="text"
        value={values[field]}
        readOnly={readOnly}
        onChange={(event) => {
          onChange(field, event.target.value);
        }}
        aria-required={required || undefined}
        {...marks(field)}
      />
      {message(field)}
    </div>
  );

  const genderLabelId = `${formId}-gender-label`;
  const gender = () => (
    <div className="flex flex-col gap-1.5" {...{ [fieldAttribute]: "gender" }}>
      <span id={genderLabelId} className="flex gap-2 text-label">
        {patronLabels.gender}
        <RequiredMark />
      </span>
      <RadioGroup
        value={values.gender}
        onValueChange={(value: unknown) => {
          if (value === "male" || value === "female") {
            onChange("gender", value);
          }
        }}
        readOnly={readOnly}
        aria-labelledby={genderLabelId}
        aria-required
        aria-invalid={isInvalid("gender")}
        aria-describedby={
          problems.gender === undefined ? undefined : messageId("gender")
        }
        data-changed={changed.has("gender") || undefined}
        className="flex h-9 items-center gap-6 rounded-md px-2 data-changed:bg-changed"
      >
        <Label className="cursor-pointer font-normal">
          <RadioGroupItem
            value="male"
            ref={register("gender")}
            aria-invalid={isInvalid("gender")}
          />
          Male
        </Label>
        <Label className="cursor-pointer font-normal">
          <RadioGroupItem value="female" aria-invalid={isInvalid("gender")} />
          Female
        </Label>
      </RadioGroup>
      {message("gender")}
    </div>
  );

  /**
   * State or Country: a list with the empty choice "—" first, then the stored
   * value when it is not in the list, then the listed values (brief 024,
   * steps 6 to 8). Every choice is valid, so the list has no check of its own.
   */
  const choice = (
    field: "state" | "country",
    label: string,
    listed: readonly string[],
  ) => (
    <div className="flex flex-col gap-1.5" {...{ [fieldAttribute]: field }}>
      <Label htmlFor={controlId(field)}>{label}</Label>
      <NativeSelect
        value={values[field]}
        onChange={(event) => {
          onChange(field, event.target.value);
        }}
        aria-readonly={readOnly || undefined}
        {...marks(field)}
      >
        <NativeSelectOption value="">—</NativeSelectOption>
        {listChoices(listed, stored[field]).map((value) => (
          <NativeSelectOption key={value} value={value}>
            {value}
          </NativeSelectOption>
        ))}
      </NativeSelect>
      {message(field)}
    </div>
  );

  const noteHintId = `${formId}-note-hint`;
  const note = (className = "") => (
    <div
      className={`flex flex-col gap-1.5 ${className}`}
      {...{ [fieldAttribute]: "note" }}
    >
      <div className="flex items-baseline gap-3">
        <Label htmlFor={controlId("note")}>{patronLabels.note}</Label>
        <p id={noteHintId} className="text-small text-muted-foreground">
          For library internal use
        </p>
      </div>
      <Textarea
        rows={2}
        className="min-h-16"
        value={values.note}
        readOnly={readOnly}
        onChange={(event) => {
          onChange("note", event.target.value);
        }}
        {...marks("note", [noteHintId])}
      />
      {message("note")}
    </div>
  );

  return {
    text,
    gender,
    choice,
    note,
    controlId,
    marks,
    message,
  };
}
