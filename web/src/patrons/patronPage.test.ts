import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { emptyForm, type PatronDetailsValues } from "./addPatronForm";
import { isPatronRecord, type PatronRecord, type PatronType } from "./answers";
import {
  canSave,
  closeEditAnswer,
  fieldMessageOfFailure,
  mayNotHaveBeenSavedLine,
  patronSummary,
  patronTitle,
  saveAnswerView,
  saveLine,
  type SaveState,
} from "./patronPage";

/**
 * The summary card of the patron's page and its edit dialog (brief 020,
 * part 2, steps 1 to 4, which keep brief 017, part 2, steps 3 to 7).
 */

const record: PatronRecord = {
  status: {
    state: "active",
    suspendedBecause: null,
    owed: 0,
    deposit: 0,
    lateFinesSoFar: 0,
    terminatedOn: null,
    terminationReason: null,
  },
  id: "42",
  cardNumber: "123",
  firstName: "Mei Ling",
  lastName: "Tan",
  chineseName: "陈美玲",
  dateEnrolled: "2026-12-04",
  expiryDate: "2027-06-30",
  patronTypeId: "ADULT",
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
  nextPatronTypeId: null,
  nextPatronTypeFrom: null,
  lastModified: "2026-12-12T09:41:27+08:00",
};

const adult: PatronType = {
  deposit: null,
  id: "ADULT",
  name: "Adult",
  enrolmentFee: 10,
  membershipMonths: 12,
  bookLimit: 5,
  loanDays: 14,
  renewals: 2,
  renewalDays: 14,
  finePerDay: 0.2,
  reservationsAllowed: 5,
  pickupDays: 3,
  newMembershipEnd: "2027-12-11",
};

describe("the summary card (step 1)", () => {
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

  test("shows the card, the name, the registration and expiration dates, the last change, the patron type by name, and the note, without a group (brief 028, step 6, and brief 034, step 6)", () => {
    expect(
      patronSummary({ ...record, note: "Prefers large print.\nCall first." }, [
        adult,
      ]),
    ).toEqual({
      card: "0123",
      name: "Tan, Mei Ling 陈美玲",
      registrationDate: "2026-12-04",
      expirationDate: "2027-06-30",
      lastModified: "2026-12-12 09:41",
      patronType: "Adult",
      note: "Prefers large print.\nCall first.",
    });
  });

  test("the card number has at least four digits", () => {
    expect(
      patronSummary({ ...record, cardNumber: "12345" }, [adult]).card,
    ).toBe("12345");
  });

  test("a value that Koha does not hold is a dash", () => {
    const summary = patronSummary(
      {
        ...record,
        cardNumber: null,
        firstName: null,
        lastName: null,
        chineseName: null,
        dateEnrolled: null,
        patronTypeId: null,
        note: "",
        lastModified: null,
      },
      [adult],
    );

    expect(summary).toEqual({
      card: "—",
      name: "—",
      registrationDate: "—",
      expirationDate: "2027-06-30",
      lastModified: "—",
      patronType: "—",
      note: "—",
    });
  });

  test("a patron type that is not in its list is shown by its code", () => {
    expect(patronSummary(record, []).patronType).toBe("ADULT");
  });

  test("a record without Koha's expired value is no usable answer", () => {
    expect(isPatronRecord(record)).toBe(true);
    expect(isPatronRecord({ ...record, expired: true })).toBe(true);
    const withoutExpired: Partial<PatronRecord> = { ...record };
    delete withoutExpired.expired;
    expect(isPatronRecord(withoutExpired)).toBe(false);
    expect(isPatronRecord({ ...record, expired: "false" })).toBe(false);
  });

  test("a record without a usable status is no usable answer (brief 030)", () => {
    const withoutStatus: Partial<PatronRecord> = { ...record };
    delete withoutStatus.status;
    expect(isPatronRecord(withoutStatus)).toBe(false);
    expect(
      isPatronRecord({ ...record, status: { ...record.status, state: "x" } }),
    ).toBe(false);
    const withoutLateFines: Partial<PatronRecord["status"]> = {
      ...record.status,
    };
    delete withoutLateFines.lateFinesSoFar;
    expect(isPatronRecord({ ...record, status: withoutLateFines })).toBe(false);
  });

  test("a patron suspended for late books is a usable answer (brief 036)", () => {
    expect(
      isPatronRecord({
        ...record,
        status: {
          ...record.status,
          state: "suspended",
          suspendedBecause: "late_books",
          owed: 12.5,
          lateFinesSoFar: 40,
          deposit: 50,
        },
      }),
    ).toBe(true);
  });
});

