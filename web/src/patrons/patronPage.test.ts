import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { emptyForm, type PatronFormValues } from "./addPatronForm";
import { isPatronRecord, type PatronRecord } from "./answers";
import {
  canDiscard,
  canSave,
  cardLine,
  fieldMessageOfFailure,
  mayNotHaveBeenSavedLine,
  membershipLine,
  patronTitle,
  saveAnswerView,
  saveLine,
  type SaveState,
} from "./patronPage";

/** The top of the patron's page and the line beside its buttons (brief 017, part 2). */

const record: PatronRecord = {
  id: "42",
  cardNumber: "123",
  firstName: "Mei Ling",
  lastName: "Tan",
  chineseName: "陈美玲",
  dateEnrolled: "2026-12-04",
  expiryDate: "2027-06-30",
  patronTypeId: "ADULT",
  groupId: "FAMILY",
  gender: "female",
  ic: "900101011234",
  mobile: "0123456789",
  email: null,
  addressLine1: null,
  addressLine2: null,
  city: null,
  state: null,
  postcode: null,
  country: null,
  note: null,
  expired: false,
};

describe("the top of the page (step 1)", () => {
  test("the title is the last name, the first name, and the Chinese name", () => {
    expect(patronTitle(record)).toBe("Tan, Mei Ling 陈美玲");
    expect(patronTitle({ ...record, chineseName: null })).toBe("Tan, Mei Ling");
    expect(patronTitle({ ...record, firstName: null })).toBe("Tan 陈美玲");
  });

  test("before the record arrives, and for a record without a name, the title is Patron", () => {
    expect(patronTitle(undefined)).toBe("Patron");
    expect(
      patronTitle({
        ...record,
        firstName: null,
        lastName: "",
        chineseName: null,
      }),
    ).toBe("Patron");
  });

  test("the card number has at least four digits, and a dash when Koha holds none", () => {
    expect(cardLine(record)).toBe("Card 0123");
    expect(cardLine({ ...record, cardNumber: "12345" })).toBe("Card 12345");
    expect(cardLine({ ...record, cardNumber: null })).toBe("Card —");
  });

  test("the membership runs from the date enrolled to the expiry date", () => {
    expect(membershipLine(record)).toBe("Membership 2026-12-04 to 2027-06-30");
    expect(membershipLine({ ...record, dateEnrolled: null })).toBe(
      "Membership — to 2027-06-30",
    );
  });

  test("a record without Koha's expired value is no usable answer", () => {
    expect(isPatronRecord(record)).toBe(true);
    expect(isPatronRecord({ ...record, expired: true })).toBe(true);
    const withoutExpired: Partial<PatronRecord> = { ...record };
    delete withoutExpired.expired;
    expect(isPatronRecord(withoutExpired)).toBe(false);
    expect(isPatronRecord({ ...record, expired: "false" })).toBe(false);
  });
});

describe("the two buttons and their line (steps 4 to 6, FE-007)", () => {
  const loaded: SaveState = {
    hasRecord: true,
    saving: false,
    saved: false,
    changed: 0,
    valid: true,
  };

  test("with no change, both buttons are disabled and the line says No changes to save.", () => {
    expect(canSave(loaded)).toBe(false);
    expect(canDiscard(loaded)).toBe(false);
    expect(saveLine(loaded)).toBe("No changes to save.");
  });

  test("a valid change enables both buttons and is counted", () => {
    expect(canSave({ ...loaded, changed: 1 })).toBe(true);
    expect(canDiscard({ ...loaded, changed: 1 })).toBe(true);
    expect(saveLine({ ...loaded, changed: 1 })).toBe(
      "1 change is ready to save.",
    );
    expect(saveLine({ ...loaded, changed: 3 })).toBe(
      "3 changes are ready to save.",
    );
  });

  test("a change with an invalid field disables Save changes, but not Discard changes", () => {
    const invalid = { ...loaded, changed: 2, valid: false };

    expect(canSave(invalid)).toBe(false);
    expect(canDiscard(invalid)).toBe(true);
    expect(saveLine(invalid)).toBe("Correct the fields marked in red to save.");
  });

  test("an invalid field that staff have not changed, as on a migrated patron, still says No changes to save.", () => {
    expect(saveLine({ ...loaded, valid: false })).toBe("No changes to save.");
    expect(canSave({ ...loaded, valid: false })).toBe(false);
  });

  test("while saving, the line says Saving…", () => {
    expect(saveLine({ ...loaded, saving: true, changed: 1 })).toBe("Saving…");
    expect(saveLine({ ...loaded, hasRecord: false, saving: true })).toBe(
      "Saving…",
    );
  });

  test("after a save, the line says Changes saved. until a field changes", () => {
    expect(saveLine({ ...loaded, saved: true })).toBe("Changes saved.");
    expect(saveLine({ ...loaded, saved: true, changed: 1 })).toBe(
      "1 change is ready to save.",
    );
  });

  test("when the read after a save fails, the line still says Changes saved.", () => {
    expect(saveLine({ ...loaded, hasRecord: false, saved: true })).toBe(
      "Changes saved.",
    );
  });

  test("before the record arrives, both buttons are disabled and the line says nothing (step 9)", () => {
    const loading = { ...loaded, hasRecord: false };

    expect(canSave(loading)).toBe(false);
    expect(canDiscard(loading)).toBe(false);
    expect(saveLine(loading)).toBeUndefined();
  });
});

