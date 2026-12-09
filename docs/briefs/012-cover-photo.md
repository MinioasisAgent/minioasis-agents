- **Access:** Level 1
- **Last Updated:** 2026-12-09

# 012 — Cover photo of a title

- **Status:** draft
- **Size:** normal — it changes no data in Koha, but it adds the first storage of Minioasis's own, a new backend project, two containers, and their credentials.
- **Changes data in Koha:** no
- **Related:** `docs/briefs/001-get-item.md` (the API error contract and the masked failure), `docs/briefs/002-staff-access-control.md` (who may call the API, and the header `X-Requested-With`). The page of a title comes from the brief "find a book", which is not written yet; this brief is built after it. The brief "add a title" adds the same photo to its form (part 4).

## 1. Goal

Staff can give each title in the catalogue one cover photo, replace it, and remove it, so that staff recognise a book at a glance. Minioasis stores the photos itself, because Koha 26.11 has no API route that uploads a cover (part 4).

## 2. What staff do and see

1. **A title's page shows its cover.** The cover is shown large, beside the title's details. A title without a cover shows a box of the same size with the text "No cover photo". If the cover cannot be loaded because the storage fails, the box shows "Cover photo unavailable", and the rest of the page works as usual.
2. **Add a cover.** Below the box, a title without a cover has the button "Add cover photo". Staff choose it, and the browser's file picker opens for JPEG, PNG, and WebP files. Staff pick one file from the computer.
3. **The browser prepares the photo.** It turns the photo upright as the file says, and makes two JPEG copies at quality 0.85: the large copy, whose longer side is at most 1,200 pixels, and the thumbnail, whose longer side is at most 200 pixels. If a copy is still larger than its limit (rule 2), the browser lowers the quality until it fits. A smaller photo is not enlarged. The copies carry no hidden data from the file, such as the place where a phone took it. If the browser cannot read the file as a picture, the page shows "This file is not a photo that Minioasis can read. Choose a JPEG, PNG, or WebP file." and sends nothing.
4. **Saving.** While the photo is saved, the button reads "Saving photo…" and does nothing when pressed again. On success, the new cover is shown at once.
5. **A failure.** The page shows the failure as brief 003, part 2, step 9, describes it, with a "Try again" button that sends the same two copies again. Saving again is always safe: it replaces whatever an earlier attempt stored.
6. **Replace or remove.** A title with a cover has the buttons "Replace photo" and "Remove photo". "Replace photo" works as steps 2 to 5, and the new photo takes the place of the old one. "Remove photo" asks "Remove the cover photo of this title?" with the buttons "Remove" and "Cancel". After "Remove", the box shows "No cover photo". A failure is shown as in step 5, and removing again is always safe.
7. **Lists show thumbnails.** The results of "find a book", and the lists "Books on loan" and "Recent returns" (briefs 007 and 008), show the thumbnail in their first column, or a small box with the text "No cover photo". If a thumbnail cannot be loaded, the box shows "Unavailable". Each row of these lists carries the title's number, `bibliographicRecordId`, the name that `Item` already uses (brief 001); a row whose title Koha no longer holds has `null` and shows "No cover photo" without a request. Briefs 007 and 008 add this field to their rows. This brief adds the column to each of these lists that exists when it is built; a list that is built later shows the thumbnail as part of its own brief.
8. When the sign-in has ended, the rule of `FE-004` applies, as on every page.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| PUT | `/api/v1/titles/{id}/cover` | 204 | `putTitleCover` |
| GET | `/api/v1/titles/{id}/cover/large` | 200 | `getTitleCoverLarge` |
| GET | `/api/v1/titles/{id}/cover/thumbnail` | 200 | `getTitleCoverThumbnail` |
| DELETE | `/api/v1/titles/{id}/cover` | 204 | `deleteTitleCover` |

`{id}` is Koha's number of the title (the `biblionumber`), never the number of a copy. PUT takes `multipart/form-data` with exactly two parts, `large` and `thumbnail`. The two GET routes answer with the stored bytes and the content type `image/jpeg`. The fields and statuses are written only in `contracts/minioasis.openapi.json`.

