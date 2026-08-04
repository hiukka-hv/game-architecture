#!/usr/bin/env python3
"""Query a Unity Architect manifest or build a bounded feature context pack."""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path
from typing import Any, Iterable, Optional, Tuple

sys.dont_write_bytecode = True

from architecture_context import build_feature_context
from architecture_application import (
    build_application_receipt,
    build_application_report,
    load_application_receipt,
    save_application_receipt,
    verify_application_receipt,
    verification_is_pending,
)
from architecture_design import build_design_proposal
from architecture_doctor import architecture_doctor
from architecture_evaluation import (
    evaluate_architecture_scenarios,
    load_evaluation_scenarios,
)
from architecture_plan import build_feature_plan
from architecture_profile import load_architecture_profile
from architecture_proposal import load_proposal, validate_mutation_proposal
from architecture_review import build_source_review
from architecture_runner import (
    apply_agent_response,
    load_agent_response,
    load_provider_config,
    prepare_agent_run,
    prepare_agent_run_from_proposal,
    run_agent_provider,
    validate_agent_response,
)
from architecture_scaffold import build_proposal_scaffold


ARCHITECTURE_EXTENSIONS = {
    ".asmdef",
    ".asset",
    ".cs",
    ".meta",
    ".unity",
}


def find_project_root(start: Path) -> Path:
    for candidate in (start, *start.parents):
        if (candidate / "Assets").is_dir() and (
            candidate / "ProjectSettings"
        ).is_dir():
            return candidate
    raise RuntimeError(
        "Unity project root was not found. Run inside the project or pass "
        "--project-root."
    )


def resolve_manifest_path(
    project_root: Path,
    manifest_arg: Optional[str],
) -> Path:
    return (
        Path(manifest_arg).resolve()
        if manifest_arg
        else project_root
        / "Library"
        / "UnityArchitect"
        / "Architecture"
        / "manifest.json"
    )


def load_manifest(
    project_root: Path,
    manifest_arg: Optional[str],
) -> Tuple[Path, dict]:
    manifest_path = resolve_manifest_path(
        project_root,
        manifest_arg,
    )
    if not manifest_path.is_file():
        raise RuntimeError(
            f"Architecture manifest is missing: {manifest_path}. "
            "Export it from Unity before querying."
        )

    with manifest_path.open("r", encoding="utf-8") as stream:
        return manifest_path, json.load(stream)


def find_stale_inputs(
    project_root: Path,
    manifest_path: Path,
    limit: int = 5,
) -> list[str]:
    manifest_time = manifest_path.stat().st_mtime
    roots = (
        project_root / "Assets" / "Game",
        project_root / "Assets" / "Scenes",
        project_root / "Assets" / "UnityArchitect",
    )
    result: list[str] = []

    for root in roots:
        if not root.is_dir():
            continue
        for path in root.rglob("*"):
            if (
                path.is_file()
                and path.suffix.lower() in ARCHITECTURE_EXTENSIONS
                and path.stat().st_mtime > manifest_time
            ):
                result.append(path.relative_to(project_root).as_posix())
                if len(result) >= limit:
                    return result

    return result


def contains(value: Any, query: str) -> bool:
    return query.casefold() in str(value or "").casefold()


def limited(values: Iterable[Any], maximum: int) -> list[Any]:
    result = []
    for value in values:
        if len(result) >= maximum:
            break
        result.append(value)
    return result


def scene_entries(manifest: dict) -> Iterable[dict]:
    for catalog in manifest.get("sceneCatalogs", []):
        for scene in catalog.get("scenes", []):
            yield scene


def phase_entries(manifest: dict) -> Iterable[dict]:
    for pipeline in manifest.get("gameFlowPipelines", []):
        for phase in pipeline.get("phases", []):
            yield phase


def asset_label(asset: Optional[dict]) -> str:
    if not asset:
        return ""
    return asset.get("type") or asset.get("name") or ""


