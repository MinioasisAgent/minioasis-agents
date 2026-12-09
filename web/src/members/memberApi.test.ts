import { beforeEach, expect, test, vi } from "vitest";
import { isServerFailureOrNoAnswer } from "@/api/failure";
import { focusAfterFailedAdd } from "./addMemberForm";
import type { NewMember } from "./answers";
import { updateMember } from "./memberApi";

// The API client is replaced, so that each test gives the answer that the
// backend would give.
const put = vi.hoisted(() => vi.fn());
vi.mock("@/api/api", () => ({ api: { PUT: put } }));

const member: NewMember = {
  firstName: "Mei Ling",
  lastName: "Tan",
  dateEnrolled: "2026-12-04",
  expiryDate: "2027-12-04",
  memberTypeId: "ADULT",
  groupId: "FAMILY",
  gender: "female",
  ic: "900101-01-1234",
  mobile: "0123456789",
};

function problem(status: number, body: Record<string, unknown>) {
  const response = new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/problem+json" },
  });
  return { error: body, response };
}

beforeEach(() => {
  put.mockReset();
});

test("sends the form to PUT /api/v1/members/{id}, and a 204 is a success (brief 009, part 2, step 5)", async () => {
  put.mockResolvedValue({
    data: undefined,
    response: new Response(null, { status: 204 }),
  });

  expect(await updateMember("42", member)).toEqual({
    ok: true,
    data: undefined,
  });
  expect(put).toHaveBeenCalledTimes(1);
  expect(put).toHaveBeenCalledWith("/api/v1/members/{id}", {
    params: { path: { id: "42" } },
    body: member,
  });
});

test("an invalid field names that field, which takes the focus (step 6)", async () => {
  put.mockResolvedValue(
    problem(400, {
      title: "Invalid IC",
      detail: "The IC must have from 1 to 32 letters and digits.",
      code: "members.invalid_ic",
    }),
  );

  const outcome = await updateMember("42", member);

  expect(outcome.ok).toBe(false);
  if (outcome.ok) return;
  expect(focusAfterFailedAdd(outcome.failure)).toEqual({
    kind: "field",
    field: "ic",
  });
  expect(isServerFailureOrNoAnswer(outcome.failure)).toBe(false);
});

test("an IC already used shows in the panel, which takes the focus (step 6)", async () => {
  put.mockResolvedValue(
    problem(409, {
      title: "IC already registered",
      detail: "Another member already has this IC.",
      code: "members.ic_already_registered",
    }),
  );

  const outcome = await updateMember("42", member);

  expect(outcome).toEqual({
    ok: false,
    failure: {
      kind: "problem",
      status: 409,
      title: "IC already registered",
      detail: "Another member already has this IC.",
      code: "members.ic_already_registered",
    },
  });
  if (outcome.ok) return;
  expect(focusAfterFailedAdd(outcome.failure)).toEqual({ kind: "panel" });
  expect(isServerFailureOrNoAnswer(outcome.failure)).toBe(false);
});

test("a member deleted meanwhile shows Member not found in the panel (step 7)", async () => {
  put.mockResolvedValue(
    problem(404, {
      title: "Member not found",
      detail: "No member was found with identifier 42.",
      code: "members.not_found",
    }),
  );

  const outcome = await updateMember("42", member);

  expect(outcome.ok).toBe(false);
  if (outcome.ok) return;
  expect(outcome.failure).toMatchObject({
    kind: "problem",
    title: "Member not found",
  });
  expect(focusAfterFailedAdd(outcome.failure)).toEqual({ kind: "panel" });
  expect(isServerFailureOrNoAnswer(outcome.failure)).toBe(false);
});

test("a server failure is Internal error with its trace identifier, and may not have saved (step 8)", async () => {
  put.mockResolvedValue(
    problem(503, { title: "Service Unavailable", traceId: "t-503" }),
  );

  const outcome = await updateMember("42", member);

  expect(outcome).toEqual({
    ok: false,
    failure: { kind: "internal", status: 503, traceId: "t-503" },
  });
  if (outcome.ok) return;
  expect(isServerFailureOrNoAnswer(outcome.failure)).toBe(true);
});

test("no answer may not have saved either (step 8)", async () => {
  put.mockRejectedValue(new TypeError("Failed to fetch"));

  const outcome = await updateMember("42", member);

  expect(outcome).toEqual({ ok: false, failure: { kind: "no-answer" } });
  if (outcome.ok) return;
  expect(isServerFailureOrNoAnswer(outcome.failure)).toBe(true);
});
