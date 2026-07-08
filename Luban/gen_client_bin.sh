#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd -- "${SCRIPT_DIR}/.." && pwd)"

LUBAN_DLL="${SCRIPT_DIR}/Tools/Luban/Luban.dll"
CONF_ROOT="${SCRIPT_DIR}/Config"

OUTPUT_CODE_PATH="addons/game_framework/generated/config"
OUTPUT_DATA_PATH="addons/game_framework/generated/config/bin"
OUTPUT_CODE_RES_PATH="res://addons/game_framework/generated/config/"
OUTPUT_DATA_RES_PATH="res://addons/game_framework/generated/config/bin/"
OUTPUT_CODE_DIR="${PROJECT_ROOT}/${OUTPUT_CODE_PATH}"
OUTPUT_DATA_DIR="${PROJECT_ROOT}/${OUTPUT_DATA_PATH}"

print_paths() {
    printf 'outputCodePath=%s\n' "${OUTPUT_CODE_PATH}"
    printf 'outputDataPath=%s\n' "${OUTPUT_DATA_PATH}"
    printf 'outputCodeResPath=%s\n' "${OUTPUT_CODE_RES_PATH}"
    printf 'outputDataResPath=%s\n' "${OUTPUT_DATA_RES_PATH}"
}

case "${1:-}" in
    --dry-run|--print-paths)
        print_paths
        exit 0
        ;;
esac

if [ ! -f "${LUBAN_DLL}" ]; then
    printf 'Luban tool missing: %s\n' "${LUBAN_DLL}" >&2
    exit 1
fi

mkdir -p "${OUTPUT_CODE_DIR}" "${OUTPUT_DATA_DIR}"

dotnet "${LUBAN_DLL}" \
    --conf "${CONF_ROOT}/luban.conf" \
    -t client \
    -c cs-bin \
    -d bin \
    -x outputDataDir="${OUTPUT_DATA_DIR}" \
    -x outputCodeDir="${OUTPUT_CODE_DIR}" \
    -x pathValidator.rootDir="${PROJECT_ROOT}" \
    -x l10n.provider=default \
    -x l10n.textFile.path="${CONF_ROOT}/Datas/l10n/Localization.xlsx" \
    -x l10n.textFile.keyFieldName=key
