#!/usr/bin/env python3
"""Run the Story-006 Godot closure probes in isolated system-temporary user roots."""

from __future__ import annotations

import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shlex
import shutil
import subprocess
import sys
import tempfile
from typing import Optional
import uuid


PROJECT_NAME = "GameFramework-at-Godot"
PROBE_ASSEMBLY = Path(".godot/mono/temp/bin/Debug/GameFramework-at-Godot.dll")
PROBE_TYPE_MARKER = b"ZzzProjectDefaultRuntimeClosureProbeExtension"
FORBIDDEN_CORE_PREFIXES = (
    "gf.project_default",
    "gf.default_flow",
    "gf.ui.default_flow",
    "gf.audio.default_flow",
    "gf.input.default_flow",
)
MANAGED_EVIDENCE_FILES = (
    "commands.txt",
    "summary.json",
    "production-user-data-fingerprint.json",
    "probe-build.log",
    "regular-build-restore.log",
    "phase-a.log",
    "phase-a.console.log",
    "phase-a.marker.txt",
    "phase-b.log",
    "phase-b.console.log",
    "phase-b.marker.txt",
    "core-only.log",
    "core-only.console.log",
    "core-only.marker.txt",
    "root-build.log",
    "test-build.log",
    "registered-runner.log",
    "story-schema.log",
    "epic-schema.log",
    "git-diff-check.log",
)


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--godot-binary", required=True, type=Path)
    parser.add_argument(
        "--evidence-dir",
        type=Path,
        default=Path("ccgs-data/production/qa/evidence/story-006-runtime-closure"),
    )
    parser.add_argument("--run-id", default="story006-runtime-closure")
    parser.add_argument("--timeout-seconds", type=int, default=120)
    return parser.parse_args()


def validate_args(args: argparse.Namespace) -> None:
    if not args.godot_binary.is_file():
        raise FileNotFoundError(f"Godot binary does not exist: {args.godot_binary}")
    if not re.fullmatch(r"[A-Za-z0-9_-]{1,48}", args.run_id):
        raise ValueError("--run-id must contain 1-48 ASCII letters, digits, '-' or '_'.")
    if args.timeout_seconds < 10 or args.timeout_seconds > 600:
        raise ValueError("--timeout-seconds must be between 10 and 600.")


def directory_fingerprint(root: Path) -> dict[str, object]:
    if not root.exists():
        return {"exists": False, "file_count": 0, "sha256": hashlib.sha256(b"missing").hexdigest()}
    digest = hashlib.sha256()
    files = sorted(path for path in root.rglob("*") if path.is_file())
    for path in files:
        digest.update(path.relative_to(root).as_posix().encode("utf-8"))
        digest.update(b"\0")
        with path.open("rb") as stream:
            for chunk in iter(lambda: stream.read(1024 * 1024), b""):
                digest.update(chunk)
    return {"exists": True, "file_count": len(files), "sha256": digest.hexdigest()}


def user_root(home: Path, xdg_data_home: Path) -> Path:
    if sys.platform == "darwin":
        return home / "Library" / "Application Support" / "Godot" / "app_userdata" / PROJECT_NAME
    if sys.platform == "win32":
        return home / "AppData" / "Roaming" / "Godot" / "app_userdata" / PROJECT_NAME
    return xdg_data_home / "godot" / "app_userdata" / PROJECT_NAME


def isolated_environment(home: Path, xdg: Path, temp_root: Path, **extra: str) -> dict[str, str]:
    environment = os.environ.copy()
    environment.update(
        {
            "HOME": str(home),
            "XDG_DATA_HOME": str(xdg),
            "TMPDIR": str(temp_root),
            **extra,
        }
    )
    return environment


def format_command(command: list[str], environment: dict[str, str], keys: tuple[str, ...]) -> str:
    assignments = [f"{key}={shlex.quote(environment[key])}" for key in keys if key in environment]
    return " ".join(assignments + [shlex.join(command)])


