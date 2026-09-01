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
PROJECT_DEFAULT_CODE_PATH="packages/project_default/payload/generated/config"
PROJECT_DEFAULT_DATA_PATH="packages/project_default/payload/generated/config/bin"
PROJECT_DEFAULT_CODE_RES_PATH="res://packages/project_default/payload/generated/config/"
PROJECT_DEFAULT_DATA_RES_PATH="res://packages/project_default/payload/generated/config/bin/"
PROJECT_DEFAULT_CODE_DIR="${PROJECT_ROOT}/${PROJECT_DEFAULT_CODE_PATH}"
PROJECT_DEFAULT_DATA_DIR="${PROJECT_ROOT}/${PROJECT_DEFAULT_DATA_PATH}"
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
    printf 'projectDefaultCodePath=%s\n' "${PROJECT_DEFAULT_CODE_PATH}"
    printf 'projectDefaultDataPath=%s\n' "${PROJECT_DEFAULT_DATA_PATH}"
    printf 'projectDefaultCodeResPath=%s\n' "${PROJECT_DEFAULT_CODE_RES_PATH}"
    printf 'projectDefaultDataResPath=%s\n' "${PROJECT_DEFAULT_DATA_RES_PATH}"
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

mkdir -p "${OUTPUT_CODE_DIR}" "${OUTPUT_DATA_DIR}" "${PROJECT_DEFAULT_CODE_DIR}" "${PROJECT_DEFAULT_DATA_DIR}"

backup_uid_files() {
    local source_dir="$1"
    local backup_dir="$2"
    if [ ! -d "${source_dir}" ]; then
        return
    fi

    while IFS= read -r -d '' uid_file; do
        relative_path="${uid_file#"${source_dir}/"}"
        mkdir -p "${backup_dir}/$(dirname "${relative_path}")"
        cp "${uid_file}" "${backup_dir}/${relative_path}"
    done < <(find "${source_dir}" -name '*.uid' -type f -print0)
}

restore_uid_files() {
    local backup_dir="$1"
    local target_dir="$2"
    if [ ! -d "${backup_dir}" ]; then
        return
    fi

    while IFS= read -r -d '' uid_file; do
        relative_path="${uid_file#"${backup_dir}/"}"
        mkdir -p "${target_dir}/$(dirname "${relative_path}")"
        cp "${uid_file}" "${target_dir}/${relative_path}"
    done < <(find "${backup_dir}" -name '*.uid' -type f -print0)
}

normalize_generated_code() {
    local source_dir="$1"
    if [ ! -d "${source_dir}" ]; then
        return
	fi

	find "${source_dir}" -name '*.cs' -type f -print0 \
		| xargs -0 env LC_ALL=C perl -0pi -e 's/[ \t]+(\r?\n)/$1/g; s/(\r?\n){2,}\z/\n/g'
}

move_project_default_outputs() {
    rm -rf "${PROJECT_DEFAULT_CODE_DIR}/ProjectDefault" "${PROJECT_DEFAULT_CODE_DIR}/L10N"
    mv "${OUTPUT_CODE_DIR}/ProjectDefault" "${PROJECT_DEFAULT_CODE_DIR}/ProjectDefault"
    mv "${OUTPUT_CODE_DIR}/L10N" "${PROJECT_DEFAULT_CODE_DIR}/L10N"

    find "${PROJECT_DEFAULT_DATA_DIR}" -maxdepth 1 -type f \
        \( -name 'projectdefault_*.bytes' -o -name 'l10n_*.bytes' \) -delete
    find "${OUTPUT_DATA_DIR}" -maxdepth 1 -type f \
        \( -name 'projectdefault_*.bytes' -o -name 'l10n_*.bytes' \) \
        -exec mv {} "${PROJECT_DEFAULT_DATA_DIR}/" \;
}

backup_uid_files "${OUTPUT_CODE_DIR}" "${UID_BACKUP_DIR}/core"
backup_uid_files "${PROJECT_DEFAULT_CODE_DIR}" "${UID_BACKUP_DIR}/project-default"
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

restore_uid_files "${UID_BACKUP_DIR}/core" "${OUTPUT_CODE_DIR}"
if [ "${exit_code}" -eq 0 ]; then
    move_project_default_outputs
    restore_uid_files "${UID_BACKUP_DIR}/project-default" "${PROJECT_DEFAULT_CODE_DIR}"
    normalize_generated_code "${OUTPUT_CODE_DIR}"
    normalize_generated_code "${PROJECT_DEFAULT_CODE_DIR}"
fi
exit "${exit_code}"
