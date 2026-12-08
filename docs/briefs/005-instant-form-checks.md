- **Access:** Level 1
- **Last Updated:** 2026-12-08

# 005 — Instant form checks

- **Status:** draft
- **Size:** small — the change is in the frontend only; the backend keeps every check it has, so no wrong value can reach Koha through this change.
- **Changes data in Koha:** no
- **Related:** `docs/briefs/003-add-member.md` (part 2, steps 2 and 3) and `docs/briefs/004-manage-member-types.md` (part 2, steps 3 and 7), whose wording this pull request changes to point here.

## 1. Goal

Staff see every problem in a form at once, right after they choose the form's button, and no button is ever shown greyed out, so that a form never makes staff fix one problem, send again, and only then learn of the next one.

## 2. What staff do and see

1. **No button is greyed out.** On the add member page and the member types page, every button ("Add member", "Add member type", "Change", "Add", "Save", "Close", "Try again") always looks and behaves as available. No button uses the HTML `disabled` attribute or a greyed-out style.
2. **The add member form.** Staff choose "Add member". The page checks every field of the form at once, as part 3 lists. If one or more fields fail, the page sends nothing; it shows each field's message directly below that field, all at the same time, marks each of those fields as invalid (`aria-invalid`), and gives the keyboard focus to the first of them in the order of the form.
3. **The member type form** (add and change). Staff choose "Add" or "Save". The page checks every field of the form at once, as part 3 lists, and shows the result as step 2 describes.
4. **After the first check.** Once a form has shown its messages, each field is checked again whenever staff change it, and its message appears or disappears at once. A field that staff have not yet reached before the first press shows no message.
5. **The member type and group lists are not there yet.** On the add member page, the two lists may still be on their way from Koha when staff choose "Add member". The member type and the group then count as empty and show "This field is required.", together with the other messages. When the lists arrive, staff choose from them.
6. **While Minioasis waits for an answer.** After a form was sent, a further press of its button does nothing until the answer arrives, so that one press is one request. The button keeps its normal look. The add member page keeps the line "Adding the member…" beside the button while it waits, because an add can take several seconds (brief 003, part 3). The fields stay as they are and are not greyed out.
7. **Change while the member type list is loaded again.** After a save, the list is loaded again and the old rows stay on screen. If staff choose "Change" on a row before the fresh list has arrived, the form opens as soon as it has arrived, filled with that type's fresh values. "Add member type" opens its form at once.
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

**Member type form** (the messages are those of brief 004, part 3, unless a field is empty). Every field of the form is required, as today.

| Field | Check in the frontend | Message |
| --- | --- | --- |
| Every field | not empty; a number field whose content the browser does not read as a number counts as empty | "This field is required." |
| Book limit, Membership (months), Loan days, Renewals, Renewal days | a whole number in the range of brief 004, part 3 | that field's message in brief 004, part 3 |
| Enrolment fee, Fine per day | an amount in the range of brief 004, part 3, with at most two decimal places | that field's message in brief 004, part 3 |

The length limits (255, 1000, 50 characters and the like) are not repeated in the frontend: no staff member types names that long, and the backend refuses them.

## 4. Decisions

| Decision | Instead of | Why, and the consequence |
| --- | --- | --- |
| The frontend repeats the format checks of part 3; the backend keeps them all. | Only the backend checks, and answers with the first failure (today). | tundx, 2026-12-08: one message at a time is poor usability, and basic checks must feel instant. The backend answers with one field (brief 003, decision on Problem Details), so only the frontend can show every problem at once. The consequence is that these checks exist twice; a change to one of them must change both, and a test in each component holds its copy. `CLAUDE.md` keeps library rules out of the frontend; these are input formats, not library rules, and the backend still decides. |
| No button is ever disabled; a press while an answer is awaited is ignored. | A disabled, greyed-out button. | tundx, 2026-12-08: no greyed-out button. Ignoring the press keeps one press to one request. Even if a second add were sent, Koha refuses a second member with the same IC (brief 003, decisions). |
| "Change" pressed during a reload waits for the fresh row. | Open the form with the old row's values. | The change form sends all five limits, so old values could overwrite a change that the reload is about to show. |
| Length limits are not repeated in the frontend. | Repeat them. | No staff member reaches them; `CLAUDE.md`, section 2, asks for no code for input that only a hand-made request sends. |

## Acceptance

<Added at transfer.>
