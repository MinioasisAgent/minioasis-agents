#!/usr/bin/env bash
# Access: Level 2
# Last Updated: 2026-12-06
# Credential-free tests of scripts/test-koha-machine.sh. Fake `aws` and `curl` commands
# record what would have been called; nothing reaches AWS or Koha.
# Usage: bash scripts/test-koha-machine.test.sh
set -uo pipefail

script="$(cd "$(dirname "$0")" && pwd)/test-koha-machine.sh"
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
mkdir -p "$work/bin"
cat >"$work/bin/aws" <<'FAKE'
#!/usr/bin/env bash
echo "$*" >>"$FAKE_DIR/aws.log"
case "$2" in start-instances) echo "${FAKE_PREVIOUS:-stopped}";; esac
FAKE
cat >"$work/bin/curl" <<'FAKE'
#!/usr/bin/env bash
cat >/dev/null
printf '%s' "${FAKE_BODY:-{\"access_token\":\"t\",\"token_type\":\"Bearer\",\"expires_in\":3600}}"
FAKE
chmod +x "$work/bin/aws" "$work/bin/curl"

failures=0
check() { if eval "$2"; then echo "ok   $1"; else echo "FAIL $1"; failures=$((failures + 1)); fi; }

run() {  # run <state> <args...>: runs the script with fake settings and the given state dir
  local state="$1"; shift
  env PATH="$work/bin:$PATH" FAKE_DIR="$work" \
    MINIOASIS_TEST_KOHA_STATE_DIR="$work/$state" MINIOASIS_TEST_KOHA_WAIT_TRIES=2 MINIOASIS_TEST_KOHA_WAIT_SECONDS=0 \
    AWS_ACCESS_KEY_ID=x AWS_SECRET_ACCESS_KEY=x MINIOASIS_TEST_KOHA_EC2_ARN=arn:aws:ec2:eu-west-1:000000000000:instance/i-test \
    MINIOASIS_TEST_KOHA_BASE_URL=https://koha.test MINIOASIS_TEST_KOHA_CLIENT_ID=id MINIOASIS_TEST_KOHA_CLIENT_SECRET=s \
    MINIOASIS_TEST_KOHA_CF_ACCESS_CLIENT_ID=c MINIOASIS_TEST_KOHA_CF_ACCESS_CLIENT_SECRET=c \
    "$@" bash "$script" "${CMD:-start}"
}
stops() { cat "$work/aws.log" 2>/dev/null | grep -c stop-instances; }
starts() { cat "$work/aws.log" 2>/dev/null | grep -c start-instances; }
reset() { rm -f "$work/aws.log"; }

reset; CMD=start run s1 env -u MINIOASIS_TEST_KOHA_BASE_URL >/dev/null 2>&1; code=$?
check "a missing setting fails before any AWS call" '[ $code -ne 0 ] && [ "$(starts)" = 0 ]'

reset; CMD=start run s2 >/dev/null; code=$?; CMD=stop run s2 >/dev/null
check "start then stop: started once and stopped once" '[ $code -eq 0 ] && [ "$(starts)" = 1 ] && [ "$(stops)" = 1 ]'

reset; CMD=start run s3 >/dev/null; CMD=start run s3 >/dev/null
CMD=stop run s3 >/dev/null; after_first=$(stops); CMD=stop run s3 >/dev/null
check "two users of one run: the first stop keeps the machine, the last stop stops it" '[ "$(starts)" = 1 ] && [ "$after_first" = 0 ] && [ "$(stops)" = 1 ]'

reset; CMD=start run s4 FAKE_PREVIOUS=running >/dev/null; CMD=stop run s4 >/dev/null
check "a machine that was already running is never stopped" '[ "$(stops)" = 0 ]'

reset; CMD=start run s5 'FAKE_BODY=<html>403 Forbidden</html>' >/dev/null 2>&1; code=$?
check "a 403 page is not ready: start fails and stops the machine it started" '[ $code -ne 0 ] && [ "$(stops)" = 1 ]'

reset; CMD=start run s6 'FAKE_BODY={"error":"access_denied"}' >/dev/null 2>&1; code=$?
check "refused credentials are not ready" '[ $code -ne 0 ]'

reset; CMD=start run s7 FAKE_PREVIOUS=running 'FAKE_BODY={"error":"x"}' >/dev/null 2>&1
check "a failed wait never stops a machine that another session owns" '[ "$(stops)" = 0 ]'

reset; CMD=stop run s8 >/dev/null
check "stop without start does nothing" '[ "$(stops)" = 0 ]'

[ "$failures" -eq 0 ] && echo "All checks passed." || { echo "$failures check(s) failed."; exit 1; }
