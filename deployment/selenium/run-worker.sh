#!/usr/bin/env bash
set -euo pipefail

# A manual Container Apps Job receives a server-created GUID.
# Reject missing/invalid input before starting either .NET process.
run_id="${HFI_WORKER_RUN_ID:-}"
if [[ ! "$run_id" =~ ^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$ ]]; then
    echo "HFI_WORKER_RUN_ID must be a valid GUID." >&2
    exit 2
fi
run_id="${run_id,,}"
if [[ "$run_id" == "00000000-0000-0000-0000-000000000000" ]]; then
    echo "The run ID must not be empty." >&2
    exit 2
fi

# Start the existing legacy application on a private loopback address.
# The public App Service is not contacted by the Selenium worker.
export HFI_CONTAINER=1
export ASPNETCORE_ENVIRONMENT=Production
export DOTNET_ENVIRONMENT=Production
export ASPNETCORE_URLS=http://127.0.0.1:5253
export Demo__WorkerRunId="$run_id"
export DOTNET_CLI_TELEMETRY_OPTOUT=1

(
    cd /app/portal
    exec dotnet Hfi.BankingLab.Portal.dll
) &
portal_pid=$!

cleanup() {
    kill "$portal_pid" 2>/dev/null || true
    wait "$portal_pid" 2>/dev/null || true
}
trap cleanup EXIT
trap 'exit 143' TERM
trap 'exit 130' INT

# A ready HTTP 200 from the actual run-scoped queue proves both
# application startup and synthetic dataset initialization.
queue_url="http://127.0.0.1:5253/Demo/LegacyQueue/$run_id"
ready=false
for ((attempt=1; attempt<=30; attempt++)); do
    if ! kill -0 "$portal_pid" 2>/dev/null; then
        echo "Legacy portal exited before becoming ready." >&2
        exit 1
    fi
    status="$(curl --silent --max-time 1 --output /dev/null --write-out '%{http_code}' "$queue_url" || true)"
    if [[ "$status" == "200" ]]; then
        ready=true
        break
    fi
    sleep 1
done
if [[ "$ready" != true ]]; then
    echo "Legacy portal readiness check timed out." >&2
    exit 1
fi

# Bound execution time independently of the future Azure job timeout.
# The runner preserves its existing exit code and artifact format.
cd /app
timeout --signal=TERM --kill-after=5s 150s \
    dotnet /app/automation/Hfi.BankingLab.Automation.dll \
    --demo --run-id "$run_id" --unattended
