import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { beforeEach, expect, test, vi } from "vitest";
import {
  EditIcon,
  FoundIcon,
  LostIcon,
  PutBackIcon,
  RemoveIcon,
  RepairedIcon,
  WithdrawnIcon,
} from "@/components/ColourIcons";
import { noAnswer } from "@/api/failure";
import {
  copyActionIcons,
  copyActionLabels,
  copyActions,
  putBackQuestion,
  withdrawQuestion,
} from "./copyActions";
import { lostChangeView } from "./lostCopy";
import {
  LostChangePanel,
  statusChangeCalls,
  statusChangeLines,
} from "./TitleCopies";

/** Brief 055, part 2, steps 1 to 4: the "Action" menu of a copy, "Withdraw", and "Put back". */

// The API client is replaced, so that each test gives the answer that the
// backend would give.
const client = vi.hoisted(() => ({ POST: vi.fn(), DELETE: vi.fn() }));
vi.mock("@/api/api", () => ({ api: client }));

beforeEach(() => {
  client.POST.mockReset();
  client.DELETE.mockReset();
});

test.each([
  [["available"], ["Edit", "Mark lost", "Withdraw", "Remove"]],
  [[], ["Edit", "Mark lost", "Withdraw", "Remove"]],
  // The backend, not the menu, refuses to withdraw a reserved copy.
  [["on_hold"], ["Edit", "Mark lost", "Withdraw", "Remove"]],
  [["checked_out"], ["Edit", "Remove"]],
  [
    ["checked_out", "lost"],
    ["Edit", "Remove"],
  ],
  [
    ["checked_out", "damaged"],
    ["Edit", "Repaired", "Remove"],
  ],
  [
    ["checked_out", "withdrawn"],
    ["Edit", "Put back", "Remove"],
  ],
  [["lost"], ["Edit", "Found", "Withdraw", "Remove"]],
  [["damaged"], ["Edit", "Mark lost", "Repaired", "Withdraw", "Remove"]],
  [
    ["lost", "damaged"],
    ["Edit", "Found", "Repaired", "Withdraw", "Remove"],
  ],
  [["withdrawn"], ["Edit", "Mark lost", "Put back", "Remove"]],
  [
    ["lost", "damaged", "withdrawn"],
    ["Edit", "Found", "Repaired", "Put back", "Remove"],
  ],
])("a copy with the status %j has the actions %j (step 1)", (status, shown) => {
  expect(copyActions(status).map((action) => copyActionLabels[action])).toEqual(
    shown,
  );
});

test("each action has its own icon (brief 015, part 2, step 8)", () => {
  expect(copyActionIcons).toEqual({
    edit: EditIcon,
    "mark-lost": LostIcon,
    found: FoundIcon,
    repaired: RepairedIcon,
    withdraw: WithdrawnIcon,
    "put-back": PutBackIcon,
    remove: RemoveIcon,
  });
});

test("Withdraw asks with the copy's barcode (step 2)", () => {
  expect(withdrawQuestion("B000123")).toBe(
    "Withdraw copy B000123? It can no longer be checked out or reserved.",
  );
});

test("Put back asks with the copy's barcode (step 2)", () => {
  expect(putBackQuestion("B000123")).toBe("Put copy B000123 back?");
});

test("Withdraw sends POST .../withdrawn, and Put back sends DELETE .../withdrawn, each with its line (step 2)", async () => {
  const noContent = {
    data: undefined,
    error: undefined,
    response: new Response(null, { status: 204 }),
  };
  client.POST.mockResolvedValue(noContent);
  client.DELETE.mockResolvedValue(noContent);
  const sent = [
    "/api/v1/titles/{id}/copies/{copyId}/withdrawn",
    { params: { path: { id: "42", copyId: "17" } } },
  ];

  expect(await statusChangeCalls.withdraw("42", "17")).toEqual({
    ok: true,
    data: undefined,
  });
  expect(client.POST.mock.calls).toEqual([sent]);
  expect(client.DELETE).not.toHaveBeenCalled();
  expect(statusChangeLines.withdraw).toBe("Withdrawing the copy…");

  expect(await statusChangeCalls["put-back"]("42", "17")).toEqual({
    ok: true,
    data: undefined,
  });
  expect(client.DELETE.mock.calls).toEqual([sent]);
  expect(client.POST).toHaveBeenCalledTimes(1);
  expect(statusChangeLines["put-back"]).toBe("Putting the copy back…");
});

test("a refusal to withdraw a reserved copy shows the backend's text (step 3)", async () => {
  const body = {
    title: "Copy reserved",
    detail:
      "This copy is reserved for a patron. Withdraw it after the reservation is collected or cancelled.",
    code: "titles.copy_set_aside",
  };
  client.POST.mockResolvedValue({
    error: body,
    response: new Response(JSON.stringify(body), {
      status: 409,
      headers: { "Content-Type": "application/problem+json" },
    }),
  });

  const view = lostChangeView(await statusChangeCalls.withdraw("42", "17"));
  const html = renderToStaticMarkup(createElement(LostChangePanel, { view }));

  expect(view.kind).toBe("refused");
  expect(html).toContain(body.detail);
  expect(html).not.toContain("may not have been saved");
});

test.each(["withdraw", "put-back"] as const)(
  "no usable answer to %s is followed by the line that the change may not have been saved (step 4)",
  async (change) => {
    client.POST.mockRejectedValue(new TypeError("Failed to fetch"));
    client.DELETE.mockRejectedValue(new TypeError("Failed to fetch"));

    const view = lostChangeView(await statusChangeCalls[change]("42", "17"));
    const html = renderToStaticMarkup(createElement(LostChangePanel, { view }));

    expect(view).toEqual({ kind: "unknown", failure: noAnswer });
    // The renderer writes the apostrophe as &#x27;.
    expect(html).toContain(
      "The change may not have been saved. The table now shows the copy&#x27;s current status.",
    );
  },
);
