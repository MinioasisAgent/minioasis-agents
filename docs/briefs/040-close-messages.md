- **Access:** Level 1
- **Last Updated:** 2026-12-19

# 040 — A close button on every message panel

- **Status:** draft
- **Size:** small. The feature changes only the frontend's shared message panels. It adds no route, changes no data in Koha, and changes no rule of the backend.
- **Changes data in Koha:** no
- **Related:** It changes how every message panel of the earlier briefs can disappear. It changes no text, no step that leads to a panel, and no "Try again" button.

## 1. Goal

Staff can close any message panel with a cross (×), so that a message they have read no longer takes space on the page.

## 2. What staff do and see

1. **Every message panel has a cross.** A message panel is a box with a border that tells staff something: a red panel for a failure or a refusal, a yellow panel for a warning, a green panel for a success, and the notice "Your sign-in has ended". The cross sits in the top right corner of the panel.
2. **The cross closes the whole panel,** with every line inside it, such as a trace identifier or an extra instruction. Nothing else changes: no request is sent, and the page keeps its other content.
3. **A button next to the panel stays.** Where a panel has a "Try again" or "Reload page" button beside it, closing the panel leaves that button, so that staff can still try again.
4. **A panel inside a dialog** closes alone. The dialog stays open, and the form in it keeps what staff entered.
5. **A closed panel comes back only with a new message.** When staff repeat the action and it fails, refuses, warns, or succeeds again, the panel shows again, even when its text is the same as before.
6. **Keyboard.** The cross is a button that staff reach with Tab and press with Enter or Space. Its accessible name is "Close message". After a close, the keyboard focus moves to a sensible place on the page, never to the page body (decision 3).
7. **Not changed:** the one-line red message under or beside a form field, such as a field check (`FE-007`) or "This file is not a photo" next to the photo buttons, has no cross (decision 2).

## 3. The API and the rules

The API does not change, and the backend does not change.

**Rules the backend enforces:** none.

## 4. Decisions

1. **Which panels have a cross.** tundx asked on 2026-12-19 for a cross on every error. Every panel has one: red, yellow, and green. PENDING: tundx's answer on the decision card of 2026-12-19; this is the recommended answer. Reason: every panel stays until staff leave the page, whatever its colour, and one rule is easier for staff to learn. Consequence: the cross belongs in the shared panel component, so that every present and future panel has it.
2. **Field messages have no cross.** Decided by the agent that wrote this brief. A field message disappears as soon as staff correct the field, and it tells staff why the save button is disabled. Closing it would hide the reason while the problem stays.
3. **Where the focus goes after a close** is the coder's choice, because it changes nothing outside the frontend. It must stay on the page, for example on the control that started the action or on the page's main heading.
4. **No keyboard shortcut.** Escape is not bound to a panel, because in a dialog Escape already closes the dialog.
5. **Tests** (`FE-006`). The frontend owns the closing, so one test of the shared component shows that the cross hides the panel, and that a new message shows the panel again.
