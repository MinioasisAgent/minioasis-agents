import { useId, type ReactNode } from "react";
import type { Failure } from "@/api/failure";
import { LoadFailure } from "@/components/LoadFailure";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import {
  NativeSelect,
  NativeSelectOption,
} from "@/components/ui/native-select";
import type { AdvancedForm } from "@/lib/searchQuery";
import { dash } from "@/patrons/display";

/** One choice of a list box: the value that the request sends, and the name that staff see. */
export interface BoxChoice {
  id: string;
  name: string;
}

/**
 * One box of the form (brief 025, part 2, step 6), named by the field of the
 * API's request that it fills. A list box first offers its empty choice,
 * which leaves it not filled and is named `emptyName`, or "—". A pair of
 * dates is a "from" box and a "to" box under one label. A checkbox holds
 * `ticked` when it is ticked and is empty, so not filled, when it is not
 * (brief 042, part 2, step 3).
 */
export type AdvancedBox =
  | { kind: "text"; box: string; label: string }
  | {
      kind: "list";
      box: string;
      label: string;
      choices: readonly BoxChoice[];
      emptyName?: string;
    }
  | { kind: "dates"; from: string; to: string; label: string }
  | { kind: "check"; box: string; label: string };

/** The value of a ticked checkbox in the form. */
export const ticked = "true";

/**
 * The advanced search that replaces a list's simple field (brief 025, part 2,
 * steps 4 to 7). Enter in a box and "Search" both search; "Clear" empties
 * every box; "Simple search" closes the form. `refusal` is the backend's
 * refusal of the last search, shown below the form as the simple field shows
 * it. `listsFailure` is a failure to load the lists of the list boxes, whose
 * "Try again" loads them again; meanwhile those boxes offer only their
 * empty choice.
 * `beside` follows the buttons, such as the total and the order of the list.
 */
export function AdvancedSearchForm({
  boxes,
  form,
  autoFocus = false,
  refusal,
  listsFailure,
  onListsTryAgain,
  beside,
  onBoxChange,
  onSearch,
  onClear,
  onSimpleSearch,
}: {
  boxes: readonly AdvancedBox[];
  form: AdvancedForm;
  autoFocus?: boolean;
  refusal: (Failure & { kind: "problem" }) | undefined;
  listsFailure: Failure | undefined;
  onListsTryAgain: () => void;
  beside?: ReactNode;
  onBoxChange: (box: string, value: string) => void;
  onSearch: () => void;
  onClear: () => void;
  onSimpleSearch: () => void;
}) {
  const formId = useId();
  const value = (box: string) => form[box] ?? "";

  return (
    <form
      noValidate
      className="flex flex-col gap-3"
      onSubmit={(event) => {
        event.preventDefault();
        onSearch();
      }}
    >
      {listsFailure !== undefined && (
        <LoadFailure failure={listsFailure} onTryAgain={onListsTryAgain} />
      )}
      <div className="grid grid-cols-[repeat(auto-fill,minmax(190px,1fr))] items-start gap-x-6 gap-y-2.5">
        {boxes.map((box, index) => {
          const first = autoFocus && index === 0;
          switch (box.kind) {
            case "text":
              return (
                <div key={box.box} className="flex flex-col gap-1.5">
                  <Label htmlFor={`${formId}-${box.box}`}>{box.label}</Label>
                  <Input
                    id={`${formId}-${box.box}`}
                    type="text"
                    autoComplete="off"
                    autoFocus={first}
                    value={value(box.box)}
                    onChange={(event) => {
                      onBoxChange(box.box, event.target.value);
                    }}
                  />
                </div>
              );
            case "list":
              return (
                <div key={box.box} className="flex flex-col gap-1.5">
                  <Label htmlFor={`${formId}-${box.box}`}>{box.label}</Label>
                  <NativeSelect
                    id={`${formId}-${box.box}`}
                    autoFocus={first}
                    value={value(box.box)}
                    onChange={(event) => {
                      onBoxChange(box.box, event.target.value);
                    }}
                  >
                    <NativeSelectOption value="">
                      {box.emptyName ?? dash}
                    </NativeSelectOption>
                    {box.choices.map((choice) => (
                      <NativeSelectOption key={choice.id} value={choice.id}>
                        {choice.name}
                      </NativeSelectOption>
                    ))}
                  </NativeSelect>
                </div>
              );
            case "dates":
              return (
                <DatesBox
                  key={box.from}
                  box={box}
                  autoFocus={first}
                  from={value(box.from)}
                  to={value(box.to)}
                  onBoxChange={onBoxChange}
                />
              );
            case "check":
              return (
                <label
                  key={box.box}
                  className="flex h-9 items-center gap-2 self-end text-body"
                >
                  <input
                    type="checkbox"
                    className="size-4 accent-primary"
                    autoFocus={first}
                    checked={value(box.box) === ticked}
                    onChange={(event) => {
                      onBoxChange(box.box, event.target.checked ? ticked : "");
                    }}
                  />
                  {box.label}
                </label>
              );
          }
        })}
      </div>
      <div className="flex flex-wrap items-center gap-x-4 gap-y-1">
        <div className="flex gap-2">
          <Button type="submit">Search</Button>
          <Button type="button" variant="outline" onClick={onClear}>
            Clear
          </Button>
          <Button type="button" variant="outline" onClick={onSimpleSearch}>
            Simple search
          </Button>
        </div>
        {beside}
      </div>
      {refusal !== undefined && (
        <p className="text-small text-destructive">
          <span className="font-medium">{refusal.title}</span>
          {refusal.detail !== undefined && ` ${refusal.detail}`}
        </p>
      )}
    </form>
  );
}

/** A pair of date boxes, "from" and "to", under the field's label (step 6). */
function DatesBox({
  box,
  autoFocus,
  from,
  to,
  onBoxChange,
}: {
  box: Extract<AdvancedBox, { kind: "dates" }>;
  autoFocus: boolean;
  from: string;
  to: string;
  onBoxChange: (box: string, value: string) => void;
}) {
  const labelId = useId();
  return (
    <div
      role="group"
      aria-labelledby={labelId}
      className="col-span-2 flex flex-col gap-1.5"
    >
      <span id={labelId} className="text-label">
        {box.label}
      </span>
      <div className="flex items-center gap-2">
        <Input
          type="date"
          aria-label={`${box.label} from`}
          autoFocus={autoFocus}
          value={from}
          onChange={(event) => {
            onBoxChange(box.from, event.target.value);
          }}
        />
        <span className="text-body text-muted-foreground">to</span>
        <Input
          type="date"
          aria-label={`${box.label} to`}
          value={to}
          onChange={(event) => {
            onBoxChange(box.to, event.target.value);
          }}
        />
      </div>
    </div>
  );
}
