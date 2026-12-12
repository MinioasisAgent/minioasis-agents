import { describe, expect, test } from "vitest";
import {
  emptySearchQuery,
  filledBoxes,
  nextSearchQuery,
  sameForm,
  searchesForSomething,
  type SearchQuery,
  type SearchQueryEvent,
} from "./searchQuery";

/** The simple field and the advanced search of brief 025, part 2, steps 4 to 6. */

const run = (
  events: SearchQueryEvent[],
  from: SearchQuery = emptySearchQuery,
) => events.reduce(nextSearchQuery, from);

/** A list that shows page 3 of "tan". */
const onPage3 = run([
  { kind: "typed", text: "tan" },
  { kind: "text-applied" },
  { kind: "page", page: 3 },
]);

describe("the simple field", () => {
  test("is applied, from page 1, when the typing delay is over", () => {
    const typed = run([{ kind: "typed", text: "lim" }], onPage3);

    expect(typed.applied).toEqual({ text: "tan", form: undefined, page: 3 });
    expect(run([{ kind: "text-applied" }], typed).applied).toEqual({
      text: "lim",
      form: undefined,
      page: 1,
    });
  });
});

describe("Advanced search (step 4)", () => {
  test("opens the form and keeps the list until Search", () => {
    const opened = run([{ kind: "advanced-opened" }], onPage3);

    expect(opened.advancedOpen).toBe(true);
    expect(opened.applied).toBe(onPage3.applied);
  });

  test("does not follow the typing in the form (step 5)", () => {
    const typed = run(
      [
        { kind: "advanced-opened" },
        { kind: "box-changed", box: "city", value: "Ipoh" },
      ],
      onPage3,
    );

    expect(typed.form).toEqual({ city: "Ipoh" });
    expect(typed.applied).toBe(onPage3.applied);
  });

  test("Search shows page 1 of the form's boxes, with no text (step 5)", () => {
    const searched = run(
      [
        { kind: "advanced-opened" },
        { kind: "box-changed", box: "city", value: "Ipoh" },
        { kind: "submitted" },
      ],
      onPage3,
    );

    expect(searched.applied).toEqual({
      text: "",
      form: { city: "Ipoh" },
      page: 1,
    });
  });

  test("Search with the same boxes asks again", () => {
    const searched = run(
      [{ kind: "advanced-opened" }, { kind: "submitted" }],
      emptySearchQuery,
    );

    expect(run([{ kind: "submitted" }], searched).applied).not.toBe(
      searched.applied,
    );
  });

  test("Clear empties every box and shows the list of no filled box (step 5)", () => {
    const cleared = run([
      { kind: "advanced-opened" },
      { kind: "box-changed", box: "city", value: "Ipoh" },
      { kind: "submitted" },
      { kind: "page", page: 2 },
      { kind: "cleared" },
    ]);

    expect(cleared.advancedOpen).toBe(true);
    expect(cleared.form).toEqual({});
    expect(cleared.applied).toEqual({ text: "", form: {}, page: 1 });
  });

  test("Simple search closes the form, empties it, and shows the empty field's list (step 4)", () => {
    const simple = run([
      { kind: "typed", text: "tan" },
      { kind: "advanced-opened" },
      { kind: "box-changed", box: "city", value: "Ipoh" },
      { kind: "submitted" },
      { kind: "simple-opened" },
    ]);

    expect(simple).toEqual(emptySearchQuery);
  });

  test("another page keeps the search", () => {
    const searched = run([
      { kind: "advanced-opened" },
      { kind: "box-changed", box: "city", value: "Ipoh" },
      { kind: "submitted" },
      { kind: "page", page: 2 },
    ]);

    expect(searched.applied).toEqual({
      text: "",
      form: { city: "Ipoh" },
      page: 2,
    });
    expect(run([{ kind: "page", page: 2 }], searched)).toBe(searched);
  });
});

test("emptying empties the simple field, or the form when it is open", () => {
  expect(run([{ kind: "emptied" }], onPage3).text).toBe("");
  const form = run([
    { kind: "advanced-opened" },
    { kind: "box-changed", box: "title", value: "prince" },
    { kind: "submitted" },
    { kind: "emptied" },
  ]);
  expect(form.form).toEqual({});
  expect(form.applied).toEqual({ text: "", form: {}, page: 1 });
});

describe("a filled box (brief 025, part 3)", () => {
  test("is one that is not empty after trimming, and it is sent trimmed", () => {
    expect(
      filledBoxes({
        city: "  Ipoh ",
        state: "   ",
        note: "",
        patronTypeId: undefined,
      }),
    ).toEqual({ city: "Ipoh" });
  });

  test("a search names something to match with a text or a filled box", () => {
    expect(searchesForSomething({ text: "  " })).toBe(false);
    expect(searchesForSomething({ text: "", form: { city: " " } })).toBe(false);
    expect(searchesForSomething({ text: "", form: { city: "Ipoh" } })).toBe(
      true,
    );
    expect(searchesForSomething({ text: "tan", form: undefined })).toBe(true);
  });

  test("two forms are the same when every box holds the same text", () => {
    expect(sameForm({ city: "Ipoh", state: "" }, { city: "Ipoh" })).toBe(true);
    expect(sameForm({ city: "Ipoh" }, { city: "Ipo" })).toBe(false);
    expect(sameForm({}, undefined)).toBe(false);
    expect(sameForm(undefined, undefined)).toBe(true);
  });
});
