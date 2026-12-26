import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { PatronRecord } from "@/patrons/answers";
import { fakeStorage } from "@/test/fakeStorage";
import {
  forgetRecentPatron,
  readRecentPatrons,
  recentPatronsKey,
  recentPatronView,
  rememberLoadedPatron,
  rememberRecentPatron,
} from "./recentPatrons";

/** Brief 043, part 3, rule 2: the patrons opened recently, kept in localStorage as IDs only. */

const record: PatronRecord = {
  status: {
    state: "active",
    suspendedBecause: null,
    owed: 0,
    deposit: 0,
    terminatedOn: null,
    terminationReason: null,
    terminationExplanation: null,
    donated: null,
  },
  id: "42",
  cardNumber: "123",
  firstName: "Mei Ling",
  lastName: "Tan",
  chineseName: null,
  dateEnrolled: "2026-12-04",
  expiryDate: "2027-06-30",
  patronTypeId: "ADULT",
  gender: "female",
  idNumber: "900101011234",
  mobile: "0123456789",
  email: "meiling@example.com",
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

/** A storage with `ids` already stored. */
function storageWith(ids: unknown) {
  const storage = fakeStorage();
  storage.setItem(recentPatronsKey, JSON.stringify(ids));
  return () => storage;
}

/** A storage that the browser refuses: every access throws. */
const refusedStorage = () => {
  throw new Error("The operation is insecure.");
};

describe("a patron's page that loads", () => {
  test("puts the patron's ID, and nothing else, at the front", () => {
    const source = storageWith(["7"]);

    rememberLoadedPatron(source, {
      kind: "ready",
      record,
      patronTypes: [],
    });

    expect(source().getItem(recentPatronsKey)).toBe('["42","7"]');
  });

  test.each([
    { kind: "loading" } as const,
    { kind: "failed", failure: noAnswer } as const,
    {
      kind: "not-found",
      failure: {
        kind: "problem",
        status: 404,
        title: "Patron not found",
      },
    } as const,
  ])("a page that does not load ($kind) changes nothing", (page) => {
    const source = storageWith(["7"]);

    rememberLoadedPatron(source, page);

    expect(readRecentPatrons(source)).toEqual(["7"]);
  });

  test("a repeated ID moves to the front", () => {
    const source = storageWith(["1", "2", "42", "3"]);

    rememberRecentPatron(source, "42");

    expect(readRecentPatrons(source)).toEqual(["42", "1", "2", "3"]);
  });

  test("the list keeps at most 6 IDs, dropping the oldest", () => {
    const source = storageWith(["1", "2", "3", "4", "5", "6"]);

    rememberRecentPatron(source, "7");

    expect(readRecentPatrons(source)).toEqual(["7", "1", "2", "3", "4", "5"]);
  });

  test("the first patron starts the list", () => {
    const storage = fakeStorage();

    rememberRecentPatron(() => storage, "42");

    expect(readRecentPatrons(() => storage)).toEqual(["42"]);
  });

  test("a storage that the browser refuses changes nothing and throws nothing", () => {
    expect(() => {
      rememberRecentPatron(refusedStorage, "42");
    }).not.toThrow();
  });
});

describe("reading the list", () => {
  test("a storage that cannot be read gives no list, so the card shows its empty sentence", () => {
    expect(readRecentPatrons(refusedStorage)).toBeUndefined();
  });

  test.each([
    ["not JSON", "{"],
    ["not a list", '{"id":"42"}'],
  ])("a damaged value (%s) counts as no patron", (_, stored) => {
    const storage = fakeStorage();
    storage.setItem(recentPatronsKey, stored);

    expect(readRecentPatrons(() => storage)).toEqual([]);
  });

  test("an entry that is not an ID is left out, and at most 6 are read", () => {
    const source = storageWith([1, "1", "", "2", "3", "4", "5", "6", "7"]);

    expect(readRecentPatrons(source)).toEqual(["1", "2", "3", "4", "5", "6"]);
  });
});

describe("an entry of the card", () => {
  test("shows the patron's name and card number", () => {
    expect(recentPatronView({ ok: true, data: record })).toEqual({
      kind: "patron",
      name: "Tan, Mei Ling",
      card: "0123",
    });
  });

  test("a patron whom the backend answers with 404 leaves the list", () => {
    const failure: Failure = {
      kind: "problem",
      status: 404,
      title: "Patron not found",
      code: "patrons.not_found",
    };
    const source = storageWith(["1", "42", "3"]);

    expect(recentPatronView({ ok: false, failure })).toEqual({ kind: "gone" });
    forgetRecentPatron(source, "42");
    expect(readRecentPatrons(source)).toEqual(["1", "3"]);
  });

  test.each<Failure>([
    noAnswer,
    { kind: "internal", status: 502, traceId: "00-abc-01-00" },
    { kind: "problem", status: 400, title: "Invalid patron number" },
  ])("any other failure ($kind) shows Not available", (failure) => {
    expect(recentPatronView({ ok: false, failure })).toEqual({
      kind: "unavailable",
    });
  });
});
