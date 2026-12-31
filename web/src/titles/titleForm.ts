import type { Failure } from "@/api/failure";
import type { ListValue } from "@/catalogueLists/answers";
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
  /** The chosen entry of the source list, or `null` (brief 026, part 2, step 7, and brief 032, part 2, step 4). */
  source: ListValue | null;
  /** What staff typed as the copy's price, or the empty string (brief 031, part 2, step 1). */
  price: string;
  status: CopyRowStatus;
}

export type CopyRowStatus =
  | { kind: "not-sent" }
  | { kind: "saved" }
  | { kind: "refused"; reason: string };

/**
 * What staff typed and chose, field by field. An empty text field is the
 * empty string. A list's value is the chosen value, which on the edit form
 * may be the value that the title holds although it is not in the list
 * (brief 032, part 2, step 7).
 */
export interface TitleFormValues {
  title: string;
  materialTypeId: string;
  isbn: string;
  /** Whether "This book has no ISBN" is ticked (brief 032, part 2, step 2). */
  noIsbn: boolean;
  /** The ISSN, which "This book has no ISBN" does not affect (brief 048, part 2, step 1). */
  issn: string;
  classMark: string;
  author: string;
  /** Whether "This title has no author" is ticked (brief 032, part 2, step 9). */
  noAuthor: boolean;
  publisher: ListValue | null;
  series: ListValue | null;
  subject: string;
  /** The codes of the chosen languages, in the order chosen (brief 032, part 2, step 3). */
  languageIds: string[];
  /** The chosen tags, in the order chosen (brief 032, part 2, step 5). */
  tags: ListValue[];
  /** A binding of rule 5, or on the edit form the value that the title holds (brief 014, rule 2). */
  binding: string;
  copies: CopyRow[];
}

export type TitleField = Exclude<keyof TitleFormValues, "copies">;

/** A field of the form: a field of the title, or the barcode, shelf mark, source, or price of one copy row. */
export type TitleFormField =
  | TitleField
  | `copy-${string}-barcode`
  | `copy-${string}-shelfMark`
  | `copy-${string}-source`
  | `copy-${string}-price`;

/** The fields of one copy row. */
export type CopyRowPart = "barcode" | "shelfMark" | "source" | "price";

export const copyField = (key: number, part: CopyRowPart): TitleFormField =>
  `copy-${String(key)}-${part}`;

/** The fields of the title, in the order of the form (brief 032, part 2, step 1). */
export const titleFieldOrder: readonly TitleField[] = [
  "title",
  "materialTypeId",
  "isbn",
  "noIsbn",
  "issn",
  "classMark",
  "author",
  "noAuthor",
  "publisher",
  "series",
  "subject",
  "languageIds",
  "tags",
  "binding",
];

/**
 * Each field of the title as a value that `changedFields` can compare: a
 * list's value by its id, and the languages and the tags by their ids in
 * order (FE-007).
 */
export function comparableTitleValues(
  values: TitleFormValues,
): Record<TitleField, string | boolean> {
  const ids = (list: readonly (string | ListValue)[]) =>
    JSON.stringify(
      list.map((entry) => (typeof entry === "string" ? entry : entry.id)),
    );
  return {
    title: values.title,
    materialTypeId: values.materialTypeId,
    isbn: values.isbn,
    noIsbn: values.noIsbn,
    issn: values.issn,
    classMark: values.classMark,
    author: values.author,
    noAuthor: values.noAuthor,
    publisher: values.publisher?.id ?? "",
    series: values.series?.id ?? "",
    subject: values.subject,
    languageIds: ids(values.languageIds),
    tags: ids(values.tags),
    binding: values.binding,
  };
}

/**
 * The bindings of rule 5, with the names that staff see. "Softcover" keeps the
 * id `paperback`, because that is the API value that Koha stores on existing
 * titles.
 */
export const bindings: readonly { id: Binding; name: string }[] = [
  { id: "paperback", name: "Softcover" },
  { id: "hardcover", name: "Hardcover" },
  { id: "thread-bound", name: "Thread-bound" },
  { id: "spiral", name: "Spiral" },
];

/** The details of part 3 that the form repeats. */
export const titleMessage = "The title must have from 1 to 255 characters.";
export const isbnRequiredMessage =
  'Type the ISBN, or tick "This book has no ISBN".';
export const isbnMessage =
  "The ISBN must have 13 digits, or 10 characters of which the last may be X.";