def run_command(
    label: str,
    command: list[str],
    environment: dict[str, str],
    cwd: Path,
    timeout_seconds: int,
    output_path: Path,
    manifest_path: Path,
    environment_keys: tuple[str, ...] = (),
    check: bool = True,
) -> subprocess.CompletedProcess[str]:
    command_line = format_command(command, environment, environment_keys)
    with manifest_path.open("a", encoding="utf-8") as manifest:
        manifest.write(f"[{label}] timeout={timeout_seconds}s\n{command_line}\n")
    try:
        result = subprocess.run(
            command,
            cwd=cwd,
            env=environment,
            text=True,
            stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT,
            timeout=timeout_seconds,
            check=False,
        )
    except subprocess.TimeoutExpired as timeout:
        timeout_output = timeout.stdout or ""
        if isinstance(timeout_output, bytes):
            timeout_output = timeout_output.decode("utf-8", errors="replace")
        output_path.write_text(timeout_output, encoding="utf-8")
        with manifest_path.open("a", encoding="utf-8") as manifest:
            manifest.write(f"exit=124; timeout=true; output={output_path}\n\n")
        raise RuntimeError(f"{label} timed out after {timeout_seconds}s") from timeout
    output_path.write_text(result.stdout, encoding="utf-8")
    with manifest_path.open("a", encoding="utf-8") as manifest:
        manifest.write(f"exit={result.returncode}; output={output_path}\n\n")
    if check and result.returncode != 0:
        raise RuntimeError(f"{label} failed with exit {result.returncode}; see {output_path}")
    return result


def validate_marker(
    log_path: Path,
    pass_prefix: str,
    fail_prefix: str,
    required_fields: tuple[str, ...],
    required_prefixes: tuple[str, ...] = (),
    forbidden_fields: tuple[str, ...] = (),
) -> str:
    text = log_path.read_text(encoding="utf-8", errors="replace")
    pass_lines = [line for line in text.splitlines() if line.startswith(pass_prefix)]
    fail_lines = [line for line in text.splitlines() if line.startswith(fail_prefix)]
    if len(pass_lines) != 1 or fail_lines:
        raise RuntimeError(f"Expected exactly one {pass_prefix} and no {fail_prefix} in {log_path}")
    marker = pass_lines[0]
    fields = set(marker.split(";")[1:])
    missing_fields = [field for field in required_fields if field not in fields]
    missing_prefixes = [prefix for prefix in required_prefixes if not any(field.startswith(prefix) for field in fields)]
    present_forbidden = [field for field in forbidden_fields if field in fields]
    if missing_fields or missing_prefixes or present_forbidden:
        raise RuntimeError(
            f"Marker contract mismatch in {log_path}: missing={missing_fields}, "
            f"missing_prefixes={missing_prefixes}, forbidden={present_forbidden}"
        )
    return marker


def validate_core_log(log_path: Path) -> None:
    text = log_path.read_text(encoding="utf-8", errors="replace")
    for prefix in FORBIDDEN_CORE_PREFIXES:
        if prefix in text:
            raise RuntimeError(f"Core-only log contains forbidden Project Default diagnostic prefix: {prefix}")


def build_godot_command(godot: Path, repo: Path, log: Path, script: str, user_args: list[str]) -> list[str]:
    return [
        str(godot),
        "--path",
        str(repo),
        "--audio-driver",
        "Dummy",
        "--log-file",
        str(log),
        "--script",
        script,
        "--",
        *user_args,
    ]


def write_marker(path: Path, marker: str) -> None:
    path.write_text(marker + "\n", encoding="utf-8")


