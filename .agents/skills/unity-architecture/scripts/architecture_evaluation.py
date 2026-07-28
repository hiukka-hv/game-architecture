"""Evaluate architecture planning against project-owned feature scenarios."""

from __future__ import annotations

import json
from pathlib import Path

from architecture_plan import build_feature_plan
from architecture_review import build_source_review


MAX_SCENARIOS = 20
MAX_SCENARIO_BYTES = 500_000


def load_evaluation_scenarios(path: Path) -> list[dict]:
    if not path.is_file():
        raise ValueError(
            f"Architecture evaluation scenarios are missing: {path}"
        )
    if path.stat().st_size > MAX_SCENARIO_BYTES:
        raise ValueError("Architecture evaluation scenarios are too large.")
    with path.open("r", encoding="utf-8-sig") as stream:
        payload = json.load(stream)
    if not isinstance(payload, dict):
        raise ValueError("Evaluation scenario root must be an object.")
    if payload.get("schemaVersion") != 1:
        raise ValueError(
            "Evaluation scenario schemaVersion must be 1."
        )
    scenarios = payload.get("scenarios")
    if (
        not isinstance(scenarios, list)
        or not scenarios
        or len(scenarios) > MAX_SCENARIOS
    ):
        raise ValueError(
            f"Evaluation scenarios must contain 1-{MAX_SCENARIOS} entries."
        )
    identifiers: set[str] = set()
    list_fields = (
        "requiredPaths",
        "forbiddenPaths",
        "requiredWorkstreams",
        "forbiddenWorkstreams",
    )
    for scenario in scenarios:
        if not isinstance(scenario, dict):
            raise ValueError("Evaluation scenario must be an object.")
        identifier = str(scenario.get("id") or "").strip()
        request = str(scenario.get("request") or "").strip()
        if not identifier or not request:
            raise ValueError(
                "Evaluation scenario requires id and request."
            )
        if identifier in identifiers:
            raise ValueError(
                f"Duplicate evaluation scenario id '{identifier}'."
            )
        identifiers.add(identifier)
        for field in list_fields:
            values = scenario.get(field, [])
            if (
                not isinstance(values, list)
                or not all(
                    isinstance(value, str) and value.strip()
                    for value in values
                )
            ):
                raise ValueError(
                    f"Evaluation scenario {field} must be a string list."
                )
        maximum = scenario.get("maxInspectFirst", 12)
        if (
            not isinstance(maximum, int)
            or maximum <= 0
            or maximum > 100
        ):
            raise ValueError(
                "Evaluation scenario maxInspectFirst must be 1-100."
            )
    return scenarios


def evaluate_architecture_scenarios(
    project_root: Path,
    manifest: dict,
    scenarios: list[dict],
    maximum: int,
) -> dict:
    results = []

    for scenario in scenarios:
        if not isinstance(scenario, dict):
            raise ValueError("Evaluation scenario must be an object.")
        identifier = str(scenario.get("id") or "").strip()
        request = str(scenario.get("request") or "").strip()
        if not identifier or not request:
            raise ValueError(
                "Evaluation scenario requires id and request."
            )

        plan = build_feature_plan(manifest, request, maximum)
        review = build_source_review(
            project_root,
            manifest,
            request,
            maximum,
        )
        inspected = {
            str(entry.get("path") or "")
            for entry in plan.get("filePlan", {}).get(
                "inspectFirst",
                [],
            )
        }
        workstreams = {
            str(entry.get("area") or "")
            for entry in plan.get("workstreams", [])
        }
        failures = []

        for path in scenario.get("requiredPaths", []):
            if path not in inspected:
                failures.append(
                    {
                        "code": "REQUIRED_PATH_MISSING",
                        "value": path,
                    }
                )
        for path in scenario.get("forbiddenPaths", []):
            if path in inspected:
                failures.append(
                    {
                        "code": "FORBIDDEN_PATH_SELECTED",
                        "value": path,
                    }
                )
        for area in scenario.get("requiredWorkstreams", []):
            if area not in workstreams:
                failures.append(
                    {
                        "code": "REQUIRED_WORKSTREAM_MISSING",
                        "value": area,
                    }
                )
        for area in scenario.get("forbiddenWorkstreams", []):
            if area in workstreams:
                failures.append(
                    {
                        "code": "FORBIDDEN_WORKSTREAM_SELECTED",
                        "value": area,
                    }
                )

        maximum_paths = int(
            scenario.get("maxInspectFirst", 12)
        )
        if len(inspected) > maximum_paths:
            failures.append(
                {
                    "code": "READING_SET_TOO_LARGE",
                    "value": len(inspected),
                    "maximum": maximum_paths,
                }
            )
        if plan.get("mutationAuthorized") or review.get(
            "mutationAuthorized"
        ):
            failures.append(
                {
                    "code": "MUTATION_AUTHORIZED",
                    "value": True,
                }
            )

        results.append(
            {
                "id": identifier,
                "request": request,
                "passed": not failures,
                "inspectFirst": sorted(inspected),
                "workstreams": sorted(workstreams),
                "reviewStatus": review.get("reviewStatus"),
                "remainingUnmatchedTerms": review.get(
                    "sourceResolution",
                    {},
                ).get("remainingUnmatchedTerms", []),
                "failures": failures,
            }
        )

    failed = [
        result for result in results if not result["passed"]
    ]
    return {
        "passed": not failed,
        "summary": {
            "scenarios": len(results),
            "passed": len(results) - len(failed),
            "failed": len(failed),
        },
        "scenarios": results,
    }
