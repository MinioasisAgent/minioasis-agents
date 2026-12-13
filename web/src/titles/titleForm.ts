import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { Problems } from "@/lib/saveButton";
import { requiredMessage } from "@/patrons/addPatronForm";
import { scaledValue } from "@/patronTypes/patronTypes";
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
 * of part 3, so that they can show each problem as staff type (FE-002,
 * FE-007). The backend keeps every check, and the forms show its answer too.
 */

/**
 * One row of the section "Copies". `key` names the row while rows come and
 * go. `status` is what the last save left on the row (brief 019, part 2,
 * steps 7 and 8): nothing yet, saved, or refused with the reason that its
 * Status shows.
 */
export interface CopyRow {
  key: number;
  barcode: string;
  shelfMark: string;
  /** The name of an entry of the source list, or the empty string (brief 026, part 2, step 7). */
  source: string;
  /** What staff typed as the copy's price, or the empty string (brief 031, part 2, step 1). */
  price: string;
  status: CopyRowStatus;
}

export type CopyRowStatus =
  | { kind: "not-sent" }
  | { kind: "saved" }
  | { kind: "refused"; reason: string };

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

export type TitleTextField = Exclude<keyof TitleFormValues, "copies">;

/** A field of the form: a field of the title, or the barcode, shelf mark, or source of one copy row. */
export type TitleFormField =
  | TitleTextField
  | `copy-${string}-barcode`
  | `copy-${string}-shelfMark`
  | `copy-${string}-source`
  | `copy-${string}-price`;

/** The fields of one copy row. */
export type CopyRowPart = "barcode" | "shelfMark" | "source" | "price";

export const copyField = (key: number, part: CopyRowPart): TitleFormField =>
  `copy-${String(key)}-${part}`;

