- **Access:** Level 1
- **Last Updated:** 2026-12-09

# 012 — Cover photo of a title

- **Status:** draft
- **Size:** Normal. The feature changes no data in Koha, but it introduces the first storage that Minioasis owns, a new backend project, two new containers, and four new secrets.
- **Changes data in Koha:** no
- **Related briefs:** Brief 001 (`docs/briefs/001-get-item.md`) defines the API error contract and the masked server failure. Brief 002 (`docs/briefs/002-staff-access-control.md`) defines who may call the API and requires the header `X-Requested-With` on every request. The page of a title is created by the brief "Find a book", which has not been written yet, so this feature is built after that brief. The brief "Add a title" will add the same photo to its form, as described in part 4.

## 1. Goal

Staff can give each title in the catalogue one cover photo, replace that photo, and remove it, so that they can recognise a book at a glance. Minioasis stores the photos itself, because the API of Koha 26.11 has no route for uploading a cover (part 4, decision 1).

## 2. What staff do and see

1. **The title's page shows the cover.** The large copy of the cover is shown beside the title's details. When the title has no cover, a box of the same size contains the text "No cover photo". When the cover cannot be loaded because the storage is unavailable, the box contains the text "Cover photo unavailable", and the rest of the page works normally.
2. **Staff add a cover.** When the title has no cover, the button "Add cover photo" is shown below the box. When staff select it, the browser's file dialog opens and accepts JPEG, PNG, and WebP files. Staff select one file from the computer.
3. **The browser prepares the photo.** The browser rotates the photo upright according to the orientation recorded in the file. It then creates two JPEG copies at quality 0.85: a large copy whose longer side is at most 1,200 pixels, and a thumbnail whose longer side is at most 200 pixels. A photo that is already smaller than these sizes is not enlarged. If a copy still exceeds its size limit (part 3, rule 2), the browser lowers the quality until the copy fits. Neither copy contains the metadata of the original file, such as the location where a phone took the photo. If the browser cannot read the file as an image, the page shows the message "This file is not a photo that Minioasis can read. Choose a JPEG, PNG, or WebP file." and nothing is sent.
4. **The browser saves the photo.** While the request is in progress, the button shows the text "Saving photo…", and pressing it again has no effect. When the request succeeds, the page shows the new cover immediately.
5. **A save fails.** The page shows the failure in the same way as brief 003, part 2, step 9, together with a "Try again" button that sends the same two copies again. Sending them again is always safe, because a new upload replaces anything that an earlier attempt stored.
6. **Staff replace or remove the cover.** When the title has a cover, the buttons "Replace photo" and "Remove photo" are shown. "Replace photo" follows steps 2 to 5, and the new photo replaces the old one. "Remove photo" opens a confirmation dialog with the question "Remove the cover photo of this title?" and the buttons "Remove" and "Cancel". After staff confirm with "Remove", the box shows "No cover photo". A failed removal is shown in the same way as in step 5, and removing again is always safe.
7. **Lists show thumbnails.** The search results of "Find a book" and the lists "Books on loan" and "Recent returns" (briefs 007 and 008) show the thumbnail in their first column. When a title has no cover, the cell shows a small box with the text "No cover photo". When a thumbnail cannot be loaded, the box shows the text "Unavailable". To request a thumbnail, each row in these lists includes the field `bibliographicRecordId`, which holds the title's Koha number and has the same name and meaning as in the schema `Item` (brief 001). When Koha no longer holds the title, the field is `null`, and the cell shows "No cover photo" without sending a request. Briefs 007 and 008 add this field to their rows. This feature adds the thumbnail column to each of these lists that already exists when the feature is built. A list that is built later includes the column as part of its own brief.
8. **The sign-in ends.** When the staff member's sign-in has ended, the rule in `FE-004` applies, as it does on every page.

## 3. The API and the rules

| Method | Route | Success status | Operation |
| --- | --- | --- | --- |
| PUT | `/api/v1/titles/{id}/cover` | 204 | `putTitleCover` |
| GET | `/api/v1/titles/{id}/cover/large` | 200 | `getTitleCoverLarge` |
| GET | `/api/v1/titles/{id}/cover/thumbnail` | 200 | `getTitleCoverThumbnail` |
| DELETE | `/api/v1/titles/{id}/cover` | 204 | `deleteTitleCover` |

The path parameter `{id}` is the Koha number of the title (the `biblionumber`). It is never the number of an individual copy (an item). The PUT request has the content type `multipart/form-data` and contains exactly two parts, named `large` and `thumbnail`. Both GET routes return the stored bytes with the content type `image/jpeg`. The complete definition of every field and status code is in `contracts/minioasis.openapi.json`.

