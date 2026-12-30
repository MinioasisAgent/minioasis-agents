import {
  EditIcon,
  FoundIcon,
  LostIcon,
  PutBackIcon,
  RemoveIcon,
  RepairedIcon,
  WithdrawnIcon,
  type ColourIcon,
} from "@/components/ColourIcons";

/**
 * The menu "Action" of a copy's row (brief 055, part 2, step 1). The backend
 * decides whether a copy may change; this module only chooses which actions
 * the menu offers.
 */
export type CopyAction =
  | "edit"
  | "mark-lost"
  | "found"
  | "repaired"
  | "withdraw"
  | "put-back"
  | "remove";

export const copyActionLabels: Readonly<Record<CopyAction, string>> = {
  edit: "Edit",
  "mark-lost": "Mark lost",
  found: "Found",
  repaired: "Repaired",
  withdraw: "Withdraw",
  "put-back": "Put back",
  remove: "Remove",
};

export const copyActionIcons: Readonly<Record<CopyAction, ColourIcon>> = {
  edit: EditIcon,
  "mark-lost": LostIcon,
  found: FoundIcon,
  repaired: RepairedIcon,
  withdraw: WithdrawnIcon,
  "put-back": PutBackIcon,
  remove: RemoveIcon,
};

/**
 * The actions that the menu of a copy with the statuses `status` offers, in
 * the menu's order. A copy that is on hold still has "Withdraw": the backend
 * refuses it, and staff see why. A copy on loan has no "Mark lost": staff
 * open its borrower's page and press "Lost" there (brief 027, decision 7).
 */
export function copyActions(status: readonly string[]): CopyAction[] {
  const checkedOut = status.includes("checked_out");
  const lost = status.includes("lost");
  const withdrawn = status.includes("withdrawn");

  const actions: CopyAction[] = ["edit"];
  if (!checkedOut) {
    actions.push(lost ? "found" : "mark-lost");
  }
  if (status.includes("damaged")) {
    actions.push("repaired");
  }
  if (withdrawn) {
    actions.push("put-back");
  } else if (!checkedOut) {
    actions.push("withdraw");
  }
  actions.push("remove");
  return actions;
}

/** The question before a copy is withdrawn (step 2). */
export function withdrawQuestion(barcode: string): string {
  return `Withdraw copy ${barcode}? It can no longer be checked out or reserved.`;
}

/** The question before a withdrawn copy is put back (step 2). */
export function putBackQuestion(barcode: string): string {
  return `Put copy ${barcode} back?`;
}
