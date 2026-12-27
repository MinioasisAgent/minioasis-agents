- **Access:** Level 1
- **Last Updated:** 2026-12-27

# 012 — Cover photo of a title

- **Status:** built
- **Size:** normal. The feature changes no data in Koha, so it is not risky. It is not small, because it adds Minioasis's own storage, a new backend project, and four new secrets.
- **Changes data in Koha:** no
- **Changed on 2026-12-26:** each image is first created lossless, and only then lossy from quality 99 down to 50 (part 2, step 3; decisions).
- **Changed on 2026-12-27:** staff confirm the removal of a cover photo by typing "confirm" (brief 014, part 2, step 7) (part 2, step 6).
- **Changed on 2026-12-27:** staff can click any cover to see it enlarged, in its standard image (part 2, step 8; tundx, 2026-12-27). The frontend reuses the existing route `GET /api/v1/titles/{id}/cover/standard`, so the API and the backend do not change.
- **Related briefs:** 001 (error contract), 002 (staff access and the header `X-Requested-With`), and 013, which creates the title's page and must be built first.

## 1. Goal

Staff can add, replace, and remove one cover photo for each title, so that they recognise a book at a glance. Minioasis stores the photos itself, because the Koha 26.11 API cannot upload a cover.

## 2. What staff do and see

1. **The title's page** shows the standard image of the cover. A title without a cover shows a box with the text "No cover photo". If the storage is unavailable, the box shows "Cover photo unavailable", and the rest of the page still works.
2. **Add a cover.** A title without a cover has the button "Add cover photo". It opens the browser's file dialog for JPEG, PNG, and WebP files.
3. **The browser prepares the photo.** It rotates the photo upright and creates two WebP images that keep the photo's aspect ratio: a standard image with a longer side of at most 800 pixels, and a thumbnail with a longer side of at most 240 pixels. The target size is 100 KB for the standard image and 10 KB for the thumbnail, and the maximum is twice the target (rule 2). The browser first creates each image without loss (lossless WebP). If that image exceeds its maximum, the browser creates it with loss (lossy WebP), first at quality 99, then at quality 95, and then at a quality lowered in steps of 5, down to 50, until it fits. Quality 99 stands in for quality 100, because Chrome and Edge create a lossless image when they are asked for quality 100. If it still does not fit, the page shows "This photo is too detailed to store. Choose another photo." and sends nothing. It never enlarges a photo, and neither image contains metadata from the original file, such as a phone's location. The original file is never sent or stored. If the browser cannot read the file, the page shows "This file is not a photo that Minioasis can read. Choose a JPEG, PNG, or WebP file." If the browser cannot create WebP images, as Safari cannot, the page shows "This browser cannot prepare photos. Use Chrome, Edge, or Firefox." In both cases nothing is sent.
4. **Saving.** While the upload runs, the button shows "Saving photo…" and ignores further presses. On success, the new cover appears at once.
5. **A failed save** is shown as in brief 003, part 2, step 9, with a "Try again" button that sends the same images again. Retrying is always safe, because each upload replaces what an earlier attempt stored.
6. **Replace or remove.** A title with a cover has the buttons "Replace photo" and "Remove photo". "Replace photo" follows steps 2 to 5. "Remove photo" asks "Remove the cover photo of this title?" with "Remove" and "Cancel", and staff confirm by typing as brief 014, part 2, step 7, says. After removal, the box shows "No cover photo". A failed removal is shown as in step 5 and can be retried safely.
7. **Lists show thumbnails** in their first column: the search results of "Find a book", and the lists "Books on loan" and "Recent returns" (briefs 007 and 008). A title without a cover shows a small box with "No cover photo", and a thumbnail that cannot be loaded shows "Unavailable". Each row carries `bibliographicRecordId`, the title's Koha number, as in `Item` (brief 001). When it is `null`, the cell shows "No cover photo" without a request. This feature adds the column to the lists that exist when it is built. A list built later adds the column in its own brief.
8. **Enlarge a cover.** Staff can click every cover that Minioasis shows: the cover on the title's page, every thumbnail in a list, and the photo just chosen on "Add title" before it is saved. The click opens a window over the page that shows the standard image of step 3 at its own size, shrunk only when the browser window is too small for it, and never enlarged beyond its own size. The window's heading is the title's name, or "Cover photo" when the photo is not saved yet. A thumbnail loads the standard image only when it is clicked. While it loads, the window shows "Loading…", and if it cannot be loaded, the window shows "Cover photo unavailable". A photo not yet saved is shown from the browser's memory without a request. The window closes with its × button, the Escape key, or a click outside it. A box that shows "No cover photo" or "Unavailable" cannot be clicked. This step adds no route and no package: the window is the dialog that the page already uses for "Remove the cover photo of this title?".

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| PUT | `/api/v1/titles/{id}/cover` | 204 | `putTitleCover` |
| GET | `/api/v1/titles/{id}/cover/standard` | 200 | `getTitleCoverStandard` |
| GET | `/api/v1/titles/{id}/cover/thumbnail` | 200 | `getTitleCoverThumbnail` |
| DELETE | `/api/v1/titles/{id}/cover` | 204 | `deleteTitleCover` |