describe("Save changes and its line (step 2, and brief 017, steps 4 and 5, FE-007)", () => {
  const loaded: SaveState = { saving: false, changed: 0, valid: true };

  test("with no change, Save changes is disabled and the line says No changes to save.", () => {
    expect(canSave(loaded)).toBe(false);
    expect(saveLine(loaded)).toBe("No changes to save.");
  });

  test("a valid change enables Save changes and is counted", () => {
    expect(canSave({ ...loaded, changed: 1 })).toBe(true);
    expect(saveLine({ ...loaded, changed: 1 })).toBe(
      "1 change is ready to save.",
    );
    expect(saveLine({ ...loaded, changed: 3 })).toBe(
      "3 changes are ready to save.",
    );
  });

  test("a change with an invalid field disables Save changes", () => {
    const invalid = { ...loaded, changed: 2, valid: false };

    expect(canSave(invalid)).toBe(false);
    expect(saveLine(invalid)).toBe("Correct the fields marked in red to save.");
  });

  test("an invalid field that staff have not changed, as on a migrated patron, still says No changes to save.", () => {
    expect(saveLine({ ...loaded, valid: false })).toBe("No changes to save.");
    expect(canSave({ ...loaded, valid: false })).toBe(false);
  });

  test("while saving, the line says Saving…", () => {
    expect(saveLine({ ...loaded, saving: true, changed: 1 })).toBe("Saving…");
  });
});

describe("closing the edit dialog (step 4)", () => {
  test("without a change, Cancel, Escape, and the close button close the dialog", () => {
    expect(closeEditAnswer({ saving: false, changed: 0 })).toBe("close");
  });

  test("with a changed field, they first ask Discard your changes?", () => {
    expect(closeEditAnswer({ saving: false, changed: 1 })).toBe("ask");
    expect(closeEditAnswer({ saving: false, changed: 4 })).toBe("ask");
  });

  test("while a save runs, the dialog cannot be closed", () => {
    expect(closeEditAnswer({ saving: true, changed: 1 })).toBe("stay");
    expect(closeEditAnswer({ saving: true, changed: 0 })).toBe("stay");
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

describe("the answer to a save (step 3, brief 017, steps 6 and 7, and brief 009, step 8)", () => {
  // What the fields hold when staff press Save changes: one field differs
  // from the record.
  const typed: PatronDetailsValues = {
    ...emptyForm(),
    firstName: "Mei Ling",
    lastName: "Tan",
    ic: "900101011234",
  };
  test("a saved patron is read again, and the dialog closes", () => {
    const view = saveAnswerView({ ok: true, data: undefined }, typed);

    expect(view).toEqual({ kind: "saved" });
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
    "after %s, the dialog stays open, the panel shows the failure alone, and the fields keep what staff typed",
    (_, failure, field) => {
      const view = saveAnswerView({ ok: false, failure }, typed);

      expect(view.kind).toBe("refused");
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
    "after %s, the dialog stays open, the panel adds that the changes may not have been saved, and the fields keep what staff typed",
    (_, failure) => {
      const view = saveAnswerView({ ok: false, failure }, typed);

      expect(view.kind).toBe("failed");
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
