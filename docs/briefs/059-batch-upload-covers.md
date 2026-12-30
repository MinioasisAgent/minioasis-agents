- **Access:** Level 1
- **Last Updated:** 2026-12-30

# 059 — Batch upload of cover photos

- **Status:** built
- **Size:** normal. The feature writes nothing to Koha, so it is not risky. It is not small, because it adds a route, and one run stores many cover photos.
- **Changes data in Koha:** no
- **Changed on 2026-12-29:** the page uses the whole width, the result is shown as four number tiles, and one card shows one title that already has a cover at a time, with both photos side by side (part 2, steps 5 and 6; decision 11). The API and the rules do not change.
- **Changed on 2026-12-30:** the page handles up to four photos at the same time, and never two photos of one title at the same time (part 2, steps 3, 4, 6, and 7; part 3, rules 5 and 9; decision 6). The API does not change.
- **Related briefs:** 012 (cover photo: how the browser prepares a photo, and the routes that store and read a cover), 007 (how the backend finds a copy by its barcode), 052 (links to a title).

## 1. Goal

Staff can upload the cover photos of many titles in one go, so that they do not open each title's page. Each file is named after the barcode of a copy, and Minioasis stores the photo as the cover of that copy's title.

## 2. What staff do and see

A **photo** here is one file that staff chose. A photo's **barcode** is its file name without the extension: the photo `30001.jpg` has the barcode `30001`.

1. **A new sidebar entry,** "Batch upload covers", is the last entry of the group "Catalogue", below "Add title". The page, at `/batch-covers`, has the heading "Batch upload covers", the line "Name each photo after the barcode of a copy, for example 30001.jpg.", and the button "Choose photos".
2. **"Choose photos"** opens the browser's file dialog for JPEG, PNG, and WebP files, and staff can choose many files at once. The page then shows "{N} photos chosen" and the button "Upload". For one photo the text is "1 photo chosen". Choosing again replaces the earlier choice. Choosing photos after a run starts a new batch: the result, the table "Failed photos", and the photos that still wait are removed. Nothing is sent until staff press "Upload".
3. **"Upload"** starts the run. The page handles up to four photos at the same time, and it starts them in the order of the file names. For each photo it:
   1. finds the title of the copy that has the photo's barcode;
   2. reads the title's current cover;
   3. prepares the photo as brief 012, part 2, step 3, describes;
   4. stores the photo as the title's cover, if the title has no cover. If the title already has a cover, the page stores nothing and lets the photo wait for the choice of step 6.

   The page never handles two photos of one title at the same time. When a photo's title is found while an earlier photo of the same title is still in hand, the photo waits until the earlier one is finished, and then goes on with step 2. The earlier photo is therefore stored first, and the later one waits for the choice of step 6.
4. **While the run goes on,** the page shows "Uploading photo {n} of {N}…", where {n} is the number of photos that the page has started, and the numbers of step 5, which grow as each photo is finished. "Choose photos" and "Upload" are disabled. The button "Stop" ends the run after the photos in hand: the page starts no further photo and finishes those that it has started. The photos that were not reached are then counted in the line "Not uploaded: {R}", and the page shows the button "Upload the rest", which continues with them.
5. **The result** stays on the page after the run, in four tiles beside each other, as wide as the page together. Each tile has a label and a large number. A percentage is a share of all {N} photos, with one decimal place.
   - "Photos": {N}.
   - "Uploaded": {U}, in green, followed by "({U%})".
   - "Failed": {F}, in red, followed by "({F%})".
   - "Waiting for your choice": {W}, in amber. Below the number, the small line "Current cover kept: {K}" counts the photos for which staff kept the current cover (step 6).

   Below the tiles, the line "Not uploaded: {R}" shows only after "Stop", while {R} is not 0 (step 4).

   For example: "Photos" 340, "Uploaded" 318 (93.5%), "Failed" 10 (2.9%), "Waiting for your choice" 12.
6. **A title that already has a cover: staff choose, one title at a time.** Under the result, one card with the heading "This title already has a cover" shows one waiting photo. The card is as wide as the page, and it shows only while {W} is not 0.
   - At the top right, the card shows "{i} of {W}" between the buttons "Previous title" and "Next title", which are arrows. They show the waiting photo before or after the one in view, in the order of the file names. After the last photo, "Next title" shows the first one, and before the first, "Previous title" shows the last one.
   - The card shows the title's name as a link to its page (brief 052), and the file name below it. A title that has no name in Koha shows "Title {number}" as the link.
   - The two photos are side by side in the card: "Current cover" on the left, the title's stored standard image, and "New photo" on the right, the standard image that the browser prepared. Each is shown up to 360 pixels wide, and each can be enlarged as brief 012, part 2, step 8, describes.
   - **"Keep current cover"**, below the current cover, stores nothing. The photo counts as "Current cover kept", and the card shows the next waiting photo.
   - **"Use new photo"**, below the new photo, stores the new photo in place of the current cover. While it is stored, the button shows "Saving photo…", and the two buttons, the arrows, and "Keep all current covers" ignore presses. On success the photo counts as "Uploaded", and the card shows the next waiting photo. On failure the card keeps the photo in view, with the last reason of step 7 in red under the photos, and staff can press either button again.
   - **"Keep all current covers"**, at the bottom right of the card, answers every photo that waits at that moment with "Keep current cover".

   Staff may answer while the run goes on. A photo that starts to wait during the run takes its place among the waiting photos in the order of the file names, and the photo in view stays in view, so its number {i} can grow. Two photos of one batch can belong to the same title, for example the barcodes of two copies of it. The first is stored, and the second then waits, with the first as its "Current cover". The table of step 7 is shown whole, without paging.