def write_summary(evidence_dir: Path, payload: dict[str, object]) -> None:
    temporary_path = evidence_dir / "summary.json.tmp"
    temporary_path.write_text(json.dumps(payload, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    temporary_path.replace(evidence_dir / "summary.json")


def initialize_evidence(evidence_dir: Path, run_id: str) -> Path:
    evidence_dir.mkdir(parents=True, exist_ok=True)
    for name in MANAGED_EVIDENCE_FILES:
        (evidence_dir / name).unlink(missing_ok=True)
    write_summary(evidence_dir, {"status": "RUNNING", "run_id": run_id})
    manifest_path = evidence_dir / "commands.txt"
    manifest_path.write_text("", encoding="utf-8")
    return manifest_path


def main() -> int:
    args = parse_args()
    validate_args(args)
    repository_root = Path(__file__).resolve().parents[3]
    evidence_dir = (repository_root / args.evidence_dir).resolve() if not args.evidence_dir.is_absolute() else args.evidence_dir.resolve()
    manifest_path = initialize_evidence(evidence_dir, args.run_id)
    try:
        return execute_closure(args, repository_root, evidence_dir, manifest_path)
    except BaseException as error:
        write_summary(
            evidence_dir,
            {
                "status": "FAIL",
                "run_id": args.run_id,
                "error_type": type(error).__name__,
                "error": str(error),
            },
        )
        raise


def execute_closure(
    args: argparse.Namespace,
    repository_root: Path,
    evidence_dir: Path,
    manifest_path: Path,
) -> int:

    temp_root = Path(tempfile.mkdtemp(prefix=args.run_id + "-")).resolve()
    pd_home, pd_xdg = temp_root / "pd-home", temp_root / "pd-xdg"
    core_home, core_xdg = temp_root / "core-home", temp_root / "core-xdg"
    for directory in (pd_home, pd_xdg, core_home, core_xdg):
        directory.mkdir(parents=True, exist_ok=True)
    pd_id, core_id, run_token = args.run_id + "-pd", args.run_id + "-core", uuid.uuid4().hex
    pd_user_root, core_user_root = user_root(pd_home, pd_xdg), user_root(core_home, core_xdg)
    production_root = user_root(Path.home(), Path(os.environ.get("XDG_DATA_HOME", Path.home() / ".local/share")))
    production_before = directory_fingerprint(production_root)

    base_environment = os.environ.copy()
    base_environment.pop("GF_ENABLE_PD_CLOSURE_PROBE", None)
    probe_environment = base_environment | {"GF_ENABLE_PD_CLOSURE_PROBE": "true"}
    build_command = [
        "dotnet", "build", "GameFramework-at-Godot.csproj", "-t:Rebuild", "--no-restore",
        "-clp:ErrorsOnly;Summary", "/m:1", "/nodeReuse:false",
    ]
    phase_markers: tuple[str, str]
    core_marker: str
    assembly_hash_before: str
    try:
        run_command("probe-build", build_command, probe_environment, repository_root, 180, evidence_dir / "probe-build.log", manifest_path, ("GF_ENABLE_PD_CLOSURE_PROBE",))
        assembly_path = repository_root / PROBE_ASSEMBLY
        assembly_bytes = assembly_path.read_bytes()
        if PROBE_TYPE_MARKER not in assembly_bytes:
            raise RuntimeError("Conditional probe build does not contain the test-only startup extension.")
        assembly_hash_before = hashlib.sha256(assembly_bytes).hexdigest()

        phase_markers = run_project_default_phases(args, repository_root, evidence_dir, manifest_path, temp_root, pd_home, pd_xdg, pd_user_root, pd_id, run_token)
        core_marker = run_core_only(args, repository_root, evidence_dir, manifest_path, temp_root, core_home, core_xdg, core_user_root, core_id)
        assembly_hash_after = hashlib.sha256(assembly_path.read_bytes()).hexdigest()
        if assembly_hash_after != assembly_hash_before:
            raise RuntimeError("Godot probe phases did not use one unchanged managed assembly.")

    finally:
        cleanup_errors: list[str] = []
        restore_result: Optional[subprocess.CompletedProcess[str]] = None
        try:
            restore_result = run_command(
                "regular-build-restore",
                build_command,
                base_environment,
                repository_root,
                180,
                evidence_dir / "regular-build-restore.log",
                manifest_path,
                check=False,
            )
            if restore_result.returncode != 0:
                cleanup_errors.append("Regular non-probe build restoration failed.")
        except BaseException as error:
            cleanup_errors.append(f"Regular non-probe build restoration failed: {error}")

        try:
            production_after = directory_fingerprint(production_root)
            fingerprint_evidence = {
                "production_user_root": str(production_root),
                "before": production_before,
                "after": production_after,
                "unchanged": production_after == production_before,
            }
            (evidence_dir / "production-user-data-fingerprint.json").write_text(
                json.dumps(fingerprint_evidence, ensure_ascii=False, indent=2) + "\n",
                encoding="utf-8",
            )
            if production_after != production_before:
                cleanup_errors.append("Production Godot user-data fingerprint changed during isolated probes.")
        except BaseException as error:
            cleanup_errors.append(f"Production user-data fingerprint validation failed: {error}")
        finally:
            shutil.rmtree(temp_root, ignore_errors=True)

        restored_assembly = repository_root / PROBE_ASSEMBLY
        if restore_result is not None and restore_result.returncode == 0:
            try:
                if PROBE_TYPE_MARKER in restored_assembly.read_bytes():
                    cleanup_errors.append("Regular build restoration still contains the test-only probe type.")
            except BaseException as error:
                cleanup_errors.append(f"Could not validate the restored managed assembly: {error}")
        if cleanup_errors:
            raise RuntimeError(" ".join(cleanup_errors))

    engineering_checks = run_engineering_checks(
        repository_root,
        evidence_dir,
        manifest_path,
        base_environment,
    )
    summary = {
        "status": "PASS",
        "run_id": args.run_id,
        "temp_namespace_created": True,
        "project_default_user_root": str(pd_user_root),
        "core_only_user_root": str(core_user_root),
        "assembly_sha256": assembly_hash_before,
        "production_user_root": str(production_root),
        "production_before": production_before,
        "production_after": production_after,
        "phase_a_marker": phase_markers[0],
        "phase_b_marker": phase_markers[1],
        "core_only_marker": core_marker,
        "engineering_checks": engineering_checks,
    }
    write_summary(evidence_dir, summary)
    print("GF_STORY006_HARNESS:PASS;run_id=" + args.run_id + ";evidence_dir=" + str(evidence_dir))
    return 0


def run_project_default_phases(
    args: argparse.Namespace,
    repo: Path,
    evidence: Path,
    manifest: Path,
    temp_root: Path,
    home: Path,
    xdg: Path,
    expected_user_root: Path,
    isolation_id: str,
    run_token: str,
) -> tuple[str, str]:
    environment = isolated_environment(home, xdg, temp_root, GF_ENABLE_PD_CLOSURE_PROBE="true")
    common_args = [
        "--gf-isolation-id=" + isolation_id,
        "--gf-expected-user-root=" + str(expected_user_root),
        "--gf-temp-root=" + str(temp_root),
        "--gf-run-token=" + run_token,
    ]
    markers: list[str] = []
    for phase in ("A", "B"):
        engine_log = evidence / f"phase-{phase.lower()}.log"
        command = build_godot_command(
            args.godot_binary.resolve(), repo, engine_log,
            "res://tests/integration/godot/project_default_runtime_closure_probe.gd",
            ["--gf-pd-phase=" + phase, *common_args],
        )
        command[1:1] = ["--resolution", "640x360"]
        run_command(
            "project-default-phase-" + phase,
            command,
            environment,
            repo,
            args.timeout_seconds,
            evidence / f"phase-{phase.lower()}.console.log",
            manifest,
            ("GF_ENABLE_PD_CLOSURE_PROBE", "HOME", "XDG_DATA_HOME", "TMPDIR"),
        )
        required_fields = (
            f"phase={phase}",
            f"isolation_id={isolation_id}",
            "user_root_verified=true",
            "procedure_sequence=default.bootstrap->default.config_settings->default.loading->default.enter_main",
            "active_scene_key=scene.default.main_menu",
            "active_scene_path=res://scenes/default/MainMenu.tscn",
            "capabilities=Flow:ProjectDefault+Ready,UI:ProjectDefault+Ready,Audio:ProjectDefault+Ready,Input:ProjectDefault+Ready",
            "loading=0->65->100",
            "home_uiform=true",
            "route=Home->Guide->Home",
            "audio_key=audio.default.ui.ready",
            "audio_result=Playing",
            "settings_ready=true",
            "gf_log_health=Healthy",
            "locale=zh_TW",
            "locale_key=locale.current",
            "locale_persisted=true",
            "save_slot=gf-pd-closure",
            "save_status=Succeeded",
            "restore=false" if phase == "A" else "restore=true",
            "run_token_persisted=true" if phase == "A" else "run_token_verified=true",
        )
        if phase == "B":
            required_fields += ("restored_module=project_default.runtime",)
        marker = validate_marker(
            engine_log,
            "GF_PD_CLOSURE:PASS;",
            "GF_PD_CLOSURE:FAIL;",
            required_fields,
            required_prefixes=("godot=4.7-", "display_server=", "input_version_before=", "input_version_after=", "input_version_delta="),
            forbidden_fields=("display_server=headless",),
        )
        write_marker(evidence / f"phase-{phase.lower()}.marker.txt", marker)
        markers.append(marker)
    return markers[0], markers[1]


def run_core_only(
    args: argparse.Namespace,
    repo: Path,
    evidence: Path,
    manifest: Path,
    temp_root: Path,
    home: Path,
    xdg: Path,
    expected_user_root: Path,
    isolation_id: str,
) -> str:
    environment = isolated_environment(
        home, xdg, temp_root,
        GF_ENABLE_PD_CLOSURE_PROBE="true",
        GF_CORE_ONLY="true",
    )
    engine_log = evidence / "core-only.log"
    command = build_godot_command(
        args.godot_binary.resolve(), repo, engine_log,
        "res://tests/integration/godot/core_only_runtime_probe.gd",
        [
            "--gf-core-only",
            "--gf-isolation-id=" + isolation_id,
            "--gf-expected-user-root=" + str(expected_user_root),
            "--gf-temp-root=" + str(temp_root),
        ],
    )
    command.insert(1, "--headless")
    run_command(
        "core-only",
        command,
        environment,
        repo,
        args.timeout_seconds,
        evidence / "core-only.console.log",
        manifest,
        ("GF_ENABLE_PD_CLOSURE_PROBE", "GF_CORE_ONLY", "HOME", "XDG_DATA_HOME", "TMPDIR"),
    )
    marker = validate_marker(
        engine_log,
        "GF_CORE_ONLY_PROBE:PASS;",
        "GF_CORE_ONLY_PROBE:FAIL;",
        (
            "display_server=headless",
            f"isolation_id={isolation_id}",
            "user_root_verified=true",
            "root_instantiated=true",
            "boot_state=Booted",
            "project_default_service_descriptor_count=0",
            "procedure_service_available=true",
            "current_procedure_id=framework.idle",
            "project_default_procedure_count=0",
            "config_service_available=true",
            "config_loaded=true",
            "resource_service_available=true",
            "ui_service_available=true",
        ),
        required_prefixes=("godot=4.7-", "service_descriptor_count=", "required_core_descriptor_count="),
    )
    validate_core_log(engine_log)
    validate_core_log(evidence / "core-only.console.log")
    write_marker(evidence / "core-only.marker.txt", marker)
    return marker


def run_engineering_checks(
    repo: Path,
    evidence: Path,
    manifest: Path,
    environment: dict[str, str],
) -> dict[str, object]:
    commands = (
        ("root-build", ["dotnet", "build", "GameFramework-at-Godot.csproj", "--no-restore", "-clp:ErrorsOnly;Summary", "/m:1", "/nodeReuse:false"]),
        ("test-build", ["dotnet", "build", "tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj", "--no-restore", "-clp:ErrorsOnly;Summary", "/m:1", "/nodeReuse:false"]),
        ("registered-runner", ["dotnet", "run", "--project", "tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj", "--no-build"]),
        ("story-schema", ["bash", ".ccgs-core/hooks/verify-schema.sh", "ccgs-data/production/epics/gf-project-default-runtime-wiring-closure/story-006-godot-47-default-runtime-closure-evidence.md", "story"]),
        ("epic-schema", ["bash", ".ccgs-core/hooks/verify-schema.sh", "ccgs-data/production/epics/gf-project-default-runtime-wiring-closure/EPIC.md", "epic"]),
        ("git-diff-check", ["git", "diff", "--check"]),
    )
    for label, command in commands:
        run_command(label, command, environment, repo, 180, evidence / f"{label}.log", manifest)

    runner_text = (evidence / "registered-runner.log").read_text(encoding="utf-8", errors="replace")
    pass_count = sum(line.startswith("PASS ") for line in runner_text.splitlines())
    fail_count = sum(line.startswith("FAIL ") for line in runner_text.splitlines())
    skip_count = sum(line.startswith("SKIP ") for line in runner_text.splitlines())
    if pass_count == 0 or fail_count != 0 or skip_count != 0:
        raise RuntimeError("Registered runner did not produce an all-PASS non-zero result set.")
    return {
        "root_build": "PASS",
        "test_build": "PASS",
        "runner_pass": pass_count,
        "runner_fail": fail_count,
        "runner_skip": skip_count,
        "story_schema": "PASS",
        "epic_schema": "PASS",
        "git_diff_check": "PASS",
    }


if __name__ == "__main__":
    raise SystemExit(main())
