#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd -- "${SCRIPT_DIR}/.." && pwd)"
GODOT_BIN="${GODOT_BIN:-}"

if [ -z "${GODOT_BIN}" ]; then
    printf '请通过 GODOT_BIN 指定 Godot 4.7 .NET 可执行文件。\n' >&2
    exit 2
fi

cd "${PROJECT_ROOT}"
dotnet restore GameFramework-at-Godot.sln
dotnet build GameFramework-at-Godot.sln --no-restore

if [ "${1:-}" = "--include-private-evidence" ]; then
    dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build -- --include-private-evidence
else
    dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build
fi

dotnet run \
    --project src/GameFrameworkManager.Cli/GameFrameworkManager.Cli.csproj \
    --no-build \
    -- \
    . \
    core-validate \
    --godot-bin \
    "${GODOT_BIN}"