| Situation | HTTP status | Public error code | Title and detail shown to staff |
| --- | --- | --- | --- |
| The value of `{id}` is not valid (rule 1). | 400 | `covers.invalid_identifier` | "Invalid title identifier" and "The title identifier must be a valid positive identifier." |
| The PUT request body is not `multipart/form-data` with exactly the parts `large` and `thumbnail`. | 400 | `covers.invalid_request` | "Invalid request" and "The request must hold the parts large and thumbnail." |
| A part is empty, is not a JPEG file, or exceeds its size limit (rule 2). | 400 | `covers.invalid_photo` | "Invalid photo" and "The photo must be a JPEG: at most 1 MB for large and 100 KB for thumbnail." |
| A GET request asks for a size of cover that the title does not have. | 404 | `covers.not_found` | "No cover photo" and "Title {id} has no cover photo." |
| The storage rejects the backend's credentials. | 500 | `internal_error` | A masked error, as defined in brief 001 and `ER-004`. |
| The storage returns an error, does not respond in time, or cannot be reached. | 503 | `internal_error` | A masked error with the trace identifier, as defined in brief 001. |

**External calls.** None of the four routes calls Koha. Every call to the storage has its own timeout of 10 seconds. A cover photo is not patron personal data. No log entry may contain the storage's credentials or the content of a photo. A log entry may contain the title's number.

**Rules that the backend enforces:**

1. The value of `{id}` is valid under the same rule as the `id` of `getItem` (brief 001): it consists of one or more ASCII digits without a leading zero, and its value is between 1 and 2147483647. If the value is not valid, the backend returns status 400 and does not call the storage.
2. Each part must be a JPEG file. A part is accepted only if it is not empty and its first three bytes are `FF D8 FF`. The part `large` may contain at most 1,048,576 bytes, and the part `thumbnail` may contain at most 102,400 bytes. If any part breaks this rule, the backend returns status 400 with the code `covers.invalid_photo` and stores nothing. The backend does not decode or modify the image.
3. The backend stores the two copies in the bucket `covers` as the objects `titles/{id}/large.jpg` and `titles/{id}/thumbnail.jpg`, with the content type `image/jpeg`. A PUT request replaces both objects. If the bucket does not exist, the backend creates it. If the storage reports that the bucket already exists, the backend treats that response as success.
4. A DELETE request removes both objects. The backend returns status 204 even when the title has no cover or the bucket does not exist yet. A GET request for a title returns status 404 with the code `covers.not_found` when the bucket does not exist yet.
5. A GET request returns the stored bytes unchanged, with the content type `image/jpeg` and the header `Cache-Control: no-store`. The header prevents the browser from showing an old photo from its cache after the photo has been replaced.
6. If the storage rejects the backend's credentials, the backend returns the masked status 500 (`ER-004`). If a storage call fails for any other reason, does not respond in time, or cannot reach the storage, the backend returns the masked status 503. A PUT or DELETE request that fails after its first storage call may leave one copy changed and the other copy unchanged. Staff then send the request again (part 2, step 5), and the second request completes the change.

## 4. Decisions

Each decision states what was decided, which alternatives were considered, why the decision was made, and what consequences follow from it.

