import { expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { changedFields } from "@/lib/saveButton";
import { requiredMessage } from "@/patrons/addPatronForm";
import {
  authorRequiredMessage,
  barcodeMessage,
  classMarkMessage,
  copyField,
  copyFieldOfFailure,
  copyProblems,
  emptyCopyRow,
  isEmptyCopyRow,
  emptyTitleForm,
  isbnRequiredMessage,
  issnMessage,
  comparableTitleValues,
  newCopyRequest,
  newTitleRequest,
  priceMessage,
  authorMessage,
  subjectMessage,
  rowsToSend,
  sameBarcodeMessage,
  shelfMarkMessage,
  titleFieldOfFailure,
  titleFieldOrder,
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
  isbn: "9789570812343",
  author: "羅智成",
  languageIds: ["chi"],
};

const linking = { id: "7", name: "聯經", inList: true };
const poetry = { id: "12", name: "Poetry", inList: true };
const oldTag = { id: "old", name: "old", inList: false };

test("an empty form needs a title, a material type, an ISBN, an author, and a language, and its empty copy row is ignored", () => {
  expect(titleFormProblems(emptyTitleForm())).toEqual({
    title: requiredMessage,
    materialTypeId: requiredMessage,
    isbn: isbnRequiredMessage,
    author: authorRequiredMessage,
    languageIds: requiredMessage,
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
  "9789570812343",
  "978-957-08-1234-3",
  "9791090636071",
  " 0 8044 2957 x ",
  "080442957X",
  "0306406152",
  // A repeated digit can belong to a real book.
  "7777777777",
])("the ISBN %s is accepted (rule 3)", (isbn) => {
  expect(titleFormProblems({ ...valid, isbn })).toEqual({});
});

test.each([
  "978957081234",
  "97895708123436",
  "95708123Y4",
  "X570812345",
  "978957081234５",
])(
  "the ISBN %s does not have the form of an ISBN (rule 3, check 1)",
  (isbn) => {
    expect(titleFormProblems({ ...valid, isbn })).toEqual({
      isbn: "The ISBN must have 13 digits, or 10 characters of which the last may be X.",
    });
  },
);

test.each([
  // The barcode of a magazine.
  "9770376458009",
  // Printed music.
  "979-0-060-11561-5",
  // The first message that applies is shown, although the check digit is wrong too.
  "1234567890123",
])("the ISBN %s is not a book's (rule 3, check 2)", (isbn) => {
  expect(titleFormProblems({ ...valid, isbn })).toEqual({
    isbn: "This is not a book's ISBN. An ISBN of 13 digits starts with 978 or 979, but not with 9790.",
  });
});

test.each([
  // One wrong digit.
  "978-957-08-1234-5",
  "0306406153",
  "0804429570",
  "030640615x",
  // Two neighbouring digits swapped.
  "0306401652",
  // Placeholders whose check digit is correct.
  "0000000000",
  "978-0-00-000000-2",
])("the ISBN %s is not valid (rule 3, checks 3 and 4)", (isbn) => {
  expect(titleFormProblems({ ...valid, isbn })).toEqual({
    isbn: "The ISBN is not valid. Check each digit against the book.",
  });
});

test("the ISBN is required unless the book has none, and then it is not checked at all (brief 032, part 2, step 2)", () => {
  expect(titleFormProblems({ ...valid, isbn: " - " })).toEqual({
    isbn: isbnRequiredMessage,
  });
  expect(isbnRequiredMessage).toBe(
    'Type the ISBN, or tick "This book has no ISBN".',
  );
  expect(titleFormProblems({ ...valid, isbn: "", noIsbn: true })).toEqual({});
  expect(titleFormProblems({ ...valid, isbn: "12", noIsbn: true })).toEqual({});
});

test("the author is required unless the title has none, and then it is not checked at all (brief 032, part 2, step 9)", () => {
  expect(titleFormProblems({ ...valid, author: "  " })).toEqual({
    author: authorRequiredMessage,
  });
  expect(authorRequiredMessage).toBe(
    'Type the author, or tick "This title has no author".',
  );
  expect(titleFormProblems({ ...valid, author: "", noAuthor: true })).toEqual(
    {},
  );
});

test("at least one language is required (brief 032, part 2, step 3)", () => {
  expect(titleFormProblems({ ...valid, languageIds: [] })).toEqual({
    languageIds: "This field is required.",
  });
});

test.each(["", "   ", "0376-4583", "03764583", " 2434 561x ", "1050-124X"])(
  "the ISSN %j is accepted (brief 048, rule 1)",
  (issn) => {
    expect(titleFormProblems({ ...valid, issn })).toEqual({});
  },
);

test.each([
  "0376-458",
  "0376-45831",
  "X376-4583",
  "0376-458Y",
  "0376_4583",
  "-",
])("the ISSN %j is refused (brief 048, rule 1)", (issn) => {
  expect(titleFormProblems({ ...valid, issn })).toEqual({
    issn: issnMessage,
  });
});

test.each([
  // One wrong digit.
  "0376-4584",
  "0376-458x",
  // Two neighbouring digits swapped.
  "0367-4583",
  // A placeholder whose check digit is correct.
  "0000-0000",
])("the ISSN %j is not valid (brief 048, rule 1)", (issn) => {
  expect(titleFormProblems({ ...valid, issn })).toEqual({
    issn: "The ISSN is not valid. Check each digit against the magazine.",
  });
});

test("the ISSN is checked whether or not 'This book has no ISBN' is ticked (brief 048, part 2, steps 1 and 2)", () => {
  expect(issnMessage).toBe(
    "Type the ISSN as 8 digits, such as 0376-4583. The last may be X.",
  );
  expect(
    titleFormProblems({ ...valid, isbn: "", noIsbn: true, issn: "12" }),
  ).toEqual({ issn: issnMessage });
  expect(
    titleFormProblems({ ...valid, isbn: "", noIsbn: true, issn: "0376-4583" }),
  ).toEqual({});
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
      publisher: { id: "p", name: "p".repeat(256), inList: false },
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
  expect(newCopyRequest("B1", " ", null, "")).toEqual({ barcode: "B1" });
  expect(newCopyRequest("B1", "851.486", null, "")).toEqual({
    barcode: "B1",
    shelfMark: "851.486",
  });
});

test("a copy request carries the id of the chosen source, also of one that is not in the list, and leaves it out when none is chosen (brief 032, part 2, step 7)", () => {
  expect(
    newCopyRequest(
      "B1",
      "",
      { id: "4", name: "Popular Bookshop", inList: true },
      "",
    ),
  ).toEqual({ barcode: "B1", sourceId: "4" });
  expect(
    newCopyRequest("B1", "", { id: "Gift", name: "Gift", inList: false }, ""),
  ).toEqual({ barcode: "B1", sourceId: "Gift" });
  expect(newCopyRequest("B1", "851.486", null, "")).not.toHaveProperty(
    "sourceId",
  );
});

test("a row that holds only a source is ignored, and is neither checked nor sent (brief 026, part 2, step 7)", () => {
  const onlySource = {
    ...copyRow(0, "", ""),
    source: { id: "4", name: "Popular Bookshop", inList: true },
  };
  expect(isEmptyCopyRow(onlySource)).toBe(true);
  expect(titleFormProblems({ ...valid, copies: [onlySource] })).toEqual({});
  expect(rowsToSend([onlySource])).toEqual([]);
});

test("the request leaves out the optional fields that are empty", () => {
  expect(
    newTitleRequest({ ...valid, issn: " ", subject: " ", binding: "" }),
  ).toEqual({
    title: "光之書",
    materialTypeId: "BK",
    isbn: "9789570812343",
    noIsbn: false,
    noAuthor: false,
    author: "羅智成",
    languageIds: ["chi"],
    tagIds: [],
  });
  expect(
    newTitleRequest({
      ...valid,
      isbn: "978-957-08-1234-3",
      issn: "0376 4583",
      classMark: "851.486",
      author: "羅智成",
      publisher: linking,
      series: { id: "9", name: "Poets", inList: true },
      subject: "現代詩",
      languageIds: ["chi", "eng"],
      tags: [poetry, oldTag],
      binding: "thread-bound",
    }),
  ).toEqual({
    title: "光之書",
    materialTypeId: "BK",
    isbn: "978-957-08-1234-3",
    noIsbn: false,
    issn: "0376 4583",
    classMark: "851.486",
    noAuthor: false,
    author: "羅智成",
    publisherId: "7",
    seriesId: "9",
    subject: "現代詩",
    languageIds: ["chi", "eng"],
    tagIds: ["12", "old"],
    binding: "thread-bound",
  });
});

test("with no ISBN ticked, the request sends noIsbn and no ISBN (brief 032, part 2, step 2)", () => {
  const request = newTitleRequest({ ...valid, isbn: "", noIsbn: true });
  expect(request.noIsbn).toBe(true);
  expect(request).not.toHaveProperty("isbn");
});

test("with no author ticked, the request sends noAuthor and no author (brief 032, part 2, step 9)", () => {
  const request = newTitleRequest({ ...valid, author: "", noAuthor: true });
  expect(request.noAuthor).toBe(true);
  expect(request).not.toHaveProperty("author");
});

test("with no ISBN ticked, the request still sends the ISSN (brief 048, part 2, step 1)", () => {
  expect(
    newTitleRequest({ ...valid, isbn: "", noIsbn: true, issn: "0376-4583" }),
  ).toMatchObject({ noIsbn: true, issn: "0376-4583" });
});

test("a value of a list keeps its id, so that a value that is not in the list is sent back as it is (brief 032, part 2, step 7)", () => {
  const request = newTitleRequest({
    ...valid,
    publisher: { id: "Old Press", name: "Old Press", inList: false },
  });
  expect(request.publisherId).toBe("Old Press");
  expect(request).not.toHaveProperty("seriesId");
});

test("a field of a list counts as changed by its ids, so that an edit that chooses the same values again changes nothing (FE-007)", () => {
  const values = { ...valid, publisher: linking, tags: [poetry, oldTag] };
  const same = comparableTitleValues({
    ...values,
    publisher: { ...linking },
    tags: [{ ...poetry }, { ...oldTag }],
  });
  expect(same).toEqual(comparableTitleValues(values));
  expect(
    comparableTitleValues({ ...values, tags: [oldTag, poetry] }).tags,
  ).not.toBe(comparableTitleValues(values).tags);
});

test("ticking 'This title has no author' counts as a change (FE-007)", () => {
  expect(
    changedFields(
      titleFieldOrder,
      comparableTitleValues({ ...valid, noAuthor: true }),
      comparableTitleValues(valid),
    ),
  ).toEqual(new Set(["noAuthor"]));
});

const problem = (status: number, code: string): Failure => ({
  kind: "problem",
  status,
  title: "Title",
  code,
});

test("a refused field takes the focus, and other failures leave it to the panel (brief 003, part 2, step 5)", () => {
  expect(titleFieldOfFailure(problem(400, "titles.invalid_isbn"))).toBe("isbn");
  expect(titleFieldOfFailure(problem(400, "titles.invalid_issn"))).toBe("issn");
  expect(titleFieldOfFailure(problem(400, "titles.invalid_language"))).toBe(
    "languageIds",
  );
  expect(titleFieldOfFailure(problem(400, "titles.isbn_required"))).toBe(
    "isbn",
  );
  expect(titleFieldOfFailure(problem(400, "titles.author_required"))).toBe(
    "author",
  );
  expect(titleFieldOfFailure(problem(400, "titles.invalid_series"))).toBe(
    "series",
  );
  expect(titleFieldOfFailure(problem(400, "titles.invalid_tag"))).toBe("tags");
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

test("the lists: a failure comes first, then no material types; an empty list of languages still shows the form (step 4)", () => {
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
  expect(newCopyRequest("B1", "", null, "45.90")).toEqual({
    barcode: "B1",
    price: 45.9,
  });
  expect(newCopyRequest("B1", "", null, "0.07")).toEqual({
    barcode: "B1",
    price: 0.07,
  });
  expect(newCopyRequest("B1", "", null, " ")).not.toHaveProperty("price");
});

test("a copy row with only a price needs its barcode, and a wrong price in a row is marked on that row (brief 031, part 2, step 1)", () => {
  const values: TitleFormValues = {
    ...valid,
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
