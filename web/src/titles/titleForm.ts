import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import {
  firstProblemField,
  requiredMessage,
  type Problems,
} from "@/members/addMemberForm";
import type {
  Binding,
  Language,
  MaterialType,
  NewCopy,
  NewTitle,
} from "./answers";

/**
 * The logic of the add title form (brief 013, part 2, steps 2 to 5) and of
 * the form "Add a copy" (step 10). The forms repeat the basic format checks
 * of part 3, so that they can show every problem at once (brief 005, FE-002,
 * FE-007). The backend keeps every check, and the forms show its answer too.
 */

/** One row of the section "Copies". `key` names the row while rows come and go. */
export interface CopyRow {
  key: number;
  barcode: string;
  shelfMark: string;
}

/** What staff typed, field by field. An empty field is the empty string. */
export interface TitleFormValues {
  title: string;
  materialTypeId: string;
  isbn: string;
  classMark: string;
  author: string;
  publisher: string;
  subject: string;
  languageId: string;
  /** A binding of rule 5, or on the edit form the value that the title holds (brief 014, rule 2). */
  binding: string;
  copies: CopyRow[];
}

type TitleTextField = Exclude<keyof TitleFormValues, "copies">;

/** A field of the form: a field of the title, or the barcode or shelf mark of one copy row. */
export type TitleFormField =
  TitleTextField | `copy-${string}-barcode` | `copy-${string}-shelfMark`;

export const copyField = (
  key: number,
  part: "barcode" | "shelfMark",
): TitleFormField => `copy-${String(key)}-${part}`;

/** The fields of the title, in the order of the form. */
const titleFieldOrder: readonly TitleTextField[] = [
  "title",
  "materialTypeId",
  "isbn",
  "classMark",
  "author",
  "publisher",
  "subject",
  "languageId",
  "binding",
];

/** Every field, in the order of the form: the title's fields, then each copy row. */
export function titleFormOrder(values: TitleFormValues): TitleFormField[] {
  return [
    ...titleFieldOrder,
    ...values.copies.flatMap((row) => [
      copyField(row.key, "barcode"),
      copyField(row.key, "shelfMark"),
    ]),
  ];
}

/** The bindings of rule 5, with the names that staff see. */
export const bindings: readonly { id: Binding; name: string }[] = [
  { id: "paperback", name: "Paperback" },
  { id: "hardcover", name: "Hardcover" },
  { id: "thread-bound", name: "Thread-bound" },
  { id: "spiral", name: "Spiral" },
];

/** The details of part 3 that the form repeats. */
export const titleMessage = "The title must have from 1 to 255 characters.";
export const isbnMessage =
  "The ISBN must have 13 digits, or 10 characters of which the last may be X.";
export const classMarkMessage =
  "The class mark must be three digits, optionally followed by a point and up to 8 digits.";
export const authorMessage = "The author must have at most 255 characters.";
export const publisherMessage =
  "The publisher must have at most 255 characters.";
export const subjectMessage = "The subject must have at most 255 characters.";
export const barcodeMessage = "The barcode must have from 1 to 32 characters.";
export const shelfMarkMessage =
  "The shelf mark must have at most 255 characters.";

export function emptyCopyRow(key: number): CopyRow {
  return { key, barcode: "", shelfMark: "" };
}

/** An empty form with one empty copy row (step 2). */
export function emptyTitleForm(): TitleFormValues {
  return {
    title: "",
    materialTypeId: "",
    isbn: "",
    classMark: "",
    author: "",
    publisher: "",
    subject: "",
    languageId: "",
    binding: "",
    copies: [emptyCopyRow(0)],
  };
}

/** A row whose Barcode and Shelf mark are both empty is ignored (step 5). */
export function isEmptyCopyRow(row: CopyRow): boolean {
  return row.barcode.trim() === "" && row.shelfMark.trim() === "";
}

/**
 * The problems of one copy (rule 6): the barcode is required and has at most
 * 32 characters, and the shelf mark has at most 255. White space around a
 * field is ignored, as in the backend. A character is one UTF-16 code unit,
 * as the backend counts it.
 */
export function copyProblems(
  barcode: string,
  shelfMark: string,
): { barcode?: string; shelfMark?: string } {
  const problems: { barcode?: string; shelfMark?: string } = {};
  const trimmedBarcode = barcode.trim();
  if (trimmedBarcode === "") {
    problems.barcode = requiredMessage;
  } else if (trimmedBarcode.length > 32) {
    problems.barcode = barcodeMessage;
  }
  if (shelfMark.trim().length > 255) {
    problems.shelfMark = shelfMarkMessage;
  }
  return problems;
}