1. **Minioasis stores the covers itself.** The alternative was Koha's own feature for local cover images. The reason is that the API of Koha 26.11 has no route that uploads or deletes a cover; for images, its contract offers only `GET /patrons/{id}/default_image`. Because staff never open Koha, covers must be managed in Minioasis. The consequence is that Minioasis now owns storage, and this pull request updates `CLAUDE.md`, section 1, to say so.
2. **The storage follows the ports-and-adapters architecture.** `Minioasis.Application` declares a gateway interface, in its own types, for storing, reading, and deleting a cover. A new project, `Minioasis.Files`, implements that interface over the S3 protocol with the package `AWSSDK.S3`, and it contains every S3-specific type, setting, object key, and exception. `Minioasis.Api` registers the implementation through dependency injection. The alternative was to call S3 directly from `Minioasis.Application` or `Minioasis.Api`. tundx made this decision on 2026-12-09 so that the storage provider can be replaced without changing the business rules, provided that the new provider is compatible with S3 and the stored files are migrated. As a consequence, this pull request updates `AR-001` and `AR-002` to name the fourth project. `Minioasis.Files` contains only what cover photos need, and any other type of file requires its own brief.
3. **The storage provider is self-hosted Supabase Storage.** Only its storage service and its own Postgres database run, in Docker, on the same server as Minioasis. The alternatives were the complete Supabase stack, a different S3 server, and a plain folder on disk. tundx made this decision on 2026-12-09. A trial on the same day confirmed that the reduced setup works. The trial ran `supabase/storage-api:v1.106.0` with `postgres:17` and without Supabase's API gateway. Through the S3 endpoint, with path-style addressing, `AWSSDK.S3` 4.1.4.1 on .NET 10 created the bucket, stored an object, read back the same bytes and content type, replaced the object, and deleted it. A request for a missing object returned 404 `NoSuchKey`, and a request with a wrong secret returned 403 `SignatureDoesNotMatch`. The two containers used about 190 MB of memory together. The consequence is that Supabase's image transformation, which a future public website may use, is not used now.
4. **Only the backend can reach the storage, at `http://127.0.0.1:5100/s3`.** The two storage containers use their own Docker network, and only the storage service's port is published, on `127.0.0.1:5100`. The alternative was to use the host network, as the backend and nginx do. The reason is that the backend already listens on `127.0.0.1:5000`, which is also the storage service's default port. The consequence is that nothing outside the server can reach the storage or its database. Plain `http` is accepted only for `127.0.0.1`, as it is for Koha (brief 001).
5. **The frontend loads every cover through its API client.** The client sends the header `X-Requested-With` and displays the image from memory. The alternative was an `<img>` element whose source is the API route. The reason is that brief 002 rejects every request without that header, and an `<img>` element cannot send it. The consequence is that brief 002 remains unchanged.
6. **The browser creates both copies before the upload.** The backend checks the copies but does not decode them. The alternatives were to resize the photo in the backend, or to store the original file unchanged. tundx made this decision on 2026-12-09. The reasons are that this approach needs no new package, keeps the photos from phones small, and removes hidden location data from them.
7. **Each title has exactly one cover, linked to the title by the Koha `biblionumber` in the object's name.** Nothing is written to Koha. The alternatives were one photo per copy, several photos per title, and storing the object's name in the Koha record. tundx made this decision on 2026-12-09. The consequence is that when tundx deletes a title in Koha, its cover remains in the storage, unused and harmless. Migrating the photos of the old system, which requires matching each photo to its title's new `biblionumber`, is work that tundx will do separately later.
8. **The backend does not check in Koha whether the title exists.** The alternative was to read the title from Koha before every write. The reason is that only a manually constructed request can send the number of a title that does not exist, and such a request stores only an unused, harmless photo. The consequence is that these routes never fail because Koha is unavailable.
9. **The tests of `Minioasis.Files` run against a real storage.** CI's `backend` job and `scripts/preflight.sh` start that storage from the same images that production uses. Without a running storage, these tests fail. They are never skipped. The alternative was to use only a simulated storage. tundx made this decision on 2026-12-09, because different S3 servers have small differences that only a real server reveals. As a consequence, this pull request updates `TS-004` and `TS-008`. The build will also change files under `.github/` and `scripts/`, so its pull request will need tundx's approving review (`.github/CODEOWNERS`).
10. **The photos are not backed up for now.** The alternatives were to include them in Koha's backup, or to take snapshots of the server's disk. tundx made this decision on 2026-12-09. A future backup must copy both the storage's folder and its database together, because the file names on disk are generated and only the database maps them to objects. The consequence is that the backup must be decided before this feature reaches production, and `docs/STATE.md` lists it as an open question.

**Configuration.** The backend reads three settings. `MINIOASIS_STORAGE_URL` is set by `docker-compose.yml` to `http://127.0.0.1:5100/s3`. `MINIOASIS_STORAGE_ACCESS_KEY_ID` and `MINIOASIS_STORAGE_SECRET_ACCESS_KEY` are the S3 key pair, and `docker-compose.yml` passes the same pair to the storage service. The storage service also reads `MINIOASIS_STORAGE_JWT_SECRET`, which it requires in order to start and which Minioasis never uses. Both storage containers read `MINIOASIS_STORAGE_DB_PASSWORD`. tundx generates each of these four secrets as a random string of at least 32 characters, as `docs/deploying.md` will describe. The storage settings `SERVICE_KEY` and `ANON_KEY` are deliberately left unset. The trial worked without them, and the check of this brief showed that an invalid `SERVICE_KEY` causes every S3 request to fail with status 403. The storage region is `local`, and it is set both in `Minioasis.Files` and in the storage container. `docker-compose.yml` adds the services `storage` and `storage-db`, pinned to the image versions named in decision 3, with the volumes `storage-files` and `storage-db-data`. `.env.example` adds the storage settings and secrets, and `docs/deploying.md` explains how to set them. Nginx accepts request bodies of up to 2 MB on `/api/` and rejects larger bodies itself with status 413. The two copies together are never larger than 1.1 MB.

**The "Add a title" form.** The brief "Add a title" will add an optional photo to its form, using steps 2 and 3 of this brief. After Koha has saved the title, the form uploads the photo with the PUT route of this brief. If the upload fails, the title's page opens with the message "The title was saved, but the photo was not. Add it again here." The title is never added twice.

**Out of scope.** This brief does not include the following:

- more than one photo per title;
- photos of copies or of members (a later brief will reuse this storage for members);
- taking a photo with a webcam, or searching the internet for covers;
- HEIC files from iPhones, which browsers cannot read;
- cropping or rotating a photo by hand;
- migrating the photos of the old system;
- a backup of the photos;
- any public access to the photos.

**New dependencies.** The package `AWSSDK.S3` is added to `Minioasis.Files`. The images `supabase/storage-api` and `postgres` are added to the deployment.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
