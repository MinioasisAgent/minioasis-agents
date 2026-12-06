#!/usr/bin/env bash
# Access: Level 2
# Last Updated: 2026-12-06
# Starts or stops the EC2 machine that runs the test Koha (TS-013). The IAM user may only
# start and stop it. Usage: scripts/test-koha-machine.sh start | stop
#   start: starts the machine and waits until the test Koha answers (at most 10 minutes).
#          If the machine was already running, someone else is using it: this session
#          then must not stop it, and `stop` does nothing.
#   stop:  stops the machine, only if `start` in this session started it.
# Needs: the AWS CLI, AWS_ACCESS_KEY_ID, AWS_SECRET_ACCESS_KEY, MINIOASIS_TEST_KOHA_EC2_ARN
# (arn:aws:ec2:<region>:<account>:instance/<id>), and the MINIOASIS_TEST_KOHA_* variables of TS-013.
# Prints no secret.
set -euo pipefail

marker="${TMPDIR:-/tmp}/minioasis-test-koha-started-here"
: "${MINIOASIS_TEST_KOHA_EC2_ARN:?is not set}"
IFS=: read -r _ _ _ region _ resource <<<"$MINIOASIS_TEST_KOHA_EC2_ARN"
instance_id="${resource#instance/}"
[ -n "$region" ] && [ "$instance_id" != "$resource" ] || { echo "MINIOASIS_TEST_KOHA_EC2_ARN is not an EC2 instance ARN." >&2; exit 1; }
export AWS_DEFAULT_REGION="$region"
command -v aws >/dev/null || { echo "The AWS CLI is missing: pip install awscli" >&2; exit 1; }

koha_answers() {
  local code
  code=$(curl -s -o /dev/null -w '%{http_code}' --max-time 15 \
    -H "CF-Access-Client-Id: ${MINIOASIS_TEST_KOHA_CF_ACCESS_CLIENT_ID}" \
    -H "CF-Access-Client-Secret: ${MINIOASIS_TEST_KOHA_CF_ACCESS_CLIENT_SECRET}" \
    -H "User-Agent: minioasis-test-koha-machine" \
    "${MINIOASIS_TEST_KOHA_BASE_URL%/}/api/v1/" || true)
  case "$code" in 000|502|503|504|521|522|523|530) return 1 ;; *) return 0 ;; esac
}

case "${1:-}" in
  start)
    previous=""
    for _ in $(seq 1 12); do
      if previous=$(aws ec2 start-instances --instance-ids "$instance_id" \
          --query 'StartingInstances[0].PreviousState.Name' --output text 2>/dev/null); then
        break
      fi
      sleep 10   # the machine is still stopping
    done
    [ -n "$previous" ] || { echo "Could not start the test Koha machine." >&2; exit 1; }
    if [ "$previous" = "stopped" ] || [ "$previous" = "stopping" ]; then
      touch "$marker"
      echo "Started the test Koha machine."
    else
      echo "The test Koha machine was already $previous: someone else is using it; do not stop it."
    fi
    for _ in $(seq 1 60); do
      if koha_answers; then echo "The test Koha answers."; exit 0; fi
      sleep 10
    done
    echo "The test Koha did not answer within 10 minutes." >&2
    exit 1
    ;;
  stop)
    if [ ! -f "$marker" ]; then
      echo "This session did not start the test Koha machine; it stays as it is."
      exit 0
    fi
    aws ec2 stop-instances --instance-ids "$instance_id" >/dev/null
    rm -f "$marker"
    echo "Stopped the test Koha machine."
    ;;
  *)
    echo "Usage: $0 start | stop" >&2
    exit 2
    ;;
esac