def command_summary(manifest: dict, maximum: int) -> dict:
    validation = manifest.get("validation", [])
    issues = [entry for entry in validation if not entry.get("success", False)]

    scenes = [
        {
            "id": scene.get("id"),
            "address": scene.get("address"),
            "persistent": scene.get("persistent"),
            "scope": scene.get("detectedServiceScope"),
        }
        for scene in scene_entries(manifest)
    ]
    phases = [
        {
            "name": phase.get("name"),
            "mode": phase.get("executionMode"),
            "weight": phase.get("totalProgressWeight"),
            "steps": len(phase.get("steps", [])),
            "scope": asset_label(phase.get("executionScope")),
        }
        for phase in phase_entries(manifest)
    ]

    return {
        "schemaVersion": manifest.get("schemaVersion"),
        "generatedAtUtc": manifest.get("generatedAtUtc"),
        "projectFingerprint": manifest.get("projectFingerprint"),
        "counts": {
            "assemblies": len(manifest.get("assemblies", [])),
            "modules": len(manifest.get("modules", [])),
            "types": len(manifest.get("typeIndex", [])),
            "sceneCatalogs": len(manifest.get("sceneCatalogs", [])),
            "scenes": len(list(scene_entries(manifest))),
            "gameFlowPipelines": len(
                manifest.get("gameFlowPipelines", [])
            ),
            "validationChecks": len(validation),
            "validationIssues": len(issues),
        },
        "scenes": limited(scenes, maximum),
        "gameFlowPhases": limited(phases, maximum),
        "issues": limited(issues, maximum),
    }


def command_flow(manifest: dict, query: str | None, maximum: int) -> list[dict]:
    phases = list(phase_entries(manifest))
    if query:
        phases = [
            phase
            for phase in phases
            if contains(phase.get("name"), query)
        ]
    return limited(phases, maximum)


def command_scene(manifest: dict, query: str, maximum: int) -> list[dict]:
    matches = (
        scene
        for scene in scene_entries(manifest)
        if contains(scene.get("id"), query)
        or contains(scene.get("address"), query)
        or contains(scene.get("sceneAsset", {}).get("assetPath"), query)
    )
    return limited(matches, maximum)


def command_module(manifest: dict, query: str, maximum: int) -> list[dict]:
    matches = (
        module
        for module in manifest.get("modules", [])
        if contains(module.get("typeName"), query)
        or contains(module.get("displayName"), query)
        or contains(module.get("assembly"), query)
    )
    return limited(matches, maximum)


def command_type(manifest: dict, query: str, maximum: int) -> list[dict]:
    matches = (
        entry
        for entry in manifest.get("typeIndex", [])
        if contains(entry.get("fullName"), query)
        or contains(entry.get("sourcePath"), query)
        or any(contains(category, query) for category in entry.get("categories", []))
    )
    return limited(matches, maximum)


def command_validation(
    manifest: dict,
    include_success: bool,
    maximum: int,
) -> list[dict]:
    matches = (
        entry
        for entry in manifest.get("validation", [])
        if include_success or not entry.get("success", False)
    )
    return limited(matches, maximum)


def command_search(manifest: dict, query: str, maximum: int) -> list[dict]:
    hits: list[dict] = []

    def add(kind: str, name: Any, path: Any = "") -> None:
        if len(hits) < maximum:
            hits.append({"kind": kind, "name": name, "path": path})

    for module in manifest.get("modules", []):
        if contains(module, query):
            add("module", module.get("typeName"), module.get("assembly"))

    for entry in manifest.get("typeIndex", []):
        if contains(entry, query):
            add("type", entry.get("fullName"), entry.get("sourcePath"))

    for scene in scene_entries(manifest):
        if contains(scene, query):
            add(
                "scene",
                scene.get("id"),
                scene.get("sceneAsset", {}).get("assetPath"),
            )

    for phase in phase_entries(manifest):
        if contains(phase, query):
            add("gameFlowPhase", phase.get("name"))

    for validation in manifest.get("validation", []):
        if contains(validation, query):
            add(
                "validation",
                validation.get("title"),
                validation.get("assetPath"),
            )

    return hits


