import { useEffect, type ReactNode, type RefObject } from "react";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import type { ListValue } from "@/catalogueLists/answers";
import { CatalogueBox, CatalogueMultiBox } from "@/catalogueLists/CatalogueBox";
import { RequiredMark } from "@/components/FormParts";
import {
  NativeSelect,
  NativeSelectOption,
} from "@/components/ui/native-select";
import type { Problems } from "@/lib/saveButton";
import type { Choice } from "./editTitle";
import type { TitleField, TitleFormField, TitleFormValues } from "./titleForm";
import { titleFieldLabels } from "./labels";
import { LanguagesBox } from "./LanguagesBox";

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

/** The values that a title holds on the edit form, which its boxes offer again when they are not in the list (brief 032, part 2, step 7). */
export interface HeldListValues {
  publisher: ListValue | null;
  series: ListValue | null;
  tags: readonly ListValue[];
}

/** The texts of the tick boxes beside ISBN and Author (brief 032, part 2, steps 2 and 9). */
const noIsbnLabel = "This book has no ISBN";
const noAuthorLabel = "This title has no author";

/** Changes one field of the title to `value`. */
export type TitleFieldChange = <Field extends TitleField>(
  field: Field,
  value: TitleFormValues[Field],
) => void;

/**
 * The fields of the title, in the order of brief 032, part 2, step 1, with
 * ISSN after ISBN and its tick box (brief 048, part 2, step 1). While
 * the form waits for an answer, every field keeps its normal look: a text
 * field and a box are read-only, and a change of a list or of a tick box
 * is ignored by `onChange` (FE-007). Publisher, Series, and Tags are chosen
 * from their lists (brief 026, part 2, step 5, and brief 032, part 2,
 * steps 4 and 5). `held` holds the title's values on the edit form.
 * `children` follow the fields in the same grid.
 */
export function TitleFields({
  kit,
  values,
  sending,
  materialTypes,
  languages,
  bindings,
  held,
  onChange,
  children,
}: {
  kit: TitleFieldKit;
  values: TitleFormValues;
  sending: boolean;
  materialTypes: readonly Choice[];
  languages: readonly Choice[];
  bindings: readonly Choice[];
  held?: HeldListValues;
  onChange: TitleFieldChange;
  children?: ReactNode;
}) {
  const { controlId, marks, fieldBox } = kit;

  const textField = (
    field: "title" | "issn" | "classMark" | "subject",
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

  /**
   * A text field that is required unless the tick box beside it is ticked.
   * Ticking the box empties the field and disables it (brief 032, part 2,
   * steps 2 and 9).
   */
  const tickBoxField = (
    field: "isbn" | "author",
    label: string,
    tickField: "noIsbn" | "noAuthor",
    tickLabel: string,
  ) => {
    const ticked = values[tickField];
    return fieldBox(
      field,
      <>
        <Label htmlFor={controlId(field)}>
          {label}
          {!ticked && <RequiredMark />}
        </Label>
        <div className="flex flex-wrap items-center gap-x-4 gap-y-1.5">
          <Input
            type="text"
            autoComplete="off"
            className="min-w-0 flex-1 basis-40"
            value={values[field]}
            readOnly={sending}
            disabled={ticked}
            onChange={(event) => {
              onChange(field, event.target.value);
            }}
            aria-required={!ticked || undefined}
            {...marks(field)}
          />
          <label className="-mx-1.5 flex items-center gap-2 rounded-md px-1.5 py-1 text-body whitespace-nowrap has-data-changed:bg-changed">
            {/* A tick box has no read-only state: a change while the form
                waits is ignored. */}
            <input
              type="checkbox"
              className="size-4 accent-primary"
              checked={ticked}
              onChange={(event) => {
                const { checked } = event.target;
                if (checked) {
                  onChange(field, "");
                }
                onChange(tickField, checked);
              }}
              aria-readonly={sending || undefined}
              {...marks(tickField)}
            />
            {tickLabel}
          </label>
        </div>
      </>,
      "col-span-2",
    );
  };

  const listField = (
    field: "materialTypeId" | "binding",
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
      {tickBoxField("isbn", titleFieldLabels.isbn, "noIsbn", noIsbnLabel)}
      {/* The ISBN's tick box does not affect the ISSN (brief 048, part 2, step 1). */}
      {textField("issn", titleFieldLabels.issn)}
      {textField("classMark", titleFieldLabels.classMark)}
      {tickBoxField(
        "author",
        titleFieldLabels.author,
        "noAuthor",
        noAuthorLabel,
      )}
      {fieldBox(
        "publisher",
        <>
          <Label htmlFor={controlId("publisher")}>
            {titleFieldLabels.publisher}
          </Label>
          <CatalogueBox
            list="publishers"
            value={values.publisher}
            held={held?.publisher}
            readOnly={sending}
            onChange={(value) => {
              onChange("publisher", value);
            }}
            input={marks("publisher")}
          />
        </>,
      )}
      {fieldBox(
        "series",
        <>
          <Label htmlFor={controlId("series")}>{titleFieldLabels.series}</Label>
          <CatalogueBox
            list="series"
            value={values.series}
            held={held?.series}
            readOnly={sending}
            onChange={(value) => {
              onChange("series", value);
            }}
            input={marks("series")}
          />
        </>,
      )}
      {textField("subject", titleFieldLabels.subject)}
      {fieldBox(
        "languageIds",
        <>
          <Label htmlFor={controlId("languageIds")}>
            {titleFieldLabels.languages}
            <RequiredMark />
          </Label>
          <LanguagesBox
            choices={languages}
            values={values.languageIds}
            readOnly={sending}
            onChange={(ids) => {
              onChange("languageIds", ids);
            }}
            input={marks("languageIds")}
          />
        </>,
      )}
      {fieldBox(
        "tags",
        <>
          <Label htmlFor={controlId("tags")}>{titleFieldLabels.tags}</Label>
          <CatalogueMultiBox
            list="tags"
            values={values.tags}
            held={held?.tags}
            readOnly={sending}
            onChange={(tags) => {
              onChange("tags", tags);
            }}
            input={marks("tags")}
          />
        </>,
      )}
      {listField("binding", titleFieldLabels.binding, "Not given", bindings)}
      {children}
    </div>
  );
}
