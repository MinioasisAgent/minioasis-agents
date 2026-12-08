- **Access:** Level 1
- **Last Updated:** 2026-12-08

# 005 — Instant form checks

- **Status:** built
- **Size:** small — the change is in the frontend only; the backend keeps every check it has, so no wrong value can reach Koha through this change.
- **Changes data in Koha:** no
- **Related:** `docs/briefs/003-add-member.md` (part 2, steps 2 and 3) and `docs/briefs/004-manage-member-types.md` (part 2, steps 3 and 7), whose wording this pull request changes to point here.

## 1. Goal

Staff see every problem in a form at once, right after they choose the form's button, and no button is ever shown greyed out, so that a form never makes staff fix one problem, send again, and only then learn of the next one.

## 2. What staff do and see

1. **Nothing is greyed out.** On the add member page and the member types page, every button ("Add member", "Add member type", "Change", "Add", "Save", "Close", "Try again") and every field, the member type and group lists included, always looks available. No control uses the HTML `disabled` attribute or a greyed-out style. What a press does while a form waits for an answer is step 6.
2. **The add member form.** Staff choose "Add member". The page checks every field of the form at once, as part 3 lists. If one or more fields fail, the page sends nothing; it shows each field's message directly below that field, all at the same time, marks each of those fields as invalid (`aria-invalid`), and gives the keyboard focus to the first of them in the order of the form.
3. **The member type form** (add and change). Staff choose "Add" or "Save". The page checks every field of the form at once, as part 3 lists, and shows the result as step 2 describes.
4. **After the first press.** Once staff have pressed the form's button, the whole form is checked again on every change, including a change that the form makes itself (such as Expiry Date set from the member type, brief 004, part 2, step 10), and each message appears or disappears at once. Before the first press, no field shows a message.
5. **The member type and group lists are not there.** On the add member page, the two lists may still be on their way from Koha, or may have failed to load (brief 003, part 2, step 2), when staff choose "Add member". Until they arrive, the two lists hold only their placeholder. The member type and the group then count as empty and show "This field is required.", together with the other messages. When the lists arrive, staff choose from them.
6. **While Minioasis waits for an answer.** After a form was sent, it waits for the answer, which can take several seconds (brief 003, part 3; brief 004, part 3). While it waits:
   - a line beside the button says what is happening: "Adding the member…" on the add member form, "Saving…" on the member type form;
   - a further press of the form's button does nothing, so that one press is one request;
   - the fields cannot be changed (they are read-only, with their normal look), so that what is on screen is what was sent;
   - the member type form stays open: "Close" and Escape do nothing until the answer arrives, so that a failure panel of brief 004, part 2, steps 6 and 9, is always seen.
7. **Change while the member type list is loaded again.** After a save, the list is loaded again and the old rows stay on screen. If staff choose "Change" on a row before the fresh list has arrived, the form opens as soon as it has arrived, filled with that type's fresh values. If staff press several buttons before it arrives, the last press counts. If the reload fails, no form opens and the failure shows as brief 004, part 2, step 2, describes. "Add member type" opens its form at once, and cancels a waiting "Change".
8. **The backend still refuses a value.** If the backend answers that a field is not valid, the page shows it as brief 003, part 2, step 5, and brief 004, part 2, steps 5 and 9, describe. With the checks of part 3 this should be rare.

## 3. The API and the rules

No route, field, status, or error code changes. The backend keeps every check of brief 003, part 3, and brief 004, part 3, and remains the one owner of these rules; the frontend repeats the checks below only to show them at once.

**Add member form** (the messages are those of brief 003, part 3, unless a field is empty). White space around a text field is ignored, as in the backend.

| Field | Check in the frontend | Message |
| --- | --- | --- |
| First name, Last name, Date Enrolled, Expiry Date, Member type, Group, Gender, IC, Mobile | not empty | "This field is required." |
| Expiry Date | later than Date Enrolled, when both are filled in | "Expiry Date must be a valid date later than Date Enrolled." |
| IC | after every space and hyphen is removed, 1 to 32 characters, each an ASCII letter or digit | "The IC must have from 1 to 32 letters and digits." |
| Email | when filled in: no white space, and exactly one `@`, which is neither the first nor the last character | "The email must be a valid email address." |
| Note | when filled in: no `<` and no `>` | "The note must have at most 1000 characters and must not contain < or >." |
| Mobile | at most 32 characters | "The mobile number must have from 1 to 32 characters." |

**Member type form** (the messages are those of brief 004, part 3, unless a field is empty). Every field of the form is required, as today. White space around Name is ignored, so a name of spaces only is empty.

| Field | Check in the frontend | Message |
| --- | --- | --- |
| Every field | not empty; a number field whose content the browser does not read as a number counts as empty | "This field is required." |
| Book limit, Membership (months), Loan days, Renewals, Renewal days | a whole number, judged by value (so `3.0` is whole), in the range of brief 004, part 3 | that field's message in brief 004, part 3 |
| Enrolment fee, Fine per day | an amount in the range of brief 004, part 3, with at most two decimal places, judged on the text that staff typed, never with floating-point arithmetic (`1.15` and `0.07` are valid) | that field's message in brief 004, part 3 |

The other length limits (255, 1000, 50 characters and the like) are not repeated in the frontend: no staff member types that much, and the backend refuses it (step 8). The mobile number's limit of 32 is repeated, because two numbers with a remark can reach it.

## 4. Decisions

| Decision | Instead of | Why, and the consequence |
| --- | --- | --- |
| The frontend repeats the format checks of part 3; the backend keeps them all. | Only the backend checks, and answers with the first failure (today). | tundx, 2026-12-08: one message at a time is poor usability, and basic checks must feel instant. The backend answers with one field (brief 003, decision on Problem Details), so only the frontend can show every problem at once. The consequence is that these checks exist twice; a change to one of them must change both, and a test in each component holds its copy. `CLAUDE.md` keeps library rules out of the frontend; these are input formats, not library rules, and the backend still decides. |
| No button is ever disabled; a press while an answer is awaited is ignored. | A disabled, greyed-out button. | tundx, 2026-12-08: no greyed-out button. Ignoring the press keeps one press to one request. Even if a second add were sent, Koha refuses a second member with the same IC (brief 003, decisions). |
| "Change" pressed during a reload waits for the fresh row. | Open the form with the old row's values. | The change form sends all five limits, so old values could overwrite a change that the reload is about to show. |
| Length limits, except the mobile number's, are not repeated in the frontend. | Repeat them. | No staff member reaches them; `CLAUDE.md`, section 2, asks for no code for input that only a hand-made request sends. |
| The member type form cannot be closed while it waits for an answer, and says "Saving…". | Let it close. | An add or change makes two or three calls to Koha; if the form closed, staff would never see "may have been saved in part". The line says why "Close" does nothing for those seconds. |

## Acceptance

<Added at transfer.>
