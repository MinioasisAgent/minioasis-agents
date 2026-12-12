import { useEffect, type ReactNode, type RefObject } from "react";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { CatalogueBox } from "@/catalogueLists/CatalogueBox";
import { RequiredMark } from "@/components/FormParts";
import {
  NativeSelect,
  NativeSelectOption,
} from "@/components/ui/native-select";
import type { Problems } from "@/lib/saveButton";
import type { Choice } from "./editTitle";
import type {
  TitleFormField,
  TitleFormValues,
  TitleTextField,
} from "./titleForm";
import { titleFieldLabels } from "./labels";

/**
 * The title's fields of brief 013, part 2, step 2, which the add title form
 * and the edit title form (brief 014, part 2, step 1) share.
 */

/** Where the focus goes next: a new copy row, or the place that a refused title chose. */
export type FocusRequest =
  | { kind: "field"; field: TitleFormField }
  | { kind: "after-failure"; field: TitleFormField | undefined };

/** Marks the element that holds a field's label, control, and message. */
const fieldAttribute = "data-title-field";

export type TitleControls = RefObject<
  Partial<Record<TitleFormField, HTMLElement | null>>
>;

/**
 * Moves the focus as `request` says. After a refused title, the panel above
 * the form is shown first, and the field that the answer names, or else the
 * panel, takes the focus (brief 003, part 2, step 5).
 */
export function useTitleFocus(
  request: FocusRequest | undefined,
  controls: TitleControls,
  failurePanel: RefObject<HTMLDivElement | null>,
) {
  useEffect(() => {
    if (request === undefined) {
      return;
    }
    if (request.kind === "field") {
      const control = controls.current[request.field];
      control?.focus();
      control
        ?.closest(`[${fieldAttribute}]`)
        ?.scrollIntoView({ block: "nearest" });
      return;
    }
    window.scrollTo({ top: 0, behavior: "instant" });
    if (request.field === undefined) {
      failurePanel.current?.focus({ preventScroll: true });
    } else {
      controls.current[request.field]?.focus({ preventScroll: true });
    }
  }, [request, controls, failurePanel]);
}

/** What each field of a title form needs: its identifiers, its marks, and its box with its message. */
export interface TitleFieldKit {
  controlId: (field: TitleFormField) => string;
  marks: (field: TitleFormField) => {
    id: string;
    ref: (element: HTMLElement | null) => void;
    "data-changed": true | undefined;
    "aria-invalid": true | undefined;
    "aria-describedby": string | undefined;
  };
  fieldBox: (
    field: TitleFormField,
    children: ReactNode,
    className?: string,
  ) => ReactNode;
}

export function titleFieldKit({
  formId,
  problems,
  invalidField,
  changed = new Set(),
  controls,
}: {
  formId: string;
  /** The message that each field shows (FE-007). */
  problems: Problems<TitleFormField>;
  /** The fields that differ from the saved record, which are tinted (FE-007). */
  changed?: ReadonlySet<TitleFormField>;
  /** The field that the backend's answer named (brief 003, part 2, step 5). */
  invalidField: TitleFormField | undefined;
  controls: TitleControls;
}): TitleFieldKit {
  const controlId = (field: TitleFormField) => `${formId}-${field}`;
  const messageId = (field: TitleFormField) => `${formId}-${field}-message`;
  return {
    controlId,
    marks: (field) => ({
      id: controlId(field),
      ref: (element) => {
        controls.current[field] = element;
      },
      "data-changed": changed.has(field) || undefined,
      "aria-invalid":
        problems[field] !== undefined || field === invalidField || undefined,
      "aria-describedby":
        problems[field] === undefined ? undefined : messageId(field),
    }),
    fieldBox: (field, children, className = "") => (
      <div
        className={`flex flex-col gap-1.5 ${className}`}
        {...{ [fieldAttribute]: field }}
      >
        {children}
        {problems[field] !== undefined && (
          <p id={messageId(field)} className="text-small text-destructive">
            {problems[field]}
          </p>
        )}
      </div>
    ),
  };
}

