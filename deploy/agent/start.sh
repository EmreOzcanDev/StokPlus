#!/bin/bash
# Based on https://learn.microsoft.com/azure/devops/pipelines/agents/docker (Linux agent).
set -e

if [ -z "${AZP_URL}" ]; then
  echo 1>&2 "error: missing AZP_URL environment variable"
  exit 1
fi

if [ -z "${AZP_TOKEN_FILE}" ]; then
  if [ -z "${AZP_TOKEN}" ]; then
    echo 1>&2 "error: missing AZP_TOKEN or AZP_TOKEN_FILE environment variable"
    exit 1
  fi
  AZP_TOKEN_FILE="/azp/.token"
  echo -n "${AZP_TOKEN}" > "${AZP_TOKEN_FILE}"
fi
unset AZP_TOKEN

# Tolerates a BOM / trailing newline from a hand-edited token file.
token() { sed '1s/^\xEF\xBB\xBF//' "${AZP_TOKEN_FILE}" | tr -d '\r\n\t '; }

# Keep the PAT out of job environments.
export VSO_AGENT_IGNORE="AZP_TOKEN,AZP_TOKEN_FILE"

cleanup() {
  trap "" EXIT
  if [ -e ./config.sh ]; then
    echo "Removing agent registration..."
    ./config.sh remove --unattended --auth PAT --token "$(token)" || true
  fi
}

echo "1. Finding the latest agent package..."
AZP_AGENT_PACKAGES=$(curl -LsS -u "user:$(token)" -H "Accept:application/json" \
  "${AZP_URL}/_apis/distributedtask/packages/agent?platform=${TARGETARCH}&top=1")
AZP_AGENT_PACKAGE_LATEST_URL=$(echo "${AZP_AGENT_PACKAGES}" | jq -r ".value[0].downloadUrl")
if [ -z "${AZP_AGENT_PACKAGE_LATEST_URL}" ] || [ "${AZP_AGENT_PACKAGE_LATEST_URL}" == "null" ]; then
  echo 1>&2 "error: could not determine a matching agent package (check AZP_URL and the PAT's Agent Pools scope)"
  exit 1
fi

echo "2. Downloading and extracting the agent..."
curl -LsS "${AZP_AGENT_PACKAGE_LATEST_URL}" | tar -xz & wait $!
source ./env.sh

trap "cleanup; exit 0" EXIT
trap "cleanup; exit 130" INT
trap "cleanup; exit 143" TERM

echo "3. Configuring the agent..."
./config.sh --unattended \
  --agent "${AZP_AGENT_NAME:-$(hostname)}" \
  --url "${AZP_URL}" \
  --auth PAT --token "$(token)" \
  --pool "${AZP_POOL:-Default}" \
  --work "${AZP_WORK:-_work}" \
  --replace --acceptTeeEula & wait $!

echo "4. Running the agent..."
chmod +x ./run.sh
./run.sh "$@" & wait $!
