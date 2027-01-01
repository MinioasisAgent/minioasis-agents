import type { ReactElement } from "react";

/**
 * A screen that a test can use as staff do: it runs the effects of the
 * screen's components, keeps their state, and lets a test read the texts,
 * press buttons, and type. The server renderer, which the other tests use,
 * does neither, and no package that gives Vitest a browser is approved
 * (FE-001).
 *
 * A test replaces React's hooks with `hooks`, and the parts that need a
 * browser with those of `screenParts.ts`:
 *
 *     vi.mock("react", async (importActual) => ({
 *       ...(await importActual<typeof import("react")>()),
 *       ...(await import("@/test/screen")).hooks,
 *     }));
 *
 * A component of a package, such as Base UI's button, is not run: it is drawn
 * as an element with its properties. What staff really see is checked in a
 * browser (`docs/process.md`, section 4).
 */

/** One element of the drawn screen. */
export interface Drawn {
  type: string;
  props: Record<string, unknown>;
  children: (Drawn | string)[];
}

/** One component on the screen, with what its hooks keep. */
interface Instance {
  component: unknown;
  slots: unknown[];
}

interface EffectSlot {
  deps: readonly unknown[] | undefined;
  cleanup: unknown;
}

let current: { instance: Instance; next: number; path: string } | undefined;
let changed = false;
let effects: (() => void)[] = [];

/** What the running component's next hook keeps; `first` makes it on the first run. */
function slot<T>(first: () => T): { get: () => T; set: (value: T) => void } {
  if (current === undefined) {
    throw new Error("A hook ran outside a component.");
  }
  const { slots } = current.instance;
  const index = current.next++;
  if (index >= slots.length) {
    slots.push(first());
  }
  return {
    get: () => slots[index] as T,
    set: (value) => {
      slots[index] = value;
    },
  };
}

function sameDeps(
  a: readonly unknown[] | undefined,
  b: readonly unknown[] | undefined,
): boolean {
  return (
    a !== undefined &&
    b !== undefined &&
    a.length === b.length &&
    a.every((each, index) => Object.is(each, b[index]))
  );
}

function useReducer<State, Action>(
  reduce: (state: State, action: Action) => State,
  first: State,
): [State, (action: Action) => void] {
  const kept = slot(() => {
    const own = {
      state: first,
      dispatch: (action: Action) => {
        const state = reduce(own.state, action);
        if (!Object.is(state, own.state)) {
          own.state = state;
          changed = true;
        }
      },
    };
    return own;
  }).get();
  return [kept.state, kept.dispatch];
}

function useState<State>(
  first?: State | (() => State),
): [State, (next: State | ((state: State) => State)) => void] {
  const start = slot(() =>
    typeof first === "function" ? (first as () => State)() : first,
  ).get() as State;
  return useReducer<State, State | ((state: State) => State)>(
    (state, next) =>
      typeof next === "function"
        ? (next as (state: State) => State)(state)
        : next,
    start,
  );
}

function useMemo<T>(make: () => T, deps?: readonly unknown[]): T {
  const kept = slot(() => ({ value: make(), deps }));
  if (!sameDeps(kept.get().deps, deps)) {
    kept.set({ value: make(), deps });
  }
  return kept.get().value;
}

function useEffect(run: () => unknown, deps?: readonly unknown[]): void {
  const kept = slot<EffectSlot | undefined>(() => undefined);
  const last = kept.get();
  if (last !== undefined && sameDeps(last.deps, deps)) {
    return;
  }
  effects.push(() => {
    cleanUp(kept.get());
    kept.set({ deps, cleanup: run() });
  });
}

function cleanUp(kept: unknown): void {
  if (typeof kept === "object" && kept !== null && "cleanup" in kept) {
    const { cleanup } = kept;
    if (typeof cleanup === "function") {
      (cleanup as () => void)();
    }
  }
}

/** The hooks that the screens use, in place of React's own. */
export const hooks = {
  useReducer,
  useState,
  useMemo,
  useCallback: <T>(callback: T, deps?: readonly unknown[]): T =>
    useMemo(() => callback, deps),
  useRef: <T>(first: T): { current: T } =>
    slot(() => ({ current: first })).get(),
  useEffect,
  useLayoutEffect: useEffect,
  useId: (): string => {
    const path = current?.path ?? "";
    return slot(() => `${path}#${String(current?.next)}`).get();
  },
};

const isElement = (node: object): node is ReactElement => "props" in node;