describe("a refused save names its field (step 7)", () => {
  test("an invalid field shows the backend's detail below that field", () => {
    const failure: Failure = {
      kind: "problem",
      status: 400,
      title: "Invalid IC",
      detail: "The IC must have from 1 to 32 letters and digits.",
      code: "patrons.invalid_ic",
    };

    expect(fieldMessageOfFailure(failure)).toEqual({
      field: "ic",
      message: "The IC must have from 1 to 32 letters and digits.",
    });
  });

  test("an IC that another patron has shows below the IC", () => {
    const failure: Failure = {
      kind: "problem",
      status: 409,
      title: "IC already registered",
      detail: "Another patron already has this IC.",
      code: "patrons.ic_already_registered",
    };

    expect(fieldMessageOfFailure(failure)).toEqual({
      field: "ic",
      message: "Another patron already has this IC.",
    });
    const withoutDetail: Failure = {
      kind: "problem",
      status: 409,
      title: "IC already registered",
      code: "patrons.ic_already_registered",
    };
    expect(fieldMessageOfFailure(withoutDetail)?.message).toBe(
      "IC already registered",
    );
  });

  test.each<[string, Failure]>([
    [
      "a deleted patron",
      {
        kind: "problem",
        status: 404,
        title: "Patron not found",
        code: "patrons.not_found",
      },
    ],
    ["a server failure", { kind: "internal", status: 503, traceId: "t" }],
    ["no answer", noAnswer],
  ])("%s names no field", (_, failure) => {
    expect(fieldMessageOfFailure(failure)).toBeUndefined();
  });
});

describe("the answer to a save (steps 6 and 7, and brief 009, step 8)", () => {
  // What the fields hold when staff press Save changes: one field differs
  // from the record.
  const typed: PatronFormValues = {
    ...emptyForm("2026-12-04"),
    firstName: "Mei Ling",
    lastName: "Tan",
    ic: "900101011234",
  };
  // The line beside the buttons once the answer is shown, with the one
  // change that the fields still hold after a failure.
  const lineAfter = (saved: boolean) =>
    saveLine({
      hasRecord: true,
      saving: false,
      saved,
      changed: saved ? 0 : 1,
      valid: true,
    });

  test("a saved patron is read again, and the line says Changes saved.", () => {
    const view = saveAnswerView({ ok: true, data: undefined }, typed);

    expect(view).toEqual({ kind: "saved", saved: true });
    expect(lineAfter(view.saved)).toBe("Changes saved.");
  });

  const invalidIc: Failure = {
    kind: "problem",
    status: 400,
    title: "Invalid IC",
    detail: "The IC must have from 1 to 32 letters and digits.",
    code: "patrons.invalid_ic",
  };
  const icTaken: Failure = {
    kind: "problem",
    status: 409,
    title: "IC already registered",
    detail: "Another patron already has this IC.",
    code: "patrons.ic_already_registered",
  };
  const notFound: Failure = {
    kind: "problem",
    status: 404,
    title: "Patron not found",
    code: "patrons.not_found",
  };

  test.each<[string, Failure, string | undefined]>([
    ["an invalid field", invalidIc, "ic"],
    ["an IC that another patron has", icTaken, "ic"],
    ["a deleted patron", notFound, undefined],
  ])(
    "after %s, the panel shows the failure alone, the fields keep what staff typed, and the line does not say Changes saved.",
    (_, failure, field) => {
      const view = saveAnswerView({ ok: false, failure }, typed);

      expect(view.kind).toBe("refused");
      expect(lineAfter(view.saved)).toBe("1 change is ready to save.");
      if (view.kind === "saved") {
        return;
      }
      expect(view.values).toBe(typed);
      expect(view.failure).toBe(failure);
      expect(view.afterFailure).toBeUndefined();
      expect(view.fieldMessage?.field).toBe(field);
    },
  );

  test("an invalid field takes the focus; any other refusal gives it to the panel", () => {
    const focus = (failure: Failure) => {
      const view = saveAnswerView({ ok: false, failure }, typed);
      return view.kind === "saved" ? undefined : view.focus;
    };

    expect(focus(invalidIc)).toEqual({ kind: "field", field: "ic" });
    expect(focus(icTaken)).toEqual({ kind: "panel" });
    expect(focus(notFound)).toEqual({ kind: "panel" });
  });

  test.each<[string, Failure]>([
    ["a server failure", { kind: "internal", status: 503, traceId: "t" }],
    [
      "a problem from the server",
      { kind: "problem", status: 504, title: "Koha did not answer" },
    ],
    ["no answer", noAnswer],
  ])(
    "after %s, the panel adds that the changes may not have been saved, the fields keep what staff typed, and the line does not say Changes saved.",
    (_, failure) => {
      const view = saveAnswerView({ ok: false, failure }, typed);

      expect(view.kind).toBe("failed");
      expect(lineAfter(view.saved)).toBe("1 change is ready to save.");
      if (view.kind === "saved") {
        return;
      }
      expect(view.values).toBe(typed);
      expect(view.failure).toBe(failure);
      expect(view.afterFailure).toBe(mayNotHaveBeenSavedLine);
      expect(mayNotHaveBeenSavedLine).toBe(
        "The changes may not have been saved. Choose Save changes again: saving the same values twice is safe.",
      );
      expect(view.fieldMessage).toBeUndefined();
      expect(view.focus).toEqual({ kind: "panel" });
    },
  );
});
