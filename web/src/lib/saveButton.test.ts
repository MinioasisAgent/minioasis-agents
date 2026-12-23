import { describe, expect, test } from "vitest";
import {
  changedFields,
  correctFieldsReason,
  fillInFieldsReason,
  noChangesReason,
  saveBlockedReason,
  shownProblems,
} from "./saveButton";

/** FE-007, as brief 015, part 2, step 6, applies it to every form that adds or changes a record. */

describe("saveBlockedReason", () => {
  test("an add form can save when every field is valid", () => {
    expect(saveBlockedReason({ kind: "add" }, {})).toBeUndefined();
  });

  test("an add form with a problem says to fill in the fields marked *", () => {
    expect(
      saveBlockedReason({ kind: "add" }, { title: "This field is required." }),
    ).toBe("Fill in the fields marked * to save.");
    expect(fillInFieldsReason).toBe("Fill in the fields marked * to save.");
  });

  test("an edit form without a change says so, also when a field is not valid", () => {
    expect(saveBlockedReason({ kind: "edit", changed: false }, {})).toBe(
      "No changes to save.",
    );
    expect(
      saveBlockedReason(
        { kind: "edit", changed: false },
        { gender: "This field is required." },
      ),
    ).toBe(noChangesReason);
  });

  test("an edit form with a change and a problem says to correct the fields marked in red", () => {
    expect(
      saveBlockedReason(
        { kind: "edit", changed: true },
        { idNumber: "The ID must have from 1 to 32 letters and digits." },
      ),
    ).toBe("Correct the fields marked in red to save.");
    expect(correctFieldsReason).toBe(
      "Correct the fields marked in red to save.",
    );
  });

  test("an edit form with a change and no problem can save", () => {
    expect(
      saveBlockedReason({ kind: "edit", changed: true }, {}),
    ).toBeUndefined();
  });
});

describe("changedFields", () => {
  const saved = { barcode: "B1", shelfMark: "", note: "x" };

  test("names each field whose value differs from the saved value", () => {
    expect(
      changedFields(
        ["barcode", "shelfMark", "note"],
        {
          ...saved,
          barcode: "B2",
          note: "",
        },
        saved,
      ),
    ).toEqual(new Set(["barcode", "note"]));
  });

  test("a value typed back to the saved one is no change, and white space is a change", () => {
    expect(changedFields(["barcode"], { barcode: "B1" }, saved).size).toBe(0);
    expect(changedFields(["barcode"], { barcode: "B1 " }, saved)).toEqual(
      new Set(["barcode"]),
    );
  });

  test("only the fields named are compared", () => {
    const values = { ...saved, barcode: "B9" };
    expect(changedFields(["shelfMark"], values, saved).size).toBe(0);
  });
});

describe("shownProblems", () => {
  const problems: Partial<Record<string, string>> = {
    firstName: "This field is required.",
    idNumber: "The ID must have from 1 to 32 letters and digits.",
  };

  test("on an add form, only the fields that staff have changed show their message", () => {
    expect(shownProblems(problems, new Set(), { kind: "add" })).toEqual({});
    expect(
      shownProblems(problems, new Set(["idNumber", "email"]), { kind: "add" }),
    ).toEqual({ idNumber: problems.idNumber });
  });

  test("on an edit form without a change, only the fields that staff changed show their message", () => {
    expect(
      shownProblems(problems, new Set(), { kind: "edit", changed: false }),
    ).toEqual({});
    // Staff typed in First name, then typed the saved value back.
    expect(
      shownProblems(problems, new Set(["firstName"]), {
        kind: "edit",
        changed: false,
      }),
    ).toEqual({ firstName: problems.firstName });
  });

  test("on an edit form, once any field has changed, every field shows its message", () => {
    expect(
      shownProblems(problems, new Set(["note"]), {
        kind: "edit",
        changed: true,
      }),
    ).toEqual(problems);
  });
});