`{id}` is the title's Koha `biblionumber`, never the number of a copy. PUT takes `multipart/form-data` with exactly the parts `standard` and `thumbnail`. GET returns the stored WebP image. The contract, `contracts/minioasis.openapi.json`, defines every field and status.

| Situation | Status | Code | Title and detail |
| --- | --- | --- | --- |
| `{id}` is not valid (rule 1). | 400 | `covers.invalid_identifier` | "Invalid title identifier" and "The title identifier must be a valid positive identifier." |
| The PUT body does not hold exactly the parts `standard` and `thumbnail`. | 400 | `invalid_request` | "Invalid request" and "The request is not in the form that Minioasis expects." |
| A part breaks rule 2. | 400 | `covers.invalid_photo` | "Invalid photo" and "The photo must be a WebP image: at most 200 KB for standard and 20 KB for thumbnail." |
| GET: the title has no cover of this size. | 404 | `covers.not_found` | "No cover photo" and "Title {id} has no cover photo." |
| The storage rejects the backend's credentials. | 500 | `internal_error` | Masked (brief 001, `ER-004`). |
| The storage returns an error, times out, or cannot be reached. | 503 | `internal_error` | Masked (brief 001). |

No route calls Koha. Each storage call has a 10-second timeout. Logs never contain the storage credentials or photo content.

**Rules the backend enforces:**

1. `{id}` follows the rule for `getItem` (brief 001): ASCII digits without a leading zero, from 1 to 2147483647. Otherwise the backend returns 400 without calling the storage.
2. Each part must be a WebP file: bytes 0 to 3 are `RIFF`, and bytes 8 to 11 are `WEBP`. `standard` may hold at most 204,800 bytes, and `thumbnail` at most 20,480 bytes. Otherwise the backend returns 400 `covers.invalid_photo` and stores nothing. The backend does not decode or modify the image.
3. The images are stored in the bucket `catalogue` as `cover/{id}-standard.webp` and `cover/{id}-thumbnail.webp` (tundx, 2026-12-09), with the content type `image/webp`. PUT replaces both. If the bucket is missing, the backend creates it, and "bucket already exists" counts as success.
4. DELETE removes both images and returns 204, also when there is no cover or no bucket yet. GET returns 404 `covers.not_found` when the bucket does not exist yet.
5. GET returns the bytes unchanged with `Cache-Control: no-store`, so that a replaced photo never appears from the browser's cache.
6. A PUT or DELETE that fails after its first storage call may leave one image changed. Sending the request again completes it (part 2, step 5).

## 4. Decisions

tundx made decisions 2, 3, 6, 7, 9, and 10 on 2026-12-09, including the image sizes, format, quality, and size limits in part 2, step 3. On 2026-12-26, tundx replaced the starting qualities 85 and 75 with a lossless first try, followed by lossy tries from quality 99, in place of 100, down to 50 in steps of 5.