/** The screen that `element` draws. Each test opens its own. */
export function openScreen(element: ReactElement) {
  const instances = new Map<string, Instance>();
  let drawn: (Drawn | string)[] = [];

  function draw(
    node: unknown,
    path: string,
    seen: Set<string>,
  ): (Drawn | string)[] {
    if (node === null || node === undefined || typeof node === "boolean") {
      return [];
    }
    if (typeof node === "string" || typeof node === "number") {
      return [String(node)];
    }
    if (Array.isArray(node)) {
      return node.flatMap((each: unknown, index) => {
        const key =
          typeof each === "object" &&
          each !== null &&
          isElement(each) &&
          each.key !== null
            ? `key ${each.key}`
            : String(index);
        return draw(each, `${path}/${key}`, seen);
      });
    }
    if (typeof node !== "object" || !isElement(node)) {
      throw new Error("The screen holds something that is not an element.");
    }
    const props = node.props as Record<string, unknown>;
    // Another key makes another component of the same place.
    const place = `${path}<${node.key ?? ""}>`;
    if (typeof node.type === "function") {
      let instance = instances.get(place);
      if (instance?.component !== node.type) {
        instance?.slots.forEach(cleanUp);
        instance = { component: node.type, slots: [] };
        instances.set(place, instance);
      }
      seen.add(place);
      const outer = current;
      current = { instance, next: 0, path: place };
      const result = (node.type as (props: unknown) => unknown)(props);
      current = outer;
      return draw(result, `${place}.`, seen);
    }
    const children = draw(props["children"], `${place}.`, seen);
    if ((node.type as unknown) === Symbol.for("react.fragment")) {
      return children;
    }
    // A component of a package has the name of the part that it stands for.
    const name = props["data-slot"];
    const type =
      typeof node.type === "string"
        ? node.type
        : typeof name === "string"
          ? name
          : "component";
    return [{ type, props, children }];
  }

  /** Draws the screen again until nothing changes, and runs its effects each time. */
  function update() {
    for (let round = 0; round < 50; round += 1) {
      changed = false;
      effects = [];
      const seen = new Set<string>();
      drawn = draw(element, "", seen);
      for (const [place, instance] of instances) {
        if (!seen.has(place)) {
          instance.slots.forEach(cleanUp);
          instances.delete(place);
        }
      }
      for (const effect of effects) {
        effect();
      }
      // An effect or a state change draws the screen once more.
      if (!(changed as boolean)) {
        return;
      }
    }
    throw new Error("The screen never stops changing.");
  }

  function all(
    wanted: (each: Drawn) => boolean,
    inside: (Drawn | string)[] = drawn,
  ): Drawn[] {
    return inside.flatMap((each) =>
      typeof each === "string"
        ? []
        : [...(wanted(each) ? [each] : []), ...all(wanted, each.children)],
    );
  }

  function one(found: Drawn[], what: string): Drawn {
    const [first, second] = found;
    if (first === undefined || second !== undefined) {
      throw new Error(`The screen has ${String(found.length)} times ${what}.`);
    }
    return first;
  }

  const isButton = (each: Drawn) => each.type === "button";
  const field = (label: string): Drawn => {
    const { props } = one(
      all((each) => each.type === "label" && textOf(each).startsWith(label)),
      `the label ${label}`,
    );
    return one(
      all((each) => each.props["id"] === props["htmlFor"]),
      `the field ${label}`,
    );
  };

  /** Calls a handler of an element, as the browser would, and draws the screen again. */
  function call(element: Drawn, handler: string, event: object) {
    const run = element.props[handler];
    if (typeof run !== "function") {
      throw new Error(`The element has no ${handler}.`);
    }
    (run as (event: object) => void)(event);
    update();
  }

  update();

  return {
    /** All text of the screen. */
    text: () => drawn.map(textOf).join(" "),
    all,
    /** The texts of the buttons, in the order of the screen. */
    buttons: () => all(isButton).map(textOf),
    /** The field that the label `label` names. */
    field,
    /** The rows of the table `index`, counted from 0, without its headings. */
    rows: (index: number): Drawn[] => {
      const table = all((each) => each.type === "table")[index];
      if (table === undefined) {
        throw new Error(`The screen has no table ${String(index)}.`);
      }
      return all((each) => each.type === "tr", table.children);
    },
    /** Presses the one button with the text `label`, inside `inside` when given. A disabled button does nothing. */
    press(label: string, inside?: Drawn) {
      const button = one(
        all(
          (each) => isButton(each) && textOf(each) === label,
          inside === undefined ? drawn : [inside],
        ),
        `the button ${label}`,
      );
      if (button.props["disabled"] === true) {
        return;
      }
      if (button.props["type"] !== "submit") {
        call(button, "onClick", {});
        return;
      }
      const form = all((each) => each.type === "form").find((each) =>
        all((inner) => inner === button, each.children).includes(button),
      );
      if (form === undefined) {
        throw new Error("The submit button is in no form.");
      }
      call(form, "onSubmit", {
        preventDefault: () => undefined,
        stopPropagation: () => undefined,
      });
    },
    /** Replaces the text of the field that the label `label` names. */
    type(label: string, value: string) {
      call(field(label), "onChange", { target: { value } });
    },
    /** Lets every answer that has arrived reach the screen. */
    async settled() {
      for (let round = 0; round < 20; round += 1) {
        await Promise.resolve();
      }
      update();
      for (let round = 0; round < 20; round += 1) {
        await Promise.resolve();
      }
      update();
    },
    /** Leaves the page. */
    close() {
      for (const instance of instances.values()) {
        instance.slots.forEach(cleanUp);
      }
      instances.clear();
    },
  };
}

/** The text of an element, with its children's. */
export function textOf(node: Drawn | string): string {
  return typeof node === "string" ? node : node.children.map(textOf).join("");
}

/** The texts of a table row's cells. */
export function cellsOf(row: Drawn): string[] {
  return row.children.map(textOf);
}
