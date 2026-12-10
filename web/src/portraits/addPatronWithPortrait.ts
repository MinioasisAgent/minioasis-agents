import type { Outcome } from "@/api/settle";
import type { AddedPatron, NewPatron } from "@/patrons/answers";
import type { Preparation, PreparedPhoto } from "@/photos/preparePhoto";

/**
 * The save of Add patron with an optional portrait (brief 018, part 2,
 * steps 4, 5, and 9). The browser sends the patron as brief 003 says. Only
 * when Koha has saved the patron does it upload the portrait. A failed
 * upload does not undo the add: the patron's page then says that the
 * portrait was not saved. When the add fails or its answer is lost, nothing
 * is uploaded, and the form shows the failure as before.
 */

/** The two writes of the save, replaced in tests. */
export interface AddPatronCalls {
  addPatron: (patron: NewPatron) => Promise<Outcome<AddedPatron>>;
  putPortrait: (
    patronId: string,
    photo: PreparedPhoto,
  ) => Promise<Outcome<undefined>>;
}

/** The answer to the add, and whether a chosen portrait was not saved. */
export interface PatronAddedWithPortrait {
  patron: AddedPatron;
  portraitNotSaved: boolean;
}

/**
 * Sends the patron, then the portrait. `portrait` is the preparation of the
 * chosen photo, which may still run, or `undefined` when staff chose none.
 */
export async function addPatronWithPortrait(
  calls: AddPatronCalls,
  patron: NewPatron,
  portrait: Promise<Preparation> | undefined,
): Promise<Outcome<PatronAddedWithPortrait>> {
  const added = await calls.addPatron(patron);
  if (!added.ok) {
    return added;
  }

  let portraitNotSaved = false;
  if (portrait !== undefined) {
    // A photo that the browser could not prepare counts as not saved.
    const preparation = await portrait;
    portraitNotSaved =
      !preparation.ok ||
      !(await calls.putPortrait(added.data.id, preparation.photo)).ok;
  }
  return { ok: true, data: { patron: added.data, portraitNotSaved } };
}