export const notABookIsbnMessage =
  "This is not a book's ISBN. An ISBN of 13 digits starts with 978 or 979, but not with 9790.";
export const invalidIsbnMessage =
  "The ISBN is not valid. Check each digit against the book.";
export const issnMessage =
  "Type the ISSN as 8 digits, such as 0376-4583. The last may be X.";
export const invalidIssnMessage =
  "The ISSN is not valid. Check each digit against the magazine.";
export const classMarkMessage =
  "The class mark must be three digits, optionally followed by a point and up to 8 digits.";
export const authorRequiredMessage =
  'Type the author, or tick "This title has no author".';
export const authorMessage = "The author must have at most 255 characters.";
export const subjectMessage = "The subject must have at most 255 characters.";
export const barcodeMessage = "The barcode must have from 1 to 32 characters.";
export const shelfMarkMessage =
  "The shelf mark must have at most 255 characters.";
export const priceMessage =
  "Type a price from 0.01 to 999999.99, with at most two decimals.";

/** A new copy row. It starts with `source`, the source of the row above it (brief 026, part 2, step 7). */
export function emptyCopyRow(
  key: number,
  source: ListValue | null = null,
): CopyRow {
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
    noIsbn: false,
    issn: "",
    classMark: "",
    author: "",
    noAuthor: false,
    publisher: null,
    series: null,
    subject: "",
    languageIds: [],
    tags: [],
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

/**
 * The message of an ISBN without spaces and hyphens, or `undefined` when it
 * is valid (rule 3 and the table of messages below the errors of part 3).
 */
function isbnProblem(isbn: string): string | undefined {
  if (!/^(?:[0-9]{13}|[0-9]{9}[0-9Xx])$/.test(isbn)) {
    return isbnMessage;
  }
  // 9790 belongs to printed music.
  if (isbn.length === 13 && !/^97(?:8|9(?!0))/.test(isbn)) {
    return notABookIsbnMessage;
  }
  const checkDigitIsCorrect =
    isbn.length === 13 ? hasEan13CheckDigit(isbn) : hasModulo11CheckDigit(isbn);
  // Both placeholders have a correct check digit.
  const isPlaceholder = isbn === "0000000000" || isbn === "9780000000002";
  return checkDigitIsCorrect && !isPlaceholder ? undefined : invalidIsbnMessage;
}

/** The message of an ISSN without spaces and hyphens, or `undefined` when it is valid (brief 048, rule 1). */
function issnProblem(issn: string): string | undefined {
  if (!/^[0-9]{7}[0-9Xx]$/.test(issn)) {
    return issnMessage;
  }
  // The placeholder has a correct check digit.
  return hasModulo11CheckDigit(issn) && issn !== "00000000"
    ? undefined
    : invalidIssnMessage;
}

/** Whether a 13-digit ISBN's check digit is correct: the digits, multiplied by 1, 3, 1, 3, and so on, add up to a multiple of 10. */
function hasEan13CheckDigit(digits: string): boolean {
  const sum = Array.from(digits).reduce(
    (total, digit, index) => total + Number(digit) * (index % 2 === 0 ? 1 : 3),
    0,
  );
  return sum % 10 === 0;
}

/**
 * Whether the check digit of a 10-character ISBN or of an ISSN is correct: the
 * characters, multiplied by 10 (ISBN) or 8 (ISSN) and so on down to 1, add up
 * to a multiple of 11. An X counts as 10.
 */
function hasModulo11CheckDigit(text: string): boolean {
  const sum = Array.from(text).reduce(
    (total, character, index) =>
      total +
      (/[Xx]/.test(character) ? 10 : Number(character)) * (text.length - index),
    0,
  );
  return sum % 11 === 0;
}

/**
 * Every problem of the title form at once (part 3, rules 2 to 6, and brief
 * 032, part 3, rules 1, 2, and 7). The edit form passes `saved`, the values that the
 * title holds: an ISBN or an ISSN that equals its saved value, apart from
 * white space around it, is not checked, so that a title from the data
 * migration can be saved (brief 014, rule 2).
 */
export function titleFormProblems(
  values: TitleFormValues,
  saved?: Pick<TitleFormValues, "isbn" | "issn">,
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

  // Rule 3: spaces and hyphens are removed. The ISBN is required unless the
  // book has none (brief 032, step 2).
  const isbn = values.isbn.trim();
  if (!values.noIsbn) {
    const compactIsbn = isbn.replace(/[ -]/g, "");
    if (compactIsbn === "") {
      problems.isbn = isbnRequiredMessage;
    } else if (isbn !== saved?.isbn.trim()) {
      const problem = isbnProblem(compactIsbn);
      if (problem !== undefined) {
        problems.isbn = problem;
      }
    }
  }

  // Brief 048, rule 1: the ISSN is optional, so a field that is empty after
  // trimming is valid. Otherwise spaces and hyphens are removed, as in the
  // backend, so a lone hyphen is refused.
  const issn = values.issn.trim();
  if (issn !== "" && issn !== saved?.issn.trim()) {
    const problem = issnProblem(issn.replace(/[ -]/g, ""));
    if (problem !== undefined) {
      problems.issn = problem;
    }
  }

  // Rule 4: the syntax of the New Classification Scheme for Chinese Libraries.
  const classMark = values.classMark.trim();
  if (classMark !== "" && !/^[0-9]{3}(?:\.[0-9]{1,8})?$/.test(classMark)) {
    problems.classMark = classMarkMessage;
  }

  // The author is required unless the title has none (brief 032, step 9).
  if (!values.noAuthor) {
    const author = values.author.trim();
    if (author === "") {
      problems.author = authorRequiredMessage;
    } else if (author.length > 255) {
      problems.author = authorMessage;
    }
  }

  if (values.subject.trim().length > 255) {
    problems.subject = subjectMessage;
  }

  // At least one language is required (brief 032, step 3). Which languages,
  // publisher, series, and tags are allowed, the backend checks (brief 032,
  // part 3, rules 2 and 3).
  if (values.languageIds.length === 0) {
    problems.languageIds = requiredMessage;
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
 * The title request, with what staff typed and chose. The backend removes
 * the white space and checks every field. An optional field that is empty
 * is left out. A list's value is sent by its id, which for a value that is
 * not in the list is the value itself, so that saving keeps it (brief 032,
 * part 2, step 7). With "This book has no ISBN" ticked, no ISBN is sent, and
 * with "This title has no author" ticked, no author.
 */
export function newTitleRequest(values: TitleFormValues): NewTitle {
  const request: NewTitle = {
    title: values.title,
    materialTypeId: values.materialTypeId,
    noIsbn: values.noIsbn,
    noAuthor: values.noAuthor,
    languageIds: values.languageIds,
    tagIds: values.tags.map((tag) => tag.id),
  };
  if (!values.noIsbn && values.isbn.trim() !== "") {
    request.isbn = values.isbn;
  }
  if (!values.noAuthor) {
    request.author = values.author;
  }
  for (const field of ["issn", "classMark", "subject"] as const) {
    if (values[field].trim() !== "") {
      request[field] = values[field];
    }
  }
  if (values.publisher !== null) {
    request.publisherId = values.publisher.id;
  }
  if (values.series !== null) {
    request.seriesId = values.series.id;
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
  source: ListValue | null,
  price: string,
): NewCopy {
  const request: NewCopy = { barcode };
  if (shelfMark.trim() !== "") {
    request.shelfMark = shelfMark;
  }
  if (source !== null) {
    request.sourceId = source.id;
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

/** The field of the title that each public code of an invalid field names (part 3, and brief 032, part 3). */
const fieldOfCode: Readonly<Record<string, TitleField>> = {
  "titles.invalid_title": "title",
  "titles.invalid_material_type": "materialTypeId",
  "titles.isbn_required": "isbn",
  "titles.invalid_isbn": "isbn",
  "titles.invalid_issn": "issn",
  "titles.invalid_class_mark": "classMark",
  "titles.author_required": "author",
  "titles.invalid_author": "author",
  "titles.invalid_publisher": "publisher",
  "titles.invalid_series": "series",
  "titles.invalid_subject": "subject",
  "titles.invalid_language": "languageIds",
  "titles.invalid_tag": "tags",
  "titles.invalid_binding": "binding",
};

/**
 * The field that a refused title names, which then gets the keyboard focus
 * (brief 003, part 2, step 5), or `undefined`, and then the failure panel
 * takes the focus.
 */
export function titleFieldOfFailure(failure: Failure): TitleField | undefined {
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
  "No material types are set up. Tell the maintainer.";

/**
 * A failure of either list comes first, the material types' before the
 * languages'. Then no material types. An empty list of languages still shows
 * the form, and the Languages box says that none are set up.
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