1. **Minioasis stores the covers.** Koha 26.11's API has no route that uploads or deletes a cover, and staff never open Koha. Consequence: Minioasis now owns storage, and this pull request updates `CLAUDE.md`, section 1.
2. **Ports and adapters.** `Minioasis.Application` declares a gateway for storing, reading, and deleting a cover. A new project, `Minioasis.Files`, implements it over S3 with the package `AWSSDK.S3` and holds every S3 type, setting, key, and exception. `Minioasis.Api` registers it. Reason: the provider can be replaced without changing business rules, if the new one supports S3 and the files are migrated. Consequence: `AR-001` and `AR-002` name the fourth project. `Minioasis.Files` holds only what covers need.
3. **Self-hosted Supabase Storage, reduced to its storage service and its own Postgres database.** The complete Supabase stack was rejected as too heavy. A trial on 2026-12-09 showed that `supabase/storage-api:v1.106.0` with `postgres:17` works without the rest of Supabase. Through its S3 endpoint, `AWSSDK.S3` 4.1.4.1 created a bucket and stored, read, replaced, and deleted objects. The two containers used about 190 MB of memory. Supabase's image transformation, which a future public website may use, is not used now.
4. **Only the backend reaches the storage, at `http://127.0.0.1:5100/s3`.** The storage containers have their own Docker network and publish one port, on `127.0.0.1:5100`, because the backend already uses port 5000, the storage's default. Nothing outside the server can reach the storage or its database. Plain `http` is accepted only for a loopback host, such as `localhost`, `127.0.0.1`, or `[::1]`, as for Koha (brief 001).
5. **The frontend loads covers through its API client**, not with an `<img>` element, because brief 002 rejects every request without `X-Requested-With` and an `<img>` element cannot send it. Brief 002 is unchanged.
6. **The browser creates both images when staff upload, and the storage keeps them permanently.** Reason: no image is transformed when it is read, so performance is predictable, and the backend needs no image package. The backend only checks the WebP signature and the size. Consequence: staff must use Chrome, Edge, or Firefox, because Safari cannot create WebP images.
7. **One cover per title, named by the Koha `biblionumber`; nothing is written to Koha.** If tundx deletes a title in Koha, its cover stays in the storage, unused. Migrating the old system's photos is tundx's own later work.
8. **The backend does not check in Koha that the title exists.** Only a hand-made request can send an unknown number, and it stores a harmless unused photo. Consequence: these routes never fail because Koha is unavailable.
9. **The tests of `Minioasis.Files` run against a real storage**, which CI's `backend` job and `scripts/preflight.sh` start. Without it, the tests fail; they are never skipped. Reason: S3 servers differ in details that only a real server shows. Consequence: this pull request updates `TS-004` and `TS-008`, and the build changes `.github/` and `scripts/`, so it needs tundx's approving review.
10. **No backup yet.** A future backup must copy the storage folder and its database together, because only the database maps the generated file names on disk. This must be decided before production (`docs/STATE.md`).

**Configuration.** The backend reads `MINIOASIS_STORAGE_URL` (set in `docker-compose.yml` to `http://127.0.0.1:5100/s3`), `MINIOASIS_STORAGE_ACCESS_KEY_ID`, and `MINIOASIS_STORAGE_SECRET_ACCESS_KEY`. The storage uses the same key pair, plus `MINIOASIS_STORAGE_JWT_SECRET`, which it needs to start. Both storage containers read `MINIOASIS_STORAGE_DB_PASSWORD`. tundx generates the four secrets as random strings of at least 32 characters (`docs/deploying.md`). The storage settings `SERVICE_KEY` and `ANON_KEY` stay unset, because an invalid `SERVICE_KEY` makes every S3 request fail with 403. The region is `local`. `docker-compose.yml` adds the services `storage` and `storage-db`, pinned to the versions in decision 3, with the volumes `storage-files` and `storage-db-data`. Nginx rejects request bodies over 2 MB on `/api/` with 413; the two images never exceed 220 KB.

**The "Add a title" form** will offer an optional photo, using steps 2 and 3. It uploads the photo after Koha has saved the title. If the upload fails, the title's page opens with the message of brief 013, part 2, step 8. The title is never added twice.

**Out of scope:** more than one photo per title; photos of copies or members; webcam capture; searching the internet for covers; HEIC files; cropping or rotating by hand; migrating old photos; backup; public access.

**New dependencies:** the package `AWSSDK.S3`, and the images `supabase/storage-api` and `postgres`.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