def command_context(
    manifest: dict,
    request: str,
    maximum: int,
) -> dict:
    return build_feature_context(manifest, request, maximum)


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description="Query a Unity Architect manifest or build feature context."
    )
    parser.add_argument("--project-root")
    parser.add_argument("--manifest")
    parser.add_argument("--profile")
    parser.add_argument("--max-results", type=int, default=20)

    commands = parser.add_subparsers(dest="command", required=True)
    doctor = commands.add_parser("doctor")
    doctor.add_argument("--compact", action="store_true")
    evaluate = commands.add_parser("evaluate")
    evaluate.add_argument(
        "--allow-stale",
        action="store_true",
        help="Run project scenarios while retaining stale evidence flags.",
    )
    summary = commands.add_parser("summary")
    summary.add_argument("--compact", action="store_true")

    flow = commands.add_parser("flow")
    flow.add_argument("query", nargs="?")

    scene = commands.add_parser("scene")
    scene.add_argument("query")

    module = commands.add_parser("module")
    module.add_argument("query")

    type_query = commands.add_parser("type")
    type_query.add_argument("query")

    validation = commands.add_parser("validation")
    validation.add_argument(
        "--all",
        action="store_true",
        help="Include successful validation checks.",
    )

    search = commands.add_parser("search")
    search.add_argument("query")

    context = commands.add_parser("context")
    context.add_argument("request")

    plan = commands.add_parser("plan")
    plan.add_argument("request")

    review = commands.add_parser("review")
    review.add_argument("request")

    scaffold = commands.add_parser("scaffold-proposal")
    scaffold.add_argument("request")

    design = commands.add_parser("design-proposal")
    design.add_argument("request")

    prepare_run = commands.add_parser("prepare-run")
    prepare_run.add_argument("request")
    prepare_run.add_argument("--proposal")

    run_agent = commands.add_parser("run-agent")
    run_agent.add_argument("request")
    run_agent.add_argument("--proposal")
    run_agent.add_argument(
        "--provider-config",
        default=".agents/agent-runner.local.json",
    )

    validate_response = commands.add_parser("validate-agent-response")
    validate_response.add_argument("request")
    validate_response.add_argument("response")
    validate_response.add_argument("--proposal")

    apply_response = commands.add_parser("apply-agent-response")
    apply_response.add_argument("request")
    apply_response.add_argument("response")
    apply_response.add_argument("--proposal")
    apply_response.add_argument("--approval-code", required=True)
    apply_response.add_argument(
        "--verify",
        action="store_true",
        help=(
            "Wait for Unity project files and compile affected assemblies "
            "after the exact response is applied."
        ),
    )
    apply_response.add_argument(
        "--verify-wait-seconds",
        type=int,
        default=30,
    )
    apply_response.add_argument(
        "--compile-timeout-seconds",
        type=int,
        default=180,
    )
    apply_response.add_argument(
        "--manifest-wait-seconds",
        type=int,
        default=45,
    )
    apply_response.add_argument("--compact", action="store_true")

    verify_application = commands.add_parser(
        "verify-agent-application"
    )
    verify_application.add_argument("receipt")
    verify_application.add_argument(
        "--verify-wait-seconds",
        type=int,
        default=30,
    )
    verify_application.add_argument(
        "--compile-timeout-seconds",
        type=int,
        default=180,
    )
    verify_application.add_argument(
        "--manifest-wait-seconds",
        type=int,
        default=45,
    )
    verify_application.add_argument("--compact", action="store_true")

    proposal = commands.add_parser("validate-proposal")
    proposal.add_argument("proposal")

    return parser


def prepare_requested_agent_run(
    project_root: Path,
    manifest: dict,
    request: str,
    maximum: int,
    assembly_layers: dict[str, int],
    proposal_argument: str | None,
) -> dict:
    if not proposal_argument:
        return prepare_agent_run(
            project_root,
            manifest,
            request,
            maximum,
            assembly_layers,
        )
    if proposal_argument == "-":
        raise ValueError(
            "--proposal must reference a JSON file under .agents/proposals; "
            "stdin is reserved for agent responses."
        )
    proposal = load_proposal(
        project_root,
        proposal_argument,
        sys.stdin,
    )
    return prepare_agent_run_from_proposal(
        project_root,
        manifest,
        request,
        proposal,
        assembly_layers,
    )


