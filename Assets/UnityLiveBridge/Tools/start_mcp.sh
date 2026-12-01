#!/usr/bin/env sh
set -eu
bridge_dir=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
exec python3 "$bridge_dir/bridge_server.py" --project "$bridge_dir/../../.." "$@"
