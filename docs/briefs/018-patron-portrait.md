- **Access:** Level 1
- **Last Updated:** 2026-12-10

# 018 — A patron's portrait

- **Status:** draft
- **Size:** normal. The feature writes no data to Koha, but it stores patron personal data in Minioasis's own storage, and adding a patron with a portrait is a save in two steps that can stop half-way.
- **Changes data in Koha:** no
- **Related:** Built after brief 015 and before briefs 016 and 017. It reuses the storage and the photo preparation of brief 012. Step 2 holds tundx's image rules of 2026-12-09, which `docs/ROADMAP.md` held until now. `docs/ROADMAP.md` keeps the decision to name every patron file by the Koha patron number.

## 1. Goal

Staff can give a patron an optional portrait when they add the patron, and add, replace, or remove it later on the patron's page, so that staff can recognize a patron at the desk.

## 2. What staff do and see

1. **Add patron** (brief 003) shows, beside its fields, a 120 × 160 pixel box with "No portrait", the button "Upload portrait", and the word "Optional". The button opens the browser's file dialog for JPEG, PNG, and WebP files.
2. **The browser prepares the photo,** as brief 012, part 2, step 3, says for a cover, with three differences. It cuts the photo to the shape 3:4 (width to height) around its centre. The standard image is at most 480 × 640 pixels, at quality 85, with a target of 50 KB. The thumbnail is at most 120 × 160 pixels, at quality 70, with a target of 5 KB. The maximum is twice the target. A photo smaller than 480 × 640 is cut to 3:4 at its own size and never enlarged. The texts for a photo that is too detailed or cannot be read are those of brief 012, with "photo" unchanged.
3. Once prepared, the box shows the portrait, and the buttons become "Replace portrait" and "Remove". "Remove" only clears the choice, because nothing is stored yet.
4. **"Add patron"** saves the patron as brief 003 says. When Koha has saved the patron, the browser uploads the portrait. The patron is never sent twice.
5. **The portrait was not saved.** The patron's page opens with the panel "The patron was added, but the portrait was not saved. Upload it again here." The patron's page offers "Upload portrait" as step 6 says.
6. **The patron's page** (brief 017) shows the portrait, 96 × 128 pixels, at the top left, or a box with "No portrait". Below it, a patron without a portrait has "Upload portrait"; a patron with one has "Replace portrait" and "Remove portrait". Upload and replace follow steps 2 and 3, then save at once, with "Saving portrait…" beside the button. "Remove portrait" asks "Remove the portrait of this patron?" with "Remove" and "Cancel".
7. **A failed save or removal** on the patron's page is shown as brief 003, part 2, step 9, with "Try again", as brief 012, part 2, step 5, says. Retrying is always safe. If the storage is unavailable, the box shows "Portrait unavailable", and the rest of the page works.
8. **The patrons list** (brief 016) shows each thumbnail in its column "Portrait": a grey tile "No portrait" when there is none, and "Unavailable" when it cannot be loaded.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| PUT | `/api/v1/patrons/{id}/portrait` | 204 | `putPatronPortrait` |
| GET | `/api/v1/patrons/{id}/portrait/standard` | 200 | `getPatronPortraitStandard` |
| GET | `/api/v1/patrons/{id}/portrait/thumbnail` | 200 | `getPatronPortraitThumbnail` |
| DELETE | `/api/v1/patrons/{id}/portrait` | 204 | `deletePatronPortrait` |

`{id}` is the patron's Koha patron number. PUT takes `multipart/form-data` with exactly the parts `standard` and `thumbnail`. GET returns the stored WebP image. The build pull request adds the four routes to `contracts/minioasis.openapi.json` (brief 015, decision 6).

| Situation | Status | Code | Title and detail |
| --- | --- | --- | --- |
| `{id}` is not valid (rule 1). | 400 | `portraits.invalid_identifier` | "Invalid patron identifier" and "The patron identifier must be a valid positive identifier." |
| The PUT body does not hold exactly the parts `standard` and `thumbnail`. | 400 | `portraits.invalid_request` | "Invalid request" and "The request must hold the parts standard and thumbnail." |
| A part breaks rule 2. | 400 | `portraits.invalid_photo` | "Invalid photo" and "The photo must be a WebP image: at most 100 KB for standard and 10 KB for thumbnail." |
| GET: the patron has no portrait of this size. | 404 | `portraits.not_found` | "No portrait" and "Patron {id} has no portrait." |
| The storage fails, as brief 012 lists. | 500 or 503 | `internal_error` | Masked (brief 001). |

No route calls Koha. **Patron data:** a portrait is personal data. Only signed-in staff can read it (brief 002). No log line contains its content.

**Rules the backend enforces:**

1. `{id}` is ASCII digits without a leading zero, from 1 to 2147483647. Otherwise the backend answers 400 without calling the storage.
2. Each part must be a WebP file, checked as brief 012, rule 2, does. `standard` may hold at most 102,400 bytes, and `thumbnail` at most 10,240 bytes. Otherwise the backend answers 400 `portraits.invalid_photo` and stores nothing.
3. The images are stored in the bucket `patrons` as `portrait/{id}-standard.webp` and `portrait/{id}-thumbnail.webp`, with the content type `image/webp`. PUT replaces both. A missing bucket is created as brief 012, rule 3, says.
4. DELETE, GET, `Cache-Control: no-store`, and a request that stops after its first storage call behave as brief 012, rules 4 to 6, say for covers.

## 4. Decisions

1. **Portraits are optional, added on Add patron, and changed on the patron's page** (tundx, 2026-12-10, decision card). Reason: migrated patrons have no portrait, so staff need a way to add one later.
2. **A photo of another shape is cut to 3:4 around its centre** (tundx, 2026-12-10, decision card). Reason: a portrait shows a face, and a centre crop fills the frame with it. Consequence: staff take the photo with the face in the middle. There is no cropping by hand.
3. **The bucket `patrons`, beside `catalogue`.** Reason: patron photos are personal data, and a bucket of their own can later get its own backup and access rules. This name is a one-way decision and is settled here.
4. **The file is named by the Koha patron number** (tundx, 2026-12-09, `docs/ROADMAP.md`), never by the IC, because staff can change an IC.
5. **The backend does not check in Koha that the patron exists,** as brief 012, decision 8, says for titles. Only a hand-made request can send an unknown number, and it stores an unused photo that only staff can see.
6. **No new package or service.** `Minioasis.Files` and the photo preparation of brief 012 gain what portraits need. `CLAUDE.md`, section 1, now names portraits beside covers.

Out of scope: a webcam capture; cropping or rotating by hand; removing the portrait when Koha deletes a patron; migrating the old system's portraits, which is tundx's own later work.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
