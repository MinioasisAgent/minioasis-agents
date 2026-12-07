#!/usr/bin/env bash
# Access: Level 2
# Last Updated: 2026-12-06
# Starts or stops the EC2 machine that runs the test Koha (TS-013). The IAM user may only
# start and stop it. Usage: scripts/test-koha-machine.sh start | stop
#
# One run owns the machine from `start` to `stop`. Within one machine (one container),
# every `start` adds a user and every `stop` removes one; the machine is stopped only when
# the last user of the run that started it stops. If the machine was already running when
# no user was recorded here, another session started it: this machine never stops it.
# Sessions on different machines share no state, so only the coordinator starts and stops
# the test Koha, once around all the checks of a build (docs/running.md).
#
#   start: starts the machine, then waits until the test Koha issues a token to the test
#          client (at most 10 minutes). On failure it removes this user again and stops a
#          machine that this run started.
#   stop:  removes this user, and stops the machine when it was the last one.
#
# Needs: the AWS CLI, AWS_ACCESS_KEY_ID, AWS_SECRET_ACCESS_KEY, MINIOASIS_TEST_KOHA_EC2_ARN
# (arn:aws:ec2:<region>:<account>:instance/<id>), and the five variables of TS-013.
# Prints no secret.
set -euo pipefail

state_dir="${MINIOASIS_TEST_KOHA_STATE_DIR:-${TMPDIR:-/tmp}/minioasis-test-koha}"
wait_tries="${MINIOASIS_TEST_KOHA_WAIT_TRIES:-60}"   # 60 x 10 s = 10 minutes
wait_seconds="${MINIOASIS_TEST_KOHA_WAIT_SECONDS:-10}"

fail() { echo "test-koha-machine: $*" >&2; exit 1; }

for name in AWS_ACCESS_KEY_ID AWS_SECRET_ACCESS_KEY MINIOASIS_TEST_KOHA_EC2_ARN \
            MINIOASIS_TEST_KOHA_BASE_URL MINIOASIS_TEST_KOHA_CLIENT_ID MINIOASIS_TEST_KOHA_CLIENT_SECRET \
            MINIOASIS_TEST_KOHA_CF_ACCESS_CLIENT_ID MINIOASIS_TEST_KOHA_CF_ACCESS_CLIENT_SECRET; do
  [ -n "${!name:-}" ] || fail "$name is not set."
done
command -v aws >/dev/null || fail "the AWS CLI is missing: pip install awscli"

IFS=: read -r _ _ service region _ resource <<<"$MINIOASIS_TEST_KOHA_EC2_ARN"
instance_id="${resource#instance/}"
[ "$service" = "ec2" ] && [ -n "$region" ] && [ "$instance_id" != "$resource" ] && [ -n "$instance_id" ] \
  || fail "MINIOASIS_TEST_KOHA_EC2_ARN is not an EC2 instance ARN."
export AWS_DEFAULT_REGION="$region"

mkdir -p "$state_dir"
users_file="$state_dir/users"      # number of users of the run that started the machine
exec 9>"$state_dir/lock"
flock 9                             # one start or stop at a time on this machine

users() { cat "$users_file" 2>/dev/null || echo 0; }

# Ready means: the test Koha issued a Bearer token to the test client through Cloudflare Access.
# The credentials go to curl on standard input, so they never appear in the process list.
koha_ready() {
  local body
  body=$(curl -s --max-time 15 -d grant_type=client_credentials -K - \
    "${MINIOASIS_TEST_KOHA_BASE_URL%/}/api/v1/oauth/token" <<EOF_CURL
user = "$MINIOASIS_TEST_KOHA_CLIENT_ID:$MINIOASIS_TEST_KOHA_CLIENT_SECRET"
header = "CF-Access-Client-Id: $MINIOASIS_TEST_KOHA_CF_ACCESS_CLIENT_ID"
header = "CF-Access-Client-Secret: $MINIOASIS_TEST_KOHA_CF_ACCESS_CLIENT_SECRET"
header = "User-Agent: minioasis-test-koha-machine"
EOF_CURL
  ) || return 1
  python3 -c 'import json,sys; d=json.load(sys.stdin); sys.exit(0 if d.get("access_token") and str(d.get("token_type","")).lower()=="bearer" else 1)' \
    <<<"$body" 2>/dev/null
}

stop_machine() {
  aws ec2 stop-instances --instance-ids "$instance_id" >/dev/null
  rm -f "$users_file"
  echo "Stopped the test Koha machine."
}

case "${1:-}" in
  start)
    count=$(users)
    if [ "$count" -gt 0 ]; then
      echo $((count + 1)) >"$users_file"
      echo "The test Koha machine was started by this run; users now $((count + 1))."
    else
      previous=""
      for _ in $(seq 1 12); do
        if previous=$(aws ec2 start-instances --instance-ids "$instance_id" \
            --query 'StartingInstances[0].PreviousState.Name' --output text 2>/dev/null); then
          break
        fi
        previous=""
        sleep "$wait_seconds"   # the machine may still be stopping
      done
      [ -n "$previous" ] || fail "could not start the test Koha machine (the AWS call was refused or failed)."
      if [ "$previous" = "stopped" ] || [ "$previous" = "stopping" ]; then
        echo 1 >"$users_file"
        echo "Started the test Koha machine."
      else
        echo "The test Koha machine was already $previous: another session owns it, and this run will not stop it."
      fi
    fi
    for _ in $(seq 1 "$wait_tries"); do
      if koha_ready; then echo "The test Koha issued a token: it is ready."; exit 0; fi
      sleep "$wait_seconds"
    done
    count=$(users)
    if [ "$count" -gt 1 ]; then echo $((count - 1)) >"$users_file"
    elif [ "$count" -eq 1 ]; then stop_machine
    fi
    fail "the test Koha did not issue a token within the wait. Check the TS-013 credentials."
    ;;
  stop)
    count=$(users)
    if [ "$count" -eq 0 ]; then
      echo "This run did not start the test Koha machine; it stays as it is."
    elif [ "$count" -gt 1 ]; then
      echo $((count - 1)) >"$users_file"
      echo "Another user of this run still needs the test Koha machine; users now $((count - 1))."
    else
      stop_machine
    fi
    ;;
  *)
    echo "Usage: $0 start | stop" >&2
    exit 2
    ;;
esac
