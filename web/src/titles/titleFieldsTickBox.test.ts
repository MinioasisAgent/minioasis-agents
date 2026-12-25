import {
  Children,
  isValidElement,
  type ChangeEvent,
  type ComponentProps,
  type ReactNode,
} from "react";
import { expect, test } from "vitest";
import { TitleFields, titleFieldKit } from "./TitleFields";
import { emptyTitleForm, type TitleFormValues } from "./titleForm";

/**
 * The tick boxes beside ISBN and Author (brief 032, part 2, steps 2 and 9).
 * The server renderer runs no event, so the test finds each tick box in what
 * TitleFields returns and calls its change handler itself.
 */

function inputsIn(node: ReactNode): ComponentProps<"input">[] {
  return Children.toArray(node).flatMap((child) => {
    if (!isValidElement<ComponentProps<"input">>(child)) {
      return [];
    }
    return child.type === "input"
      ? [child.props]
      : inputsIn(child.props.children);
  });
}

/** The form's values after staff tick or untick the box of `field`. */
function afterTick(
  start: TitleFormValues,
  field: "noIsbn" | "noAuthor",
  checked: boolean,
): TitleFormValues {
  let values = start;
  const form = TitleFields({
    kit: titleFieldKit({
      formId: "form",
      problems: {},
      invalidField: undefined,
      controls: { current: {} },
    }),
    values,
    sending: false,
    materialTypes: [],
    languages: [],
    bindings: [],
    onChange: (changed, value) => {
      values = { ...values, [changed]: value };
    },
  });
  const box = inputsIn(form).find((props) => props.id === `form-${field}`);
  expect(box?.type).toBe("checkbox");
  box?.onChange?.({ target: { checked } } as ChangeEvent<HTMLInputElement>);
  return values;
}

test("ticking a box empties its own field only, and unticking it changes only the box", () => {
  const typed = {
    ...emptyTitleForm(),
    isbn: "9789570812343",
    author: "羅智成",
  };

  const noAuthor = afterTick(typed, "noAuthor", true);
  expect(noAuthor).toEqual({ ...typed, author: "", noAuthor: true });
  expect(afterTick(noAuthor, "noAuthor", false)).toEqual({
    ...typed,
    author: "",
  });
  expect(afterTick(typed, "noIsbn", true)).toEqual({
    ...typed,
    isbn: "",
    noIsbn: true,
  });
});