def main() -> int:
    parser = build_parser()
    args = parser.parse_args()

    if args.max_results <= 0 or args.max_results > 100:
        parser.error("--max-results must be between 1 and 100.")
    if not 0 <= getattr(args, "verify_wait_seconds", 0) <= 120:
        parser.error("--verify-wait-seconds must be between 0 and 120.")
    if not 1 <= getattr(args, "compile_timeout_seconds", 1) <= 900:
        parser.error("--compile-timeout-seconds must be between 1 and 900.")
    if not 0 <= getattr(args, "manifest_wait_seconds", 0) <= 120:
        parser.error("--manifest-wait-seconds must be between 0 and 120.")

    try:
        project_root = (
            Path(args.project_root).resolve()
            if args.project_root
            else find_project_root(Path.cwd().resolve())
        )
        profile = load_architecture_profile(project_root, args.profile)
        if args.command == "doctor":
            manifest_path = resolve_manifest_path(
                project_root,
                args.manifest,
            )
            manifest = None
            stale_inputs = []
            if manifest_path.is_file():
                with manifest_path.open(
                    "r",
                    encoding="utf-8",
                ) as stream:
                    manifest = json.load(stream)
                stale_inputs = find_stale_inputs(
                    project_root,
                    manifest_path,
                )
            result = architecture_doctor(
                project_root,
                manifest_path,
                manifest,
                profile,
                stale_inputs,
            )
            if args.compact:
                envelope = {
                    "schemaVersion": (
                        manifest.get("schemaVersion")
                        if manifest
                        else None
                    ),
                    "stale": bool(stale_inputs),
                    "result": result,
                }
            else:
                envelope = {
                    "manifest": manifest_path.as_posix(),
                    "schemaVersion": (
                        manifest.get("schemaVersion")
                        if manifest
                        else None
                    ),
                    "stale": bool(stale_inputs),
                    "newerInputs": stale_inputs,
                    "architectureProfile": profile,
                    "result": result,
                }
            json.dump(
                envelope,
                sys.stdout,
                ensure_ascii=False,
                indent=2,
            )
            sys.stdout.write("\n")
            if stale_inputs:
                return 3
            return 0 if result.get("ready") else 2

        manifest_path, manifest = load_manifest(
            project_root,
            args.manifest,
        )
        stale_inputs = find_stale_inputs(project_root, manifest_path)
        final_stale_inputs = stale_inputs

        if args.command == "summary":
            result = command_summary(manifest, args.max_results)
        elif args.command == "evaluate":
            scenario_path = (
                Path(__file__).resolve().parent.parent
                / "tests"
                / "evals"
                / "project_scenarios.json"
            )
            result = evaluate_architecture_scenarios(
                project_root,
                manifest,
                load_evaluation_scenarios(scenario_path),
                args.max_results,
            )
        elif args.command == "flow":
            result = command_flow(manifest, args.query, args.max_results)
        elif args.command == "scene":
            result = command_scene(manifest, args.query, args.max_results)
        elif args.command == "module":
            result = command_module(manifest, args.query, args.max_results)
        elif args.command == "type":
            result = command_type(manifest, args.query, args.max_results)
        elif args.command == "validation":
            result = command_validation(
                manifest,
                args.all,
                args.max_results,
            )
        elif args.command == "search":
            result = command_search(manifest, args.query, args.max_results)
        elif args.command == "context":
            result = command_context(
                manifest,
                args.request,
                args.max_results,
            )
        elif args.command == "plan":
            result = build_feature_plan(
                manifest,
                args.request,
                args.max_results,
            )
        elif args.command == "review":
            result = build_source_review(
                project_root,
                manifest,
                args.request,
                args.max_results,
            )
        elif args.command == "scaffold-proposal":
            result = build_proposal_scaffold(
                project_root,
                manifest,
                args.request,
                args.max_results,
            )
        elif args.command == "design-proposal":
            result = build_design_proposal(
                project_root,
                manifest,
                args.request,
                args.max_results,
                profile["assemblyLayers"],
            )
        elif args.command == "prepare-run":
            result = prepare_requested_agent_run(
                project_root,
                manifest,
                args.request,
                args.max_results,
                profile["assemblyLayers"],
                args.proposal,
            )
        elif args.command == "run-agent":
            if stale_inputs:
                raise ValueError(
                    "Refresh the architecture manifest before invoking "
                    "a coding provider."
                )
            run_package = prepare_requested_agent_run(
                project_root,
                manifest,
                args.request,
                args.max_results,
                profile["assemblyLayers"],
                args.proposal,
            )
            provider = load_provider_config(
                project_root,
                args.provider_config,
            )
            result = run_agent_provider(
                project_root,
                run_package,
                provider,
            )
        elif args.command == "validate-agent-response":
            run_package = prepare_requested_agent_run(
                project_root,
                manifest,
                args.request,
                args.max_results,
                profile["assemblyLayers"],
                args.proposal,
            )
            response = load_agent_response(
                project_root,
                args.response,
                sys.stdin,
            )
            result = validate_agent_response(run_package, response)
        elif args.command == "apply-agent-response":
            if stale_inputs:
                raise ValueError(
                    "Refresh the architecture manifest before applying "
                    "an agent response."
                )
            run_package = prepare_requested_agent_run(
                project_root,
                manifest,
                args.request,
                args.max_results,
                profile["assemblyLayers"],
                args.proposal,
            )
            response = load_agent_response(
                project_root,
                args.response,
                sys.stdin,
            )
            result = apply_agent_response(
                project_root,
                run_package,
                response,
                args.approval_code,
            )
            receipt = build_application_receipt(
                args.request,
                run_package["proposalFingerprint"],
                args.approval_code,
                run_package["proposal"],
                result,
            )
            try:
                receipt_path = save_application_receipt(
                    project_root,
                    receipt,
                )
                result["receipt"] = {
                    "saved": True,
                    "path": receipt_path,
                    "receiptFingerprint": receipt[
                        "receiptFingerprint"
                    ],
                }
            except OSError as error:
                receipt_path = ""
                result["receipt"] = {
                    "saved": False,
                    "path": "",
                    "error": str(error),
                }
            if args.verify:
                verification, post_apply_stale_inputs = (
                    verify_application_receipt(
                        project_root,
                        manifest_path,
                        receipt,
                        find_stale_inputs,
                        compile_wait_seconds=(
                            args.verify_wait_seconds
                        ),
                        compile_timeout_seconds=(
                            args.compile_timeout_seconds
                        ),
                        manifest_wait_seconds=(
                            args.manifest_wait_seconds
                        ),
                    )
                )
                result["verification"] = verification
            else:
                post_apply_stale_inputs = find_stale_inputs(
                    project_root,
                    manifest_path,
                )
            final_stale_inputs = post_apply_stale_inputs
            result["manifestRefreshRequired"] = bool(
                post_apply_stale_inputs
            )
            result["newerArchitectureInputs"] = (
                post_apply_stale_inputs
            )
            result["report"] = build_application_report(
                receipt,
                receipt_path,
                result.get("verification"),
                result["manifestRefreshRequired"],
                applied=True,
            )
        elif args.command == "verify-agent-application":
            receipt = load_application_receipt(
                project_root,
                args.receipt,
            )
            verification, final_stale_inputs = (
                verify_application_receipt(
                    project_root,
                    manifest_path,
                    receipt,
                    find_stale_inputs,
                    compile_wait_seconds=args.verify_wait_seconds,
                    compile_timeout_seconds=(
                        args.compile_timeout_seconds
                    ),
                    manifest_wait_seconds=args.manifest_wait_seconds,
                )
            )
            result = {
                "verified": verification.get("passed", False),
                "receiptPath": args.receipt.replace("\\", "/"),
                "verification": verification,
                "manifestRefreshRequired": bool(
                    final_stale_inputs
                ),
                "newerArchitectureInputs": final_stale_inputs,
            }
            result["report"] = build_application_report(
                receipt,
                result["receiptPath"],
                verification,
                result["manifestRefreshRequired"],
                applied=False,
            )
        else:
            proposal = load_proposal(
                project_root,
                args.proposal,
                sys.stdin,
            )
            result = validate_mutation_proposal(
                project_root,
                manifest,
                proposal,
                profile["assemblyLayers"],
            )

        if (
            args.command
            in {"apply-agent-response", "verify-agent-application"}
            and args.compact
        ):
            envelope = {
                "schemaVersion": manifest.get("schemaVersion"),
                "stale": bool(final_stale_inputs),
                "result": result["report"],
            }
        elif args.command == "summary" and args.compact:
            envelope = {
                "schemaVersion": manifest.get("schemaVersion"),
                "stale": bool(final_stale_inputs),
                "result": result,
            }
        else:
            envelope = {
                "manifest": manifest_path.as_posix(),
                "schemaVersion": manifest.get("schemaVersion"),
                "stale": bool(final_stale_inputs),
                "newerInputs": final_stale_inputs,
                "architectureProfile": profile,
                "result": result,
            }
        json.dump(envelope, sys.stdout, ensure_ascii=False, indent=2)
        sys.stdout.write("\n")
        if args.command == "validate-proposal" and not result.get("valid"):
            return 4
        if (
            args.command in {"run-agent", "validate-agent-response"}
            and not result.get("valid")
        ):
            return 7
        if args.command == "evaluate" and not result.get("passed"):
            return 6
        if (
            args.command == "apply-agent-response"
            and args.verify
            and not result.get("verification", {}).get("passed")
        ):
            return (
                9
                if verification_is_pending(result.get("verification"))
                else 8
            )
        if (
            args.command == "verify-agent-application"
            and not result.get("verification", {}).get("passed")
        ):
            return (
                9
                if verification_is_pending(result.get("verification"))
                else 8
            )
        if args.command in {
            "apply-agent-response",
            "verify-agent-application",
        }:
            return 0
        if stale_inputs and not getattr(args, "allow_stale", False):
            return 3
        return 0
    except (OSError, RuntimeError, ValueError, json.JSONDecodeError) as error:
        print(f"architecture-query: {error}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