| Situation | HTTP status | Public code | Title / detail shown to staff |
| --- | --- | --- | --- |
| `{id}` is not valid (rule 1) | 400 | `covers.invalid_identifier` | "Invalid title identifier" / "The title identifier must be a valid positive identifier." |
| The PUT body is not `multipart/form-data` with exactly the parts `large` and `thumbnail` | 400 | `covers.invalid_request` | "Invalid request" / "The request must hold the parts large and thumbnail." |
| A part is not a JPEG, is empty, or is too big (rule 2) | 400 | `covers.invalid_photo` | "Invalid photo" / "The photo must be a JPEG: at most 1 MB for large and 100 KB for thumbnail." |
| GET: the title has no cover of this size | 404 | `covers.not_found` | "No cover photo" / "Title {id} has no cover photo." |
| The storage refuses the backend's credentials | 500 | `internal_error` | Masked, as brief 001 (`ER-004`) |
| The storage fails, times out, or cannot be reached | 503 | `internal_error` | Masked, as brief 001, with the trace identifier |

**Calls.** None of the four routes calls Koha. Each call to the storage has its own deadline of 10 seconds. A cover photo is not patron data. No log line holds the storage's credentials or the bytes of a photo; a log line may hold the title's number.

**Rules the backend enforces:**

1. `{id}` is valid by the rule of `getItem`'s id (brief 001): one or more ASCII digits without a leading zero, with a value from 1 to 2147483647. Otherwise the answer is 400, without a call to the storage.
2. Each part is a JPEG: it is not empty, and its first three bytes are `FF D8 FF`. The part `large` has at most 1,048,576 bytes, and the part `thumbnail` at most 102,400 bytes. Otherwise the answer is 400 `covers.invalid_photo`, and nothing is stored. The backend does not decode or change the photo.
3. The two copies are stored in the bucket `covers` as the objects `titles/{id}/large.jpg` and `titles/{id}/thumbnail.jpg`, with the content type `image/jpeg`. A PUT replaces both objects. If the bucket does not exist, the backend creates it; the storage's answer that the bucket already exists counts as success.
4. DELETE removes both objects. It answers 204 when the title has no cover, too, and when the bucket does not exist yet. A GET for a title in a missing bucket answers 404 `covers.not_found`.
5. GET answers with the stored bytes unchanged, the content type `image/jpeg`, and `Cache-Control: no-store`, so that a replaced photo is never shown from a cache.
6. When the storage refuses the credentials, the answer is the masked 500 (`ER-004`); when a storage call fails otherwise, times out, or cannot be reached, it is the masked 503. A PUT or DELETE that fails after its first storage call may leave one copy changed and the other not; staff send it again (part 2, step 5), and the result is then complete.

## 4. Decisions