/** The fields of the title, in the order of the form. */
export const titleFieldOrder: readonly TitleTextField[] = [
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
export const subjectMessage = "The subject must have at most 255 characters.";
export const barcodeMessage = "The barcode must have from 1 to 32 characters.";
export const shelfMarkMessage =
  "The shelf mark must have at most 255 characters.";
export const priceMessage =
  "Type a price from 0.01 to 999999.99, with at most two decimals.";

/** A new copy row. It starts with `source`, the source of the row above it (brief 026, part 2, step 7). */
export function emptyCopyRow(key: number, source = ""): CopyRow {
  return {
    key,
    barcode: "",
    shelfMark: "",
    source,
    price: "",
    status: { kind: "not-sent" },
  };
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

/** The message of a row whose barcode another row holds (brief 019, part 2, step 4). `n` is that row's number. */
export function sameBarcodeMessage(n: number): string {
  return `Copy ${String(n)} has the same barcode.`;
}

/**
 * A row whose Barcode, Shelf mark, and Price are all empty is ignored
 * (step 5), also when it holds a source (brief 026, part 2, step 7). A row
 * with a price is a copy that staff typed, so it needs its barcode.
 */
export function isEmptyCopyRow(row: CopyRow): boolean {
  return (
    row.barcode.trim() === "" &&
    row.shelfMark.trim() === "" &&
    row.price.trim() === ""
  );
}

/** The problems of one copy, by field. */
export type CopyProblems = Partial<
  Record<"barcode" | "shelfMark" | "price", string>
>;

/**
 * The problems of one copy (rule 6): the barcode is required and has at most
 * 32 characters, and the shelf mark has at most 255. White space around a
 * field is ignored, as in the backend. A character is one UTF-16 code unit,
 * as the backend counts it. The price is optional; otherwise it is from 0.01
 * to 999999.99 with at most two decimals (brief 031, part 3, rule 1).
 */
export function copyProblems(
  barcode: string,
  shelfMark: string,
  price: string,
): CopyProblems {
  const problems: CopyProblems = {};
  const trimmedBarcode = barcode.trim();
  if (trimmedBarcode === "") {
    problems.barcode = requiredMessage;
  } else if (trimmedBarcode.length > 32) {
    problems.barcode = barcodeMessage;
  }
  if (shelfMark.trim().length > 255) {
    problems.shelfMark = shelfMarkMessage;
  }
  if (!isValidPrice(price)) {
    problems.price = priceMessage;
  }
  return problems;
}

/**
 * Whether a price that staff typed is empty or from 0.01 to 999999.99 with at
 * most two decimals. The text is read digit by digit, so "0.07" is exact.
 */
function isValidPrice(price: string): boolean {
  const text = price.trim();
  if (text === "") {
    return true;
  }
  const cents = scaledValue(text, 2);
  return cents !== undefined && cents >= 1n && cents <= 99999999n;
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

  // The publisher is chosen from its list, and the backend checks it
  // (brief 026, part 3, rule 5).
  for (const [field, message] of [
    ["author", authorMessage],
    ["subject", subjectMessage],
  ] as const) {
    if (values[field].trim().length > 255) {
      problems[field] = message;
    }
  }

  Object.assign(problems, copyRowProblems(values.copies));
  return problems;
}

/**
 * The problems of the copy rows (brief 019, part 2, step 4). A row that staff
 * have typed in needs a barcode, and two rows may not hold the same barcode:
 * each such row names the first other row that holds it. A saved row is
 * read-only, so it shows no message, but a row not yet saved may not repeat
 * its barcode. White space around a barcode is ignored, as in the backend.
 */
export function copyRowProblems(
  rows: readonly CopyRow[],
): Problems<TitleFormField> {
  const problems: Problems<TitleFormField> = {};
  const numbersOfBarcode = new Map<string, number[]>();
  rows.forEach((row, index) => {
    const barcode = row.barcode.trim();
    if (barcode !== "") {
      numbersOfBarcode.set(barcode, [
        ...(numbersOfBarcode.get(barcode) ?? []),
        index + 1,
      ]);
    }
  });

  rows.forEach((row, index) => {
    if (row.status.kind === "saved" || isEmptyCopyRow(row)) {
      return;
    }
    const { barcode, shelfMark, price } = copyProblems(
      row.barcode,
      row.shelfMark,
      row.price,
    );
    const other = numbersOfBarcode
      .get(row.barcode.trim())
      ?.find((number) => number !== index + 1);
    const barcodeProblem =
      barcode ?? (other === undefined ? undefined : sameBarcodeMessage(other));
    if (barcodeProblem !== undefined) {
      problems[copyField(row.key, "barcode")] = barcodeProblem;
    }
    if (shelfMark !== undefined) {
      problems[copyField(row.key, "shelfMark")] = shelfMark;
    }
    if (price !== undefined) {
      problems[copyField(row.key, "price")] = price;
    }
  });
  return problems;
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
    // On the edit form, the binding may also be a value that the title already
    // holds, which updateTitle accepts (brief 014, rule 2).
    request.binding = values.binding;
  }
  return request;
}

/**
 * The copy request of one row, of the form "Add a copy", or of a copy's edit
 * row. An empty shelf mark, source, and price are left out. `updateCopy`
 * without a source or a price clears it (brief 026, part 3, rule 5, and
 * brief 031, part 3, rule 1).
 */
export function newCopyRequest(
  barcode: string,
  shelfMark: string,
  source: string,
  price: string,
): NewCopy {
  const request: NewCopy = { barcode };
  if (shelfMark.trim() !== "") {
    request.shelfMark = shelfMark;
  }
  if (source !== "") {
    request.source = source;
  }
  if (price.trim() !== "") {
    request.price = Number(price.trim());
  }
  return request;
}

/**
 * The rows that a save sends, in the order of the rows: every row that is
 * not saved and not empty (brief 019, part 2, steps 5 and 7).
 */
export function rowsToSend(rows: readonly CopyRow[]): CopyRow[] {
  return rows.filter(
    (row) => row.status.kind !== "saved" && !isEmptyCopyRow(row),
  );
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

/** The field of the form "Add a copy", or of a copy's edit row, that a refused copy names, or `undefined`. */
export function copyFieldOfFailure(failure: Failure): CopyRowPart | undefined {
  if (failure.kind !== "problem" || failure.code === undefined) {
    return undefined;
  }
  switch (failure.code) {
    case "titles.invalid_barcode":
    case "titles.barcode_in_use":
      return "barcode";
    case "titles.invalid_shelf_mark":
      return "shelfMark";
    case "titles.invalid_source":
      return "source";
    case "titles.invalid_price":
      return "price";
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