7. **Failed photos.** Under that card, the table "Failed photos" has the columns "File" and "Reason", one row for each failed photo, in the order of the file names. A failed photo never stops the run. The reasons are:

   | Situation | Reason |
   | --- | --- |
   | The barcode is empty or longer than 32 characters. | "The file name is not a barcode." |
   | No copy has the barcode. | "No copy has this barcode." |
   | The browser cannot read the file. | "This file is not a photo that Minioasis can read." |
   | The photo does not fit under the maximum size (brief 012, part 2, step 3). | "This photo is too detailed to store." |
   | The browser cannot create WebP images, as Safari cannot. | "This browser cannot prepare photos. Use Chrome, Edge, or Firefox." |
   | Minioasis answers with a server failure, or does not answer. | "Minioasis could not handle this photo. Try again." |

   When no run goes on and the table holds a photo with the last reason, the button "Try the failed photos again" shows above the table. It runs those photos again, as step 3 describes, and the numbers follow.
8. **When the staff sign-in ends** during the run, the page reloads, as every page does (`FE-004`). The result and the waiting choices are lost. After signing in again, staff choose the photos again.
9. **Leaving the page** ends the run and forgets the result and the waiting choices. Covers already stored stay. Running the same photos again is safe: a photo whose title now has a cover waits in the card of step 6, where "Keep all current covers" answers all of them at once.

## 3. The API and the rules

One new route. The contract change is committed at the start of the build, as brief 015, decision 6, describes, so this brief names every field.

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| POST | `/api/v1/titles/find-by-barcode` | 200 | `findTitleByBarcode` |

The request is the JSON object `{ "barcode": string }`, without other fields. The 200 answer is the new schema `TitleOfCopy`: `id`, the title's Koha `biblio_id` as a decimal string, and `title`, the title's name, or `null` when Koha holds none. Both fields are required.

| Situation | Status | Code | Title and detail |
| --- | --- | --- | --- |
| The body is not that JSON object. | 400 | `invalid_request` | As brief 003: "Invalid request" and "The request is not in the form that Minioasis expects." |
| The barcode breaks rule 1. | 400 | `titles.invalid_barcode` | "Invalid barcode" and "The barcode must have from 1 to 32 characters." (brief 013). |
| No copy has the barcode. | 404 | `titles.barcode_not_found` | "Copy not found" and "No copy has the barcode {barcode}." |
| Koha fails, times out, cannot be reached, or refuses Minioasis's sign-in. | 500, 502, or 503, as brief 001 defines | `internal_error` | Masked (brief 001). |

The page also uses two existing routes of brief 012, unchanged: `getTitleCoverStandard` to read the current cover, where 404 `covers.not_found` means that the title has no cover, and `putTitleCover` to store a photo. No route writes to Koha, and no patron data is read.

**Koha call,** a read: `GET /items?external_id={barcode}&_match=exact` with `x-koha-embed: biblio`, as brief 007, rule 3, uses it.

**Rules the backend enforces** (numbered, never renumbered; each one has a test that fails when it is broken):

1. The backend removes the white space around the barcode, as brief 008, rule 1, does. The rest must have from 1 to 32 characters. Otherwise the backend returns 400 `titles.invalid_barcode` and does not call Koha.
2. The barcode must equal a copy's whole barcode; a part of a barcode finds nothing. Letter case is left to Koha, which compares without regard to it. When Koha returns no item, the backend returns 404 `titles.barcode_not_found`.
3. The answer holds the `biblio_id` and the title of the item that Koha returned. An item without a positive `biblio_id` is an invalid response, 502, as brief 001 treats it.

**Rules the frontend follows** (each has a test):