| Decision | Instead of | Why, and what follows |
| --- | --- | --- |
| Minioasis stores the covers itself. | Koha's own local covers. | Koha 26.11's API has no route that uploads or deletes a cover; its contract has only `GET /patrons/{id}/default_image`. Staff never open Koha, so covers must live in Minioasis. Consequence: Minioasis has storage of its own, and `CLAUDE.md`, section 1, says so (this pull request). |
| Ports and adapters: `Minioasis.Application` declares the gateway that stores, reads, and deletes a cover, in Application's own types. A new project, `Minioasis.Files`, implements it over the S3 protocol with the package `AWSSDK.S3`, and holds every S3 type, setting, key, and exception. `Minioasis.Api` registers it. | S3 calls in Application or Api. | tundx, 2026-12-09. The provider can change without a change to the rules, subject to S3 compatibility and moving the data. `AR-001` and `AR-002` name the fourth project (this pull request). `Minioasis.Files` holds only what covers need; other kinds of file come with their own brief. |
| The provider is Supabase Storage, self-hosted: only its storage service and its own Postgres database, in Docker on the same server as Minioasis. | The whole Supabase stack, another S3 server, or a plain folder. | tundx, 2026-12-09. A trial on 2026-12-09 ran `supabase/storage-api:v1.106.0` with `postgres:17` alone, without Supabase's gateway, and `AWSSDK.S3` 4.1.4.1 on .NET 10 created the bucket, stored, read back the same bytes and content type, replaced, and deleted objects through its S3 endpoint, path style; a missing object answered 404 `NoSuchKey`, and a wrong secret 403 `SignatureDoesNotMatch`. The two containers used about 190 MB of memory. Supabase's image resizing, for a future public website, is not used now. |
| The storage is reached only from the backend, at `http://127.0.0.1:5100/s3`. Its two containers share a Docker network of their own; only the storage's port is published, on `127.0.0.1:5100`. | The machine's network, as the backend and nginx use it. | The backend already listens on `127.0.0.1:5000`, the storage's default port. Nothing outside the machine can reach the storage or its database. Plain `http` is accepted only for `127.0.0.1`, as for Koha (brief 001). |
| The browser fetches every cover through the API client, with `X-Requested-With`, and shows it from memory. | An `<img>` that points at the route. | Brief 002 refuses every request without that header, and an `<img>` cannot send it. Brief 002 is unchanged. |
| The browser makes both copies before the upload. The backend checks them but does not decode them. | The backend resizes; storing the file as it is. | tundx, 2026-12-09. It needs no new package, it keeps phone photos small, and it removes the hidden location data. |
| One cover per title, tied to Koha's `biblionumber` by the object's name; nothing is written to Koha. | One per copy; several per title; the name kept in Koha. | tundx, 2026-12-09. If tundx deletes a title in Koha, its cover stays in the storage, unused and harmless. Moving the old system's photos, which must map each one to the new `biblionumber`, is tundx's own later work. |
| The backend does not ask Koha whether the title exists. | A Koha read before each write. | A request for a number without a title stores a harmless unused photo, and only a hand-made request can send one. The routes then never fail because Koha fails. |
| The tests of `Minioasis.Files` run against a real storage, started from the same images in CI's `backend` job and in `scripts/preflight.sh`. Without a storage they fail; they are never skipped. | A fake storage only. | tundx, 2026-12-09. S3 servers differ in small ways that only a real one shows. `TS-004` and `TS-008` say so (this pull request). The build changes `.github/` and `scripts/`, so its pull request needs tundx's approving review (`.github/CODEOWNERS`). |
| Photos are not backed up for now. | A backup with Koha's, or a disk snapshot. | tundx, 2026-12-09. A backup needs both the storage's folder and its database, because the file names on disk are generated and the database maps them. This must be settled before the feature reaches production (`docs/STATE.md`). |

**Settings.** The backend reads `MINIOASIS_STORAGE_URL`, which `docker-compose.yml` sets to `http://127.0.0.1:5100/s3`, and `MINIOASIS_STORAGE_ACCESS_KEY_ID` and `MINIOASIS_STORAGE_SECRET_ACCESS_KEY`, which `docker-compose.yml` also gives the storage as its S3 key pair. The storage alone reads `MINIOASIS_STORAGE_JWT_SECRET`, which it needs to start and Minioasis never uses, and both storage containers read `MINIOASIS_STORAGE_DB_PASSWORD`. tundx makes each of the four secrets as a random string of at least 32 characters (`docs/deploying.md`). The storage's settings `SERVICE_KEY` and `ANON_KEY` are not set: the trial worked without them, and the check of this brief found that a wrong `SERVICE_KEY` makes every S3 call fail with 403. The storage's region is `local`, set in `Minioasis.Files` and in the storage's container. `docker-compose.yml` adds the services `storage` and `storage-db`, pinned to the versions above, with the volumes `storage-files` and `storage-db-data`; `.env.example` adds the storage's settings and secrets; `docs/deploying.md` says how to set them. Nginx accepts request bodies of up to 2 MB on `/api/` and refuses a larger one itself with 413; the two copies are at most 1.1 MB.

**The add title form.** The brief "add a title" adds an optional photo to its form, with this brief's steps 2 and 3. After Koha has saved the title, the form sends the photo with this brief's PUT. If that fails, the title's page opens with the message "The title was saved, but the photo was not. Add it again here." The title is never added twice.

**Left out:** more than one photo per title; photos of copies and of members (a later brief, which reuses this storage); a webcam or a search for covers on the internet; HEIC files from iPhones, which browsers cannot read; cropping and rotating; moving the old system's photos; a backup; any public access to the photos. New packages: `AWSSDK.S3` in `Minioasis.Files`. New images: `supabase/storage-api`, `postgres`.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
