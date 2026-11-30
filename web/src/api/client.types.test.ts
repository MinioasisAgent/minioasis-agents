import { expectTypeOf, test } from "vitest";
import type { WithoutRequestedWith } from "./client";

// Type-level checks: `npm run build` type-checks this file, and Vitest runs it.

test("X-Requested-With is no longer a parameter that a caller passes", () => {
  type Operation = WithoutRequestedWith<{
    parameters: {
      header: { "X-Requested-With": "XMLHttpRequest" };
      path: { id: string };
    };
  }>;

  expectTypeOf<Operation["parameters"]>().toEqualTypeOf<
    { path: { id: string } } & {
      header?: Omit<
        { "X-Requested-With": "XMLHttpRequest" },
        "X-Requested-With"
      >;
    }
  >();
});

test("another required header stays required", () => {
  type Operation = WithoutRequestedWith<{
    parameters: {
      header: { "X-Requested-With": "XMLHttpRequest"; "If-Match": string };
    };
  }>;

  expectTypeOf<Operation["parameters"]>().toHaveProperty("header");
  expectTypeOf<Operation["parameters"]["header"]>().toEqualTypeOf<
    Omit<
      { "X-Requested-With": "XMLHttpRequest"; "If-Match": string },
      "X-Requested-With"
    >
  >();
  expectTypeOf<
    Operation["parameters"]["header"]["If-Match"]
  >().toEqualTypeOf<string>();
});