/** Every problem of the add title form at once (part 3, rules 2 to 6). */
export function titleFormProblems(
  values: TitleFormValues,
): Problems<TitleFormField> {
  const problems: Problems<TitleFormField> = {};

  const title = values.title.trim();
  if (title === "") {
    problems.title = requiredMessage;
  } else if (title.length > 255) {
    problems.title = titleMessage;
  }

  if (values.materialTypeId === "") {
    problems.materialTypeId = requiredMessage;
  }

  // Rule 3: spaces and hyphens are removed. The check digit is not tested.
  const isbn = values.isbn.trim().replace(/[ -]/g, "");
  if (isbn !== "" && !/^(?:[0-9]{13}|[0-9]{9}[0-9Xx])$/.test(isbn)) {
    problems.isbn = isbnMessage;
  }

  // Rule 4: the syntax of the New Classification Scheme for Chinese Libraries.
  const classMark = values.classMark.trim();
  if (classMark !== "" && !/^[0-9]{3}(?:\.[0-9]{1,8})?$/.test(classMark)) {
    problems.classMark = classMarkMessage;
  }

  for (const [field, message] of [
    ["author", authorMessage],
    ["publisher", publisherMessage],
    ["subject", subjectMessage],
  ] as const) {
    if (values[field].trim().length > 255) {
      problems[field] = message;
    }
  }

  for (const row of values.copies) {
    if (isEmptyCopyRow(row)) {
      continue;
    }
    const { barcode, shelfMark } = copyProblems(row.barcode, row.shelfMark);
    if (barcode !== undefined) {
      problems[copyField(row.key, "barcode")] = barcode;
    }
    if (shelfMark !== undefined) {
      problems[copyField(row.key, "shelfMark")] = shelfMark;
    }
  }

  return problems;
}

/** The first field, in the order of the form, that has a problem: it takes the keyboard focus. */
export function firstTitleProblem(
  values: TitleFormValues,
  problems: Problems<TitleFormField>,
): TitleFormField | undefined {
  return firstProblemField(titleFormOrder(values), problems);
}

/**
 * The title request, with what staff typed. The backend removes the white
 * space and checks every field. An optional field that is empty is left out.
 */
export function newTitleRequest(values: TitleFormValues): NewTitle {
  const request: NewTitle = {
    title: values.title,
    materialTypeId: values.materialTypeId,
  };
  for (const field of [
    "isbn",
    "classMark",
    "author",
    "publisher",
    "subject",
    "languageId",
  ] as const) {
    if (values[field].trim() !== "") {
      request[field] = values[field];
    }
  }
  if (values.binding !== "") {
    // The contract lists only the four bindings of rule 5. On the edit form,
    // the binding may also be a value that the title already holds, which
    // updateTitle accepts (brief 014, rule 2), so the value is sent as it is.
    request.binding = values.binding as Binding;
  }
  return request;
}

/** The copy request of one row or of the form "Add a copy". An empty shelf mark is left out. */
export function newCopyRequest(barcode: string, shelfMark: string): NewCopy {
  return shelfMark.trim() === "" ? { barcode } : { barcode, shelfMark };
}

/** The copies to send, in the order of the rows, without the empty rows (step 5). */
export function copiesToSend(values: TitleFormValues): NewCopy[] {
  return values.copies
    .filter((row) => !isEmptyCopyRow(row))
    .map((row) => newCopyRequest(row.barcode, row.shelfMark));
}

/** The field of the title that each public code of an invalid field names (part 3). */
const fieldOfCode: Readonly<Record<string, TitleTextField>> = {
  "titles.invalid_title": "title",
  "titles.invalid_material_type": "materialTypeId",
  "titles.invalid_isbn": "isbn",
  "titles.invalid_class_mark": "classMark",
  "titles.invalid_author": "author",
  "titles.invalid_publisher": "publisher",
  "titles.invalid_subject": "subject",
  "titles.invalid_language": "languageId",
  "titles.invalid_binding": "binding",
};

/**
 * The field that a refused title names, which then gets the keyboard focus
 * (brief 003, part 2, step 5), or `undefined`, and then the failure panel
 * takes the focus.
 */
export function titleFieldOfFailure(
  failure: Failure,
): TitleTextField | undefined {
  if (
    failure.kind !== "problem" ||
    failure.status !== 400 ||
    failure.code === undefined ||
    !Object.hasOwn(fieldOfCode, failure.code)
  ) {
    return undefined;
  }
  return fieldOfCode[failure.code];
}

/** The field of the form "Add a copy" that a refused copy names, or `undefined`. */
export function copyFieldOfFailure(
  failure: Failure,
): "barcode" | "shelfMark" | undefined {
  if (failure.kind !== "problem" || failure.code === undefined) {
    return undefined;
  }
  switch (failure.code) {
    case "titles.invalid_barcode":
    case "titles.barcode_in_use":
      return "barcode";
    case "titles.invalid_shelf_mark":
      return "shelfMark";
    default:
      return undefined;
  }
}

/** What the add title page shows for its two lists (step 4). */
export type TitleListsState =
  | { kind: "failed"; failure: Failure }
  | { kind: "empty" }
  | { kind: "ready"; materialTypes: MaterialType[]; languages: Language[] };

export const noMaterialTypesMessage =
  "No material types are set up in Koha. Ask the maintainer.";

/**
 * A failure of either list comes first, the material types' before the
 * languages'. Then no material types. Language is optional, so an empty
 * list of languages leaves the form usable.
 */
export function titleListsState(
  materialTypes: Outcome<MaterialType[]>,
  languages: Outcome<Language[]>,
): TitleListsState {
  if (!materialTypes.ok) {
    return { kind: "failed", failure: materialTypes.failure };
  }
  if (!languages.ok) {
    return { kind: "failed", failure: languages.failure };
  }
  if (materialTypes.data.length === 0) {
    return { kind: "empty" };
  }
  return {
    kind: "ready",
    materialTypes: materialTypes.data,
    languages: languages.data,
  };
}
