import { expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { requiredMessage } from "@/patrons/addPatronForm";
import {
  barcodeMessage,
  classMarkMessage,
  copyField,
  copyFieldOfFailure,
  copyProblems,
  emptyCopyRow,
  isEmptyCopyRow,
  emptyTitleForm,
  isbnMessage,
  newCopyRequest,
  newTitleRequest,
  priceMessage,
  authorMessage,
  subjectMessage,
  rowsToSend,
  sameBarcodeMessage,
  shelfMarkMessage,
  titleFieldOfFailure,
  titleFormProblems,
  titleListsState,
  titleMessage,
  type CopyRow,
  type TitleFormValues,
} from "./titleForm";

/** The form checks of brief 013, part 2, step 5, with the rules of part 3. */

const valid: TitleFormValues = {
  ...emptyTitleForm(),
  title: "光之書",
  materialTypeId: "BK",
};

test("an empty form needs a title and a material type, and its empty copy row is ignored", () => {
  expect(titleFormProblems(emptyTitleForm())).toEqual({
    title: requiredMessage,
    materialTypeId: requiredMessage,
  });
  expect(titleFormProblems({ ...valid, title: "   " })).toEqual({
    title: requiredMessage,
  });
  expect(titleFormProblems(valid)).toEqual({});
});

test("a title longer than 255 characters after trimming is refused", () => {
  expect(
    titleFormProblems({ ...valid, title: ` ${"a".repeat(255)} ` }),
  ).toEqual({});
  expect(titleFormProblems({ ...valid, title: "a".repeat(256) })).toEqual({
    title: titleMessage,
  });
});

test.each([
  "9789570812345",
  "978-957-08-1234-5",
  " 957 08 1234 x ",
  "957081234X",
  "0306406152",
])("the ISBN %s is accepted (rule 3)", (isbn) => {
  expect(titleFormProblems({ ...valid, isbn })).toEqual({});
});

test.each([
  "978957081234",
  "97895708123456",
  "95708123Y4",
  "X570812345",
  "978957081234５",
])("the ISBN %s is refused (rule 3)", (isbn) => {
  expect(titleFormProblems({ ...valid, isbn })).toEqual({ isbn: isbnMessage });
});

test("a class mark is three digits, optionally followed by a point and 1 to 8 digits (rule 4)", () => {
  for (const classMark of ["857", "851.486", " 851.12345678 "]) {
    expect(titleFormProblems({ ...valid, classMark })).toEqual({});
  }
  for (const classMark of ["85", "8571", "851.", "851.123456789", "A51"]) {
    expect(titleFormProblems({ ...valid, classMark })).toEqual({
      classMark: classMarkMessage,
    });
  }
});

test("author and subject have at most 255 characters, and the form leaves the publisher, which staff choose from its list, to the backend (brief 026, part 3, rule 5)", () => {
  expect(
    titleFormProblems({
      ...valid,
      author: "a".repeat(256),
      subject: "s".repeat(256),
      publisher: "p".repeat(256),
    }),
  ).toEqual({ author: authorMessage, subject: subjectMessage });
});

test("a copy row needs a barcode once it holds any text, and an empty row is ignored (step 5, rule 6)", () => {
  const values: TitleFormValues = {
    ...valid,
    copies: [
      copyRow(0, "", " "),
      copyRow(1, "", "851.486"),
      copyRow(2, "B".repeat(33), "s".repeat(256)),
      copyRow(3, " B4 ", ""),
    ],
  };

  expect(titleFormProblems(values)).toEqual({
    [copyField(1, "barcode")]: requiredMessage,
    [copyField(2, "barcode")]: barcodeMessage,
    [copyField(2, "shelfMark")]: shelfMarkMessage,
  });
  expect(rowsToSend(values.copies).map((row) => row.key)).toEqual([1, 2, 3]);
});

function copyRow(
  key: number,
  barcode: string,
  shelfMark = "",
  status: CopyRow["status"] = { kind: "not-sent" },
): CopyRow {
  return { ...emptyCopyRow(key), barcode, shelfMark, status };
}

test("two rows may not hold the same barcode: each names the first other row that holds it (brief 019, step 4)", () => {
  const values: TitleFormValues = {
    ...valid,
    copies: [
      copyRow(10, "B1"),
      copyRow(11, "B2"),
      copyRow(12, " B1 "),
      copyRow(13, ""),
      copyRow(14, "B1", "851.486"),
      copyRow(15, "b2"),
    ],
  };

  // The letter case is left to Koha, so "b2" is not the same as "B2".
  expect(titleFormProblems(values)).toEqual({
    [copyField(10, "barcode")]: sameBarcodeMessage(3),
    [copyField(12, "barcode")]: sameBarcodeMessage(1),
    [copyField(14, "barcode")]: sameBarcodeMessage(1),
  });
  expect(sameBarcodeMessage(3)).toBe("Copy 3 has the same barcode.");
});

test("a saved row shows no message, but a row not yet saved may not repeat its barcode (brief 019, steps 4 and 7)", () => {
  const values: TitleFormValues = {
    ...valid,
    copies: [
      copyRow(0, "B1", "", { kind: "saved" }),
      copyRow(1, "B1"),
      copyRow(2, "B2", "", {
        kind: "refused",
        reason: "Barcode already in use.",
      }),
    ],
  };

  expect(titleFormProblems(values)).toEqual({
    [copyField(1, "barcode")]: sameBarcodeMessage(1),
  });
  // Save remaining copies sends only the rows not saved (step 7).
  expect(rowsToSend(values.copies).map((row) => row.key)).toEqual([1, 2]);
});

test("a too long barcode shows its own message before a repeated one", () => {
  const long = "B".repeat(33);
  const values: TitleFormValues = {
    ...valid,
    copies: [copyRow(0, long), copyRow(1, long)],
  };

  expect(titleFormProblems(values)).toEqual({
    [copyField(0, "barcode")]: barcodeMessage,
    [copyField(1, "barcode")]: barcodeMessage,
  });
});

test("the copy form of the title's page checks the same rules", () => {
  expect(copyProblems("  ", "", "")).toEqual({ barcode: requiredMessage });
  expect(copyProblems("B1", "", "")).toEqual({});
  expect(newCopyRequest("B1", " ", "", "")).toEqual({ barcode: "B1" });
  expect(newCopyRequest("B1", "851.486", "", "")).toEqual({
    barcode: "B1",
    shelfMark: "851.486",
  });
});

test("a copy request carries the chosen source, and leaves it out when none is chosen (brief 026, part 2, steps 7 and 8)", () => {
  expect(newCopyRequest("B1", "", "Popular Bookshop", "")).toEqual({
    barcode: "B1",
    source: "Popular Bookshop",
  });
  expect(newCopyRequest("B1", "851.486", "", "")).not.toHaveProperty("source");
});

test("a row that holds only a source is ignored, and is neither checked nor sent (brief 026, part 2, step 7)", () => {
  const onlySource = { ...copyRow(0, "", ""), source: "Popular Bookshop" };
  expect(isEmptyCopyRow(onlySource)).toBe(true);
  expect(titleFormProblems({ ...valid, copies: [onlySource] })).toEqual({});
  expect(rowsToSend([onlySource])).toEqual([]);
});

test("the request leaves out the optional fields that are empty", () => {
  expect(newTitleRequest({ ...valid, author: " ", binding: "" })).toEqual({
    title: "光之書",
    materialTypeId: "BK",
  });
  expect(
    newTitleRequest({
      ...valid,
      isbn: "978-957-08-1234-5",
      classMark: "851.486",
      author: "羅智成",
      publisher: "聯經",
      subject: "現代詩",
      languageId: "chi",
      binding: "thread-bound",
    }),
  ).toEqual({
    title: "光之書",
    materialTypeId: "BK",
    isbn: "978-957-08-1234-5",
    classMark: "851.486",
    author: "羅智成",
    publisher: "聯經",
    subject: "現代詩",
    languageId: "chi",
    binding: "thread-bound",
  });
});

const problem = (status: number, code: string): Failure => ({
  kind: "problem",
  status,
  title: "Title",
  code,
});

test("a refused field takes the focus, and other failures leave it to the panel (brief 003, part 2, step 5)", () => {
  expect(titleFieldOfFailure(problem(400, "titles.invalid_isbn"))).toBe("isbn");
  expect(titleFieldOfFailure(problem(400, "titles.invalid_language"))).toBe(
    "languageId",
  );
  expect(titleFieldOfFailure(problem(400, "titles.invalid_request"))).toBe(
    undefined,
  );
  expect(titleFieldOfFailure(noAnswer)).toBe(undefined);
  expect(copyFieldOfFailure(problem(409, "titles.barcode_in_use"))).toBe(
    "barcode",
  );
  expect(copyFieldOfFailure(problem(400, "titles.invalid_shelf_mark"))).toBe(
    "shelfMark",
  );
  expect(copyFieldOfFailure(problem(400, "titles.invalid_source"))).toBe(
    "source",
  );
  expect(titleFieldOfFailure(problem(400, "titles.invalid_publisher"))).toBe(
    "publisher",
  );
});

test("the lists: a failure comes first, then no material types; no languages is fine (step 4)", () => {
  const bk = { id: "BK", name: "Book" };
  const chi = { id: "chi", name: "Chinese" };

  expect(
    titleListsState({ ok: true, data: [bk] }, { ok: false, failure: noAnswer }),
  ).toEqual({ kind: "failed", failure: noAnswer });
  expect(
    titleListsState({ ok: true, data: [] }, { ok: true, data: [chi] }),
  ).toEqual({ kind: "empty" });
  expect(
    titleListsState({ ok: false, failure: noAnswer }, { ok: true, data: [] }),
  ).toEqual({ kind: "failed", failure: noAnswer });
  expect(
    titleListsState({ ok: true, data: [bk] }, { ok: true, data: [] }),
  ).toEqual({ kind: "ready", materialTypes: [bk], languages: [] });
});

test("a price is optional, and otherwise from 0.01 to 999999.99 with at most two decimals (brief 031, part 2, step 1, and part 3, rule 1)", () => {
  for (const price of ["", "  ", "45.90", "45.9", "45", "0.01", "999999.99"]) {
    expect(copyProblems("B1", "", price)).toEqual({});
  }
  for (const price of [
    "0",
    "0.00",
    "0.001",
    "45.901",
    "1000000",
    "-1",
    "45,90",
    "RM 45",
    "abc",
  ]) {
    expect(copyProblems("B1", "", price)).toEqual({ price: priceMessage });
  }
  expect(priceMessage).toBe(
    "Type a price from 0.01 to 999999.99, with at most two decimals.",
  );
});

test("a copy request carries the price as a number, and leaves it out when Price is empty, so that updateCopy clears it (brief 031, part 3, rule 1)", () => {
  expect(newCopyRequest("B1", "", "", "45.90")).toEqual({
    barcode: "B1",
    price: 45.9,
  });
  expect(newCopyRequest("B1", "", "", "0.07")).toEqual({
    barcode: "B1",
    price: 0.07,
  });
  expect(newCopyRequest("B1", "", "", " ")).not.toHaveProperty("price");
});

test("a copy row with only a price needs its barcode, and a wrong price in a row is marked on that row (brief 031, part 2, step 1)", () => {
  const values: TitleFormValues = {
    ...emptyTitleForm(),
    title: "光之書",
    materialTypeId: "BK",
    copies: [
      { ...emptyCopyRow(0), price: "45.90" },
      { ...emptyCopyRow(1), barcode: "B2", price: "0" },
    ],
  };

  expect(isEmptyCopyRow({ ...emptyCopyRow(0), price: "45.90" })).toBe(false);
  expect(titleFormProblems(values)).toEqual({
    [copyField(0, "barcode")]: requiredMessage,
    [copyField(1, "price")]: priceMessage,
  });
});

test("the backend's refusal of a price names the Price field", () => {
  expect(
    copyFieldOfFailure({
      kind: "problem",
      status: 400,
      title: "Invalid price",
      code: "titles.invalid_price",
    }),
  ).toBe("price");
});
