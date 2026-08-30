#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd -- "${SCRIPT_DIR}/.." && pwd)"

LUBAN_DLL="${PROJECT_ROOT}/.godot/gfg_tools/luban/Luban.dll"
CONF_ROOT="${SCRIPT_DIR}/Config"

OUTPUT_CODE_PATH="addons/game_framework/generated/config"
OUTPUT_DATA_PATH="addons/game_framework/generated/config/bin"
OUTPUT_CODE_RES_PATH="res://addons/game_framework/generated/config/"
OUTPUT_DATA_RES_PATH="res://addons/game_framework/generated/config/bin/"
OUTPUT_CODE_DIR="${PROJECT_ROOT}/${OUTPUT_CODE_PATH}"
OUTPUT_DATA_DIR="${PROJECT_ROOT}/${OUTPUT_DATA_PATH}"
UID_BACKUP_DIR="$(mktemp -d "${TMPDIR:-/tmp}/gf-luban-uids.XXXXXX")"

cleanup() {
    rm -rf "${UID_BACKUP_DIR}"
}
trap cleanup EXIT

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

backup_uid_files() {
    if [ ! -d "${OUTPUT_CODE_DIR}" ]; then
        return
    fi

    while IFS= read -r -d '' uid_file; do
        relative_path="${uid_file#"${OUTPUT_CODE_DIR}/"}"
        mkdir -p "${UID_BACKUP_DIR}/$(dirname "${relative_path}")"
        cp "${uid_file}" "${UID_BACKUP_DIR}/${relative_path}"
    done < <(find "${OUTPUT_CODE_DIR}" -name '*.uid' -type f -print0)
}

restore_uid_files() {
    if [ ! -d "${UID_BACKUP_DIR}" ]; then
        return
    fi

    while IFS= read -r -d '' uid_file; do
        relative_path="${uid_file#"${UID_BACKUP_DIR}/"}"
        mkdir -p "${OUTPUT_CODE_DIR}/$(dirname "${relative_path}")"
        cp "${uid_file}" "${OUTPUT_CODE_DIR}/${relative_path}"
    done < <(find "${UID_BACKUP_DIR}" -name '*.uid' -type f -print0)
}

normalize_generated_code() {
    if [ ! -d "${OUTPUT_CODE_DIR}" ]; then
        return
	fi

	find "${OUTPUT_CODE_DIR}" -name '*.cs' -type f -print0 \
		| xargs -0 env LC_ALL=C perl -0pi -e 's/[ \t]+(\r?\n)/$1/g; s/(\r?\n){2,}\z/\n/g'
}

backup_uid_files
set +e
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
exit_code=$?
set -e

restore_uid_files
if [ "${exit_code}" -eq 0 ]; then
    normalize_generated_code
fi
exit "${exit_code}"