/**
 * The nine fields of the title, in the order of the form. While the form
 * waits for an answer, every field keeps its normal look: a text field and
 * the Publisher box are read-only, and a change of a list is ignored by
 * `onChange` (FE-007). Publisher is chosen from the publisher list (brief
 * 026, part 2, step 5). `heldPublisher` is the publisher that the title holds
 * on the edit form, which the box marks when the list does not hold it
 * (step 6). `children` follow the fields in the same grid.
 */
export function TitleFields({
  kit,
  values,
  sending,
  materialTypes,
  languages,
  bindings,
  heldPublisher,
  onChange,
  children,
}: {
  kit: TitleFieldKit;
  values: TitleFormValues;
  sending: boolean;
  materialTypes: readonly Choice[];
  languages: readonly Choice[];
  bindings: readonly Choice[];
  heldPublisher?: string | null;
  onChange: (field: TitleTextField, value: string) => void;
  children?: ReactNode;
}) {
  const { controlId, marks, fieldBox } = kit;

  const textField = (
    field: "title" | "isbn" | "classMark" | "author" | "subject",
    label: string,
    required = false,
    className = "",
  ) =>
    fieldBox(
      field,
      <>
        <Label htmlFor={controlId(field)}>
          {label}
          {required && <RequiredMark />}
        </Label>
        <Input
          type="text"
          autoComplete="off"
          value={values[field]}
          readOnly={sending}
          onChange={(event) => {
            onChange(field, event.target.value);
          }}
          aria-required={required || undefined}
          {...marks(field)}
        />
      </>,
      className,
    );

  const listField = (
    field: "materialTypeId" | "languageId" | "binding",
    label: string,
    placeholder: string,
    choices: readonly Choice[],
    required = false,
  ) =>
    fieldBox(
      field,
      <>
        <Label htmlFor={controlId(field)}>
          {label}
          {required && <RequiredMark />}
        </Label>
        {/* A select has no read-only state: a change while the form waits
            is ignored. */}
        <NativeSelect
          value={values[field]}
          onChange={(event) => {
            onChange(field, event.target.value);
          }}
          aria-readonly={sending || undefined}
          aria-required={required || undefined}
          {...marks(field)}
        >
          <NativeSelectOption value="">{placeholder}</NativeSelectOption>
          {choices.map((choice) => (
            <NativeSelectOption key={choice.id} value={choice.id}>
              {choice.name}
            </NativeSelectOption>
          ))}
        </NativeSelect>
      </>,
    );

  return (
    // As many columns as fit, each at least 190px wide (brief 015, part 2,
    // step 2).
    <div className="grid grid-cols-[repeat(auto-fill,minmax(190px,1fr))] items-start gap-x-6 gap-y-2.5">
      {textField("title", titleFieldLabels.title, true, "col-span-2")}
      {listField(
        "materialTypeId",
        titleFieldLabels.materialType,
        "Choose a material type",
        materialTypes,
        true,
      )}
      {textField("isbn", titleFieldLabels.isbn)}
      {textField("classMark", titleFieldLabels.classMark)}
      {textField("author", titleFieldLabels.author)}
      {fieldBox(
        "publisher",
        <>
          <Label htmlFor={controlId("publisher")}>
            {titleFieldLabels.publisher}
          </Label>
          <CatalogueBox
            list="publishers"
            value={values.publisher}
            held={heldPublisher}
            readOnly={sending}
            onChange={(name) => {
              onChange("publisher", name);
            }}
            input={marks("publisher")}
          />
        </>,
      )}
      {textField("subject", titleFieldLabels.subject)}
      {listField(
        "languageId",
        titleFieldLabels.language,
        "Not given",
        languages,
      )}
      {listField("binding", titleFieldLabels.binding, "Not given", bindings)}
      {children}
    </div>
  );
}
