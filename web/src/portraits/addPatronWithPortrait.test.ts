import { expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { AddedPatron, NewPatron } from "@/patrons/answers";
import {
  tooDetailedMessage,
  type Preparation,
  type PreparedPhoto,
} from "@/photos/preparePhoto";
import {
  addPatronWithPortrait,
  type AddPatronCalls,
} from "./addPatronWithPortrait";

/** Add patron with a portrait, brief 018, part 2, steps 4, 5, and 9. */

const patron = { firstName: "Mei Ling", lastName: "TAN" } as NewPatron;
const added: AddedPatron = {
  deposit: 0,
  stoppedAt: null,
  id: "42",
  cardNumber: "1043",
  firstName: "Mei Ling",
  lastName: "TAN",
  enrolmentFee: 30,
  enrolmentFeePayment: "recorded",
};
const photo: PreparedPhoto = {
  standard: new Blob(["standard"], { type: "image/webp" }),
  thumbnail: new Blob(["thumbnail"], { type: "image/webp" }),
};
const ready = (): Promise<Preparation> => Promise.resolve({ ok: true, photo });
const internal: Failure = { kind: "internal", status: 503, traceId: "t-1" };

/** Calls that record every request in the order sent. */
function recordingCalls({
  addAnswer = { ok: true, data: added },
  portraitAnswer = { ok: true, data: undefined },
}: {
  addAnswer?: Outcome<AddedPatron>;
  portraitAnswer?: Outcome<undefined>;
} = {}) {
  const sent: string[] = [];
  const calls: AddPatronCalls = {
    addPatron: (request) => {
      sent.push(`patron ${request.lastName}`);
      return Promise.resolve(addAnswer);
    },
    putPortrait: (patronId, sentPhoto) => {
      sent.push(`portrait ${patronId}`);
      expect(sentPhoto).toBe(photo);
      return Promise.resolve(portraitAnswer);
    },
  };
  return { calls, sent };
}

test("sends the patron once, then the portrait under the new patron number (step 4)", async () => {
  const { calls, sent } = recordingCalls();

  expect(await addPatronWithPortrait(calls, patron, ready())).toEqual({
    ok: true,
    data: { patron: added, portraitNotSaved: false },
  });
  expect(sent).toEqual(["patron TAN", "portrait 42"]);
});

test("a patron without a portrait sends only the patron", async () => {
  const { calls, sent } = recordingCalls();

  expect(await addPatronWithPortrait(calls, patron, undefined)).toEqual({
    ok: true,
    data: { patron: added, portraitNotSaved: false },
  });
  expect(sent).toEqual(["patron TAN"]);
});

test("the portrait is uploaded only after Koha has saved the patron", async () => {
  const sent: string[] = [];
  let answerAdd: (outcome: Outcome<AddedPatron>) => void = () => undefined;
  const calls: AddPatronCalls = {
    addPatron: () => {
      sent.push("patron");
      return new Promise((resolve) => {
        answerAdd = resolve;
      });
    },
    putPortrait: () => {
      sent.push("portrait");
      return Promise.resolve({ ok: true, data: undefined });
    },
  };

  const save = addPatronWithPortrait(calls, patron, ready());
  await Promise.resolve();
  await Promise.resolve();
  expect(sent).toEqual(["patron"]);
  answerAdd({ ok: true, data: added });
  await save;
  expect(sent).toEqual(["patron", "portrait"]);
});

test("a failed upload keeps the added patron and says that the portrait was not saved (step 5)", async () => {
  const { calls, sent } = recordingCalls({
    portraitAnswer: { ok: false, failure: internal },
  });

  expect(await addPatronWithPortrait(calls, patron, ready())).toEqual({
    ok: true,
    data: { patron: added, portraitNotSaved: true },
  });
  expect(sent).toEqual(["patron TAN", "portrait 42"]);
});

test("a photo that could not be prepared counts as not saved, and nothing is uploaded", async () => {
  const { calls, sent } = recordingCalls();

  expect(
    await addPatronWithPortrait(
      calls,
      patron,
      Promise.resolve({ ok: false, message: tooDetailedMessage }),
    ),
  ).toEqual({ ok: true, data: { patron: added, portraitNotSaved: true } });
  expect(sent).toEqual(["patron TAN"]);
});

test.each([
  [
    "a refusal",
    { kind: "problem", status: 409, title: "ID already registered" },
  ],
  ["a server failure", internal],
  ["a lost answer (step 9)", noAnswer],
] as [string, Failure][])(
  "after %s of the add, nothing is uploaded and the failure is returned",
  async (_, failure) => {
    const { calls, sent } = recordingCalls({
      addAnswer: { ok: false, failure },
    });

    expect(await addPatronWithPortrait(calls, patron, ready())).toEqual({
      ok: false,
      failure,
    });
    expect(sent).toEqual(["patron TAN"]);
  },
);
