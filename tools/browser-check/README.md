- **Access:** Level 1
- **Last Updated:** 2027-01-01

# Browser-check helpers

Two helper programs that let the checker run the backend and the frontend together against the test Koha (`.claude/agents/checker.md`). They are tools for checking, not part of the application: nothing under `backend/` or `web/` uses them, and they never run in production.

| Program | Why it is needed | What it does |
| --- | --- | --- |
| `cf_forwarder.py` | The test Koha sits behind Cloudflare Access, and the backend sends no Cloudflare Access headers. | Listens on `127.0.0.1:8099`, adds `CF-Access-Client-Id` and `CF-Access-Client-Secret` from the `MINIOASIS_TEST_KOHA_CF_ACCESS_*` variables, and forwards to `MINIOASIS_TEST_KOHA_BASE_URL`. |
| `access_standin.py` | The backend accepts only requests that carry a Cloudflare Access token, and no real Cloudflare Access stands in front of a developer or cloud machine. | Publishes its own signing key on `https://localhost:8443`, listens on `127.0.0.1:8080`, forwards to the built frontend on `127.0.0.1:4173`, and adds a token that it signed. |

Both use Python 3; `access_standin.py` also needs the package `cryptography`. Neither prints a secret.

## Start order

Start the test Koha machine first (`scripts/test-koha-machine.sh start`) and the throwaway file storage (`scripts/test-storage.sh start`, `docs/running.md`). The page "Telegram" also needs the throwaway MariaDB (`scripts/test-telegram-db.sh start`). Stop all of them when the check is done.

1. `python3 -I tools/browser-check/cf_forwarder.py 8099`
2. `STANDIN_WORK_DIR=/tmp/standin STANDIN_AUDIENCE=check-audience STANDIN_EMAIL=staff@example.org python3 -I tools/browser-check/access_standin.py`
3. Trust the stand-in's certificate together with the machine's own: `cat /etc/ssl/certs/ca-certificates.crt /tmp/standin/standin-cert.pem > /tmp/standin/trust.pem` (in a cloud session, use the proxy's CA bundle in place of the first file).
4. Start the backend, in `backend/`:

   ```bash
   SSL_CERT_FILE=/tmp/standin/trust.pem NO_PROXY=localhost,127.0.0.1 \
   ASPNETCORE_URLS=http://127.0.0.1:5000 \
   MINIOASIS_KOHA_BASE_URL=http://127.0.0.1:8099 \
   MINIOASIS_KOHA_CLIENT_ID="$MINIOASIS_TEST_KOHA_CLIENT_ID" \
   MINIOASIS_KOHA_CLIENT_SECRET="$MINIOASIS_TEST_KOHA_CLIENT_SECRET" \
   MINIOASIS_KOHA_LIBRARY_ID=TEST \
   MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN=https://localhost:8443 \
   MINIOASIS_CLOUDFLARE_ACCESS_AUDIENCE=check-audience \
   MINIOASIS_CLOUDFLARE_ACCESS_EMAILS=staff@example.org \
   MINIOASIS_STORAGE_URL=http://127.0.0.1:5101/s3 \
   MINIOASIS_STORAGE_ACCESS_KEY_ID=minioasis-test-storage-key-id \
   MINIOASIS_STORAGE_SECRET_ACCESS_KEY=minioasis-test-storage-secret-not-a-real-secret \
   MINIOASIS_TIME_ZONE=Asia/Kuala_Lumpur \
   MINIOASIS_LOST_BOOK_PRICE_MULTIPLE=2 \
   MINIOASIS_TELEGRAM_DB_ADDRESS=127.0.0.1:5307 \
   MINIOASIS_TELEGRAM_DB_PASSWORD=minioasis-test-telegram-db-password \
   dotnet run --project Minioasis.Api --no-launch-profile
   ```

5. Build and serve the frontend, in `web/`: `npm ci && npm run build && npx vite preview --port 4173`.
6. Open `http://127.0.0.1:8080` in the browser.

To see what staff see when their sign-in has ended, create the file `no-token` in `/tmp/standin`; the stand-in then adds no token, and the backend answers 401. Delete the file to sign in again.