4. A photo's barcode is its file name up to, and without, the last full stop, with the white space around it removed. A file name without a full stop is the barcode as it is. A barcode that is empty or longer than 32 characters fails without a request.
5. The page handles at most four photos at the same time, it starts them in the order of the file names, and a failed photo does not stop the run.
6. The page stores a photo by itself only after `getTitleCoverStandard` answered 404 `covers.not_found` for its title. After a 200 answer, the photo waits in the card of step 6, and only "Use new photo" stores it. Any other answer, and any answer of `findTitleByBarcode` or `putTitleCover` that this brief does not name, fails the photo with the last reason of step 7.
7. {U}, {F}, {W}, {K}, and the photos not yet handled always add up to {N}. A percentage is the count divided by {N}, times 100, rounded to one decimal place.
8. A 401 answer is handled as `FE-004` says (step 8).
9. The page never handles two photos of one title at the same time. Of two photos of one title, the one with the earlier file name is handled first, and the later one reads the title's cover only after the earlier one is finished.

**Test Koha check (`TS-013`):** the check adds a title with two copies whose barcodes are `{x}1` and `{x}12`, where `{x}` is a unique text with a capital letter. `findTitleByBarcode` with `{x}1` in lowercase returns that title's number and name. With `{x}`, it returns 404 `titles.barcode_not_found`. The check deletes what it creates.

## 4. Decisions

tundx asked on 2026-12-29 for a batch upload of book covers in a new entry under "Catalogue", with the barcode as the file name, and with the number of uploads, the success rate, and the failure rate. tundx decided on the same day that a photo for a title that already has a cover is not stored by itself: the page shows both photos, and staff choose one (decision 1). The agent decided the rest.

1. **Staff choose between the current cover and the new photo** (tundx, 2026-12-29). Consequence: such a photo is neither a success nor a failure until staff choose, so the result has the line "Waiting for your choice". A percentage is a share of all photos, so the success rate rises as staff choose "Use new photo".
2. **The browser does the work, photo by photo, with the routes of brief 012.** The alternative, one upload of all files to the backend, was rejected: the backend would need an image package to shrink the photos (brief 012, decision 6), and nginx rejects bodies over 2 MB. Consequence: the backend gains only the route that finds the title, and a run lasts as long as the browser needs for all photos. The page must stay open.
3. **A new route finds the title, with an exact match.** The existing search of titles (brief 041) was rejected, because it finds every title with a copy whose barcode contains the text, so `3000` would match `30001`. Evidence: brief 007, rule 3, already reads `GET /items?external_id={barcode}&_match=exact`, and the test Koha showed on 2026-12-08 that this call finds `MINIOASIS-TEST-0001` for `minioasis-test-0001` and finds nothing for a part of a barcode (brief 007, rule 3).
4. **The route is `findTitleByBarcode`, with the barcode in the body,** as `returnBook` and `renewLoanByBarcode` take it. A barcode may hold a character, such as `/`, that an address would need to escape.
5. **A new code, `titles.barcode_not_found`.** The existing `titles.copy_not_found` means that a title has no copy with a given number (brief 014), which is a different situation.
6. **Up to four photos at the same time** (tundx, 2026-12-30: "why is batch upload sequential", and "yes, I want it. These problems can be solved"). The first build handled one photo at a time and needed about 0.7 seconds for each photo against the test Koha (2026-12-29), which is about 4 minutes for 340 photos. Consequence: a run is faster, and the photos finish in an order that differs slightly from the order of the file names, so the waiting photos and the table "Failed photos" are kept in the order of the file names. Two photos of one title are never handled at the same time (rule 9), because both could otherwise find that the title has no cover, and the second would replace the first without staff's choice. The number four is a tuning value: Koha and the storage get at most four requests of this page at the same time, and the coder may change the number if the test Koha shows a better one.
7. **A barcode with a character that a file name cannot hold cannot be uploaded here.** Windows refuses `\ / : * ? " < > |` in a file name. Staff add the cover of such a copy's title on the title's page.
8. **The table "Failed photos" shows the short reasons of step 7, not the backend's text and trace identifier.** This departs from `FE-002` for this table only. Reason: a table of many rows needs one short line for each, and "Try the failed photos again" is what staff do about a server failure.
9. **"Keep all current covers" answers every waiting photo at once.** Reason: when staff run the same photos a second time, every photo stored the first time waits with two identical photos, and one press clears them. No button stores every new photo at once, because replacing a cover is the choice that tundx wants staff to make with both photos in view.
10. **The result is not stored.** It lives on the page until staff leave it. Minioasis has no database (tundx, 2026-12-12), and the run can be repeated safely.
11. **One card shows one waiting title at a time, with both standard photos side by side, and the result is four tiles** (tundx, 2026-12-29, after seeing the first build: "standard photo should be displayed in one card", "staff should be able to see one conflict at one time", and "widen the width of all cards"). The first build listed every waiting title in a row of its own, which made a long page of small photos. Consequence: staff answer the titles one after another, and the arrows let them skip a title and come back to it. The API and the rules do not change.

**Out of scope:** choosing a folder or dragging files onto the page; a file named after an ISBN or a title's number; a button that replaces every current cover at once; a downloadable report; batch upload of patron portraits; removing covers in a batch.

**New dependencies:** none.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
