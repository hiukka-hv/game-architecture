#!/usr/bin/env python3
"""Deterministically route a Codex-normalized Unity Architect Work Order.

The script does not classify natural language, call tools, spawn workers, grant
approval, or mutate anything. Codex owns those decisions; this helper validates
the normalized input and exposes the policy consequences as JSON.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import re
import sys
from pathlib import Path, PurePosixPath
from typing import Any, Dict, Iterable, List, Mapping, Optional


REQUIRE_KEYS = (
    "architecture",
    "authoringRules",
    "code",
    "liveUnity",
    "currentExternalFacts",
    "externalService",
    "externalPlanningOpinion",
    "formatting",
    "deviceValidation",
)

ACTION_KEYS = (
    "unityObservation",
    "localMutation",
    "unityMutation",
    "externalWrite",
    "installOrConnect",
    "externalAdvisory",
)

APPROVAL_FINGERPRINT_KEY = "exactChangeListFingerprint"

MUTATION_ACTIONS = (
    "localMutation",
    "unityMutation",
    "externalWrite",
    "installOrConnect",
)

LOCAL_RESOURCE_TARGETS = {"localMutation", "unityMutation"}
SHA256_PATTERN = re.compile(r"^[0-9a-f]{64}$")
WINDOWS_ABSOLUTE_PATTERN = re.compile(r"^[A-Za-z]:[\\/]")


class RoutingError(ValueError):
    """Raised when routing policy or Work Order input is invalid."""


def default_project_root() -> Path:
    return Path(__file__).resolve().parents[4]


def default_config_path() -> Path:
    return default_project_root() / ".agents" / "agent-orchestration.json"


def load_json(path: Path) -> Dict[str, Any]:
    try:
        value = json.loads(path.read_text(encoding="utf-8"))
    except OSError as error:
        raise RoutingError(f"Cannot read JSON file '{path}': {error}") from error
    except json.JSONDecodeError as error:
        raise RoutingError(f"Invalid JSON in '{path}': {error}") from error

    if not isinstance(value, dict):
        raise RoutingError(f"JSON root in '{path}' must be an object")
    return value


def load_config(path: Optional[Path] = None) -> Dict[str, Any]:
    config = load_json(path or default_config_path())
    if config.get("schemaVersion") != 1:
        raise RoutingError("Routing config schemaVersion must be 1")

    controller = _mapping(config, "controller")
    if controller.get("logicOwner") != "Codex":
        raise RoutingError("Routing config must keep Codex as logicOwner")
    if controller.get("exclusiveDispatcher") is not True:
        raise RoutingError("Routing config must keep exclusiveDispatcher enabled")
    if controller.get("specialistsMayDispatch") is not False:
        raise RoutingError("Routing config must prevent specialist dispatch")
    if controller.get("approvalBinding") != "sha256-canonical-exact-changes":
        raise RoutingError("Routing config must bind approval to exact changes")

    routing = _mapping(config, "routing")
    if routing.get("order") != ["fast", "standard", "deep"]:
        raise RoutingError("Routing order must be fast, standard, deep")

    for section in ("specialists", "capabilities", "actions", "validation"):
        _mapping(config, section)
    return config


def _mapping(value: Mapping[str, Any], key: str) -> Mapping[str, Any]:
    item = value.get(key)
    if not isinstance(item, dict):
        raise RoutingError(f"'{key}' must be an object")
    return item


def _boolean_map(
    raw: Any, keys: Iterable[str], field_name: str
) -> Dict[str, bool]:
    if raw is None:
        raw = {}
    if not isinstance(raw, dict):
        raise RoutingError(f"'{field_name}' must be an object")

    unknown = sorted(set(raw) - set(keys))
    if unknown:
        raise RoutingError(
            f"'{field_name}' contains unsupported keys: {', '.join(unknown)}"
        )

    result: Dict[str, bool] = {}
    for key in keys:
        item = raw.get(key, False)
        if not isinstance(item, bool):
            raise RoutingError(f"'{field_name}.{key}' must be a boolean")
        result[key] = item
    return result


def _enum(
    value: Any, allowed: Iterable[str], field_name: str, default: str
) -> str:
    item = default if value is None else value
    if not isinstance(item, str) or item not in allowed:
        choices = ", ".join(allowed)
        raise RoutingError(f"'{field_name}' must be one of: {choices}")
    return item


def _string_list(raw: Any, field_name: str) -> List[str]:
    if raw is None:
        return []
    if not isinstance(raw, list):
        raise RoutingError(f"'{field_name}' must be a string list")
    result: List[str] = []
    for index, value in enumerate(raw):
        if not isinstance(value, str) or not value.strip():
            raise RoutingError(f"'{field_name}[{index}]' must be a non-empty string")
        result.append(value.strip())
    return result


def _normalize_resource(value: Any, field_name: str, local_path: bool) -> str:
    if not isinstance(value, str) or not value.strip():
        raise RoutingError(f"'{field_name}' must be a non-empty string")
    resource = value.strip()
    if "\x00" in resource or "*" in resource:
        raise RoutingError(f"'{field_name}' must identify one exact resource")

    if not local_path:
        return resource

    resource = resource.replace("\\", "/")
    if (
        resource.startswith("/")
        or resource.startswith("//")
        or WINDOWS_ABSOLUTE_PATTERN.match(resource)
        or any(token in resource for token in ("?", "[", "]"))
    ):
        raise RoutingError(f"'{field_name}' must be an exact project-relative path")
    parts = PurePosixPath(resource).parts
    if not parts or any(part in {".", "..", ""} for part in parts):
        raise RoutingError(f"'{field_name}' must not traverse outside the project")
    return resource


def _normalize_exact_changes(
    raw: Any,
    actions: Mapping[str, bool],
    work_order_policy: Mapping[str, Any],
) -> List[Dict[str, str]]:
    if raw is None:
        raw = []
    if not isinstance(raw, list):
        raise RoutingError("'exactChanges' must be a list")

    allowed_targets = set(work_order_policy.get("exactChangeTargets", []))
    allowed_actions = set(work_order_policy.get("exactChangeActions", []))
    if allowed_targets != set(MUTATION_ACTIONS) or not allowed_actions:
        raise RoutingError("Work Order exact-change policy is invalid")

    changes: List[Dict[str, str]] = []
    identities = set()
    for index, value in enumerate(raw):
        if not isinstance(value, dict):
            raise RoutingError(f"'exactChanges[{index}]' must be an object")
        unknown = sorted(set(value) - {"target", "action", "resource", "destination"})
        if unknown:
            raise RoutingError(
                f"'exactChanges[{index}]' contains unsupported keys: {', '.join(unknown)}"
            )

        target = value.get("target")
        action = value.get("action")
        if target not in allowed_targets:
            raise RoutingError(f"'exactChanges[{index}].target' is invalid")
        if action not in allowed_actions:
            raise RoutingError(f"'exactChanges[{index}].action' is invalid")

        local_path = target in LOCAL_RESOURCE_TARGETS
        resource = _normalize_resource(
            value.get("resource"), f"exactChanges[{index}].resource", local_path
        )
        destination_value = value.get("destination")
        if action in {"move", "rename"}:
            destination = _normalize_resource(
                destination_value,
                f"exactChanges[{index}].destination",
                local_path,
            )
        elif destination_value is not None:
            raise RoutingError(
                f"'exactChanges[{index}].destination' is only valid for move or rename"
            )
        else:
            destination = None

        identity = (target, action, resource, destination)
        if identity in identities:
            raise RoutingError(f"'exactChanges[{index}]' duplicates an earlier operation")
        identities.add(identity)

        change = {"target": target, "action": action, "resource": resource}
        if destination is not None:
            change["destination"] = destination
        changes.append(change)

    requested_targets = {key for key in MUTATION_ACTIONS if actions[key]}
    listed_targets = {change["target"] for change in changes}
    if changes and listed_targets != requested_targets:
        missing = sorted(requested_targets - listed_targets)
        extra = sorted(listed_targets - requested_targets)
        details = []
        if missing:
            details.append(f"missing targets: {', '.join(missing)}")
        if extra:
            details.append(f"unrequested targets: {', '.join(extra)}")
        raise RoutingError("'exactChanges' does not match requested actions (" + "; ".join(details) + ")")
    if changes and not requested_targets:
        raise RoutingError("'exactChanges' cannot exist without a requested mutation")
    return changes


def exact_change_fingerprint(changes: List[Mapping[str, str]]) -> Optional[str]:
    if not changes:
        return None
    canonical = json.dumps(
        changes,
        ensure_ascii=False,
        sort_keys=True,
        separators=(",", ":"),
    ).encode("utf-8")
    return hashlib.sha256(canonical).hexdigest()


def _normalize_approvals(raw: Any) -> Dict[str, Any]:
    if raw is None:
        raw = {}
    if not isinstance(raw, dict):
        raise RoutingError("'approvals' must be an object")
    allowed = set(ACTION_KEYS) | {APPROVAL_FINGERPRINT_KEY}
    unknown = sorted(set(raw) - allowed)
    if unknown:
        raise RoutingError(f"'approvals' contains unsupported keys: {', '.join(unknown)}")

    result: Dict[str, Any] = _boolean_map(
        {key: raw[key] for key in ACTION_KEYS if key in raw},
        ACTION_KEYS,
        "approvals",
    )
    fingerprint = raw.get(APPROVAL_FINGERPRINT_KEY)
    if fingerprint is not None and (
        not isinstance(fingerprint, str) or not SHA256_PATTERN.fullmatch(fingerprint)
    ):
        raise RoutingError(
            f"'approvals.{APPROVAL_FINGERPRINT_KEY}' must be null or a lowercase SHA-256"
        )
    result[APPROVAL_FINGERPRINT_KEY] = fingerprint
    return result


def normalize_work_order(
    raw: Mapping[str, Any], config: Mapping[str, Any]
) -> Dict[str, Any]:
    if not isinstance(raw, dict):
        raise RoutingError("Work Order must be an object")

    request = raw.get("request")
    if not isinstance(request, str) or not request.strip():
        raise RoutingError("'request' must be a non-empty string")

    work_order_policy = _mapping(config, "workOrder")
    task_kind = _enum(
        raw.get("taskKind"),
        work_order_policy.get("taskKinds", []),
        "taskKind",
        "analysis",
    )
    risk = _enum(
        raw.get("risk"),
        work_order_policy.get("riskLevels", []),
        "risk",
        "low",
    )

    knowledge_raw = raw.get("knowledge", {})
    if not isinstance(knowledge_raw, dict):
        raise RoutingError("'knowledge' must be an object")
    knowledge = {
        "state": _enum(
            knowledge_raw.get("state"),
            work_order_policy.get("knowledgeStates", []),
            "knowledge.state",
            "fresh",
        ),
        "scope": _enum(
            knowledge_raw.get("scope"),
            work_order_policy.get("knowledgeScopes", []),
            "knowledge.scope",
            "project",
        ),
    }

    requires = _boolean_map(raw.get("requires"), REQUIRE_KEYS, "requires")
    actions = _boolean_map(
        raw.get("requestedActions"), ACTION_KEYS, "requestedActions"
    )

    if requires["externalPlanningOpinion"]:
        actions["externalAdvisory"] = True
    if actions["unityObservation"] or actions["unityMutation"]:
        requires["liveUnity"] = True
    if requires["liveUnity"]:
        actions["unityObservation"] = True

    exact_changes = _normalize_exact_changes(
        raw.get("exactChanges"), actions, work_order_policy
    )
    fingerprint = exact_change_fingerprint(exact_changes)
    approvals = _normalize_approvals(raw.get("approvals"))
    if approvals[APPROVAL_FINGERPRINT_KEY] is not None and fingerprint is None:
        raise RoutingError(
            f"'approvals.{APPROVAL_FINGERPRINT_KEY}' requires a non-empty exactChanges list"
        )

    requested_route = raw.get("requestedRoute")
    if requested_route is not None:
        requested_route = _enum(
            requested_route,
            _mapping(config, "routing").get("order", []),
            "requestedRoute",
            "fast",
        )

    knowledge_candidate = raw.get("knowledgeCandidate", False)
    validation_evidence = raw.get("validationEvidence", False)
    for field_name, value in (
        ("knowledgeCandidate", knowledge_candidate),
        ("validationEvidence", validation_evidence),
    ):
        if not isinstance(value, bool):
            raise RoutingError(f"'{field_name}' must be a boolean")

    return {
        "request": request.strip(),
        "taskKind": task_kind,
        "risk": risk,
        "knowledge": knowledge,
        "requires": requires,
        "requestedActions": actions,
        "invariants": _string_list(raw.get("invariants"), "invariants"),
        "excludedAreas": _string_list(raw.get("excludedAreas"), "excludedAreas"),
        "exactChanges": exact_changes,
        "exactChangeFingerprint": fingerprint,
        "validationObligations": _string_list(
            raw.get("validationObligations"), "validationObligations"
        ),
        "approvals": approvals,
        "requestedRoute": requested_route,
        "knowledgeCandidate": knowledge_candidate,
        "validationEvidence": validation_evidence,
    }


def _at_least(value: str, threshold: str, ordered: List[str]) -> bool:
    return ordered.index(value) >= ordered.index(threshold)


def select_route(
    order: Mapping[str, Any], config: Mapping[str, Any]
) -> Dict[str, Any]:
    routing = _mapping(config, "routing")
    route_order = list(routing["order"])
    risk_order = list(_mapping(config, "workOrder").get("riskLevels", []))
    route = "fast"
    reasons: List[str] = ["Fresh low-risk work defaults to the fast route."]

    standard = _mapping(routing, "standard")
    if (
        _at_least(order["risk"], standard["riskAtLeast"], risk_order)
        or order["taskKind"] in standard.get("taskKinds", [])
        or order["knowledge"]["state"] in standard.get("knowledgeStates", [])
        or any(order["requires"][key] for key in standard.get("requiresAny", []))
    ):
        route = "standard"
        reasons = ["Ordinary change, research, or medium-risk triggers require the standard route."]

    deep = _mapping(routing, "deep")
    deep_action = any(
        order["requestedActions"][key]
        for key in ("unityMutation", "externalWrite", "installOrConnect", "externalAdvisory")
    )
    if (
        _at_least(order["risk"], deep["riskAtLeast"], risk_order)
        or order["knowledge"]["state"] in deep.get("knowledgeStates", [])
        or any(order["requires"][key] for key in deep.get("requiresAny", []))
        or deep_action
    ):
        route = "deep"
        reasons = [
            "High-risk, conflicting, time-sensitive, live, external, device, "
            "or advisory triggers require the deep route."
        ]

    requested = order.get("requestedRoute")
    if requested and route_order.index(requested) > route_order.index(route):
        route = requested
        reasons.append("The requested route escalated the policy minimum.")

    return {"id": route, "reason": reasons}


def _catalog_items(
    ids: Iterable[str], catalog: Mapping[str, Any]
) -> List[Dict[str, Any]]:
    result: List[Dict[str, Any]] = []
    for item_id in ids:
        item = catalog.get(item_id)
        if not isinstance(item, dict):
            raise RoutingError(f"Policy catalog is missing '{item_id}'")
        result.append({"id": item_id, **item})
    return result


def select_capabilities(
    order: Mapping[str, Any], config: Mapping[str, Any]
) -> List[Dict[str, Any]]:
    ids: List[str] = ["project-knowledge"]
    requires = order["requires"]
    actions = order["requestedActions"]

    source_kinds = {
        "analysis",
        "diagnosis",
        "implementation",
        "architecture",
        "review",
        "documentation",
        "editor-workflow",
        "package-rollout",
        "external-integration",
    }
    if (
        order["taskKind"] in source_kinds
        or requires["architecture"]
        or requires["authoringRules"]
        or requires["code"]
        or actions["localMutation"]
    ):
        ids.append("focused-source")
    if requires["architecture"]:
        ids.append("architecture-manifest")
    if actions["unityObservation"] or actions["unityMutation"]:
        ids.append("unity-mcp")

    external_knowledge_needed = (
        order["knowledge"]["state"] != "fresh"
        and order["knowledge"]["scope"] in {"unity-api", "external", "mixed"}
    )
    if requires["currentExternalFacts"] or external_knowledge_needed:
        ids.append("official-web")
    if requires["externalPlanningOpinion"] or actions["externalAdvisory"]:
        ids.append("chatgpt-advisory")
    if requires["externalService"] or actions["externalWrite"] or actions["installOrConnect"]:
        ids.append("connected-plugin")
    if requires["code"]:
        ids.append("code-engineering-gate")
    if requires["formatting"] or requires["code"]:
        ids.append("formatter-linter")
    if requires["code"]:
        ids.append("local-compiler")
    if requires["deviceValidation"]:
        ids.append("human-device")

    catalog = _mapping(config, "capabilities")
    items = _catalog_items(dict.fromkeys(ids), catalog)
    for item in items:
        if item["id"] == "unity-mcp" and not order["approvals"]["unityObservation"]:
            item["status"] = "approval-required"
        elif item["id"] == "chatgpt-advisory" and not order["approvals"]["externalAdvisory"]:
            item["status"] = "approval-required"
        else:
            item["status"] = "ready"
    return items


def select_specialists(
    order: Mapping[str, Any], route: str, config: Mapping[str, Any]
) -> List[Dict[str, Any]]:
    requires = order["requires"]
    actions = order["requestedActions"]
    mutating = any(actions[key] for key in MUTATION_ACTIONS)
    ids: List[str] = ["task-analyst"]

    if order["knowledge"]["state"] != "fresh" or requires["currentExternalFacts"]:
        ids.append("knowledge-researcher")
    if route != "fast" or mutating:
        ids.append("solution-planner")
    if (
        requires["architecture"]
        or requires["code"]
        or order["taskKind"]
        in {"architecture", "editor-workflow", "package-rollout", "external-integration"}
    ):
        ids.append("design-guardian")
    if requires["authoringRules"] or requires["code"] or actions["localMutation"]:
        ids.append("authoring-rules")
    if mutating:
        ids.append("implementation-engineer")
    if (
        mutating
        or requires["code"]
        or requires["liveUnity"]
        or requires["externalService"]
        or requires["deviceValidation"]
    ):
        ids.append("quality-engineer")
    if order["knowledgeCandidate"]:
        ids.append("knowledge-curator")
    ids.append("result-integrator")

    return _catalog_items(dict.fromkeys(ids), _mapping(config, "specialists"))


def approval_state(
    order: Mapping[str, Any], config: Mapping[str, Any]
) -> Dict[str, Any]:
    actions = order["requestedActions"]
    approvals = order["approvals"]
    action_policy = _mapping(config, "actions")
    requested_mutations = [key for key in MUTATION_ACTIONS if actions[key]]
    required: List[str] = []
    exact_fingerprint = order["exactChangeFingerprint"]
    approved_fingerprint = approvals[APPROVAL_FINGERPRINT_KEY]
    fingerprint_matches = (
        exact_fingerprint is not None and approved_fingerprint == exact_fingerprint
    )

    if requested_mutations and exact_fingerprint is None:
        required.append("exactChangeList")
    elif requested_mutations and not fingerprint_matches:
        required.append(APPROVAL_FINGERPRINT_KEY)

    authorization: Dict[str, bool] = {}
    allowed_permissions: List[str] = ["observe-local"]
    blocked_permissions: List[str] = []

    requires = order["requires"]
    knowledge = order["knowledge"]
    if requires["currentExternalFacts"] or (
        knowledge["state"] != "fresh"
        and knowledge["scope"] in {"unity-api", "external", "mixed"}
    ):
        allowed_permissions.append("observe-external")
    if (
        requires["externalService"]
        or actions["externalWrite"]
        or actions["installOrConnect"]
    ):
        allowed_permissions.append("observe-external-account")
    if requires["deviceValidation"]:
        allowed_permissions.append("device-manual")

    for action in ACTION_KEYS:
        if not actions[action]:
            continue
        policy = action_policy.get(action)
        if not isinstance(policy, dict):
            raise RoutingError(f"Action policy is missing '{action}'")
        approval_key = policy.get("approvalKey")
        permission = policy.get("permission")
        requires_exact = policy.get("requiresExactChanges")
        if (
            approval_key not in approvals
            or not isinstance(permission, str)
            or not isinstance(requires_exact, bool)
        ):
            raise RoutingError(f"Action policy for '{action}' is invalid")

        authorized = approvals[approval_key] and (
            fingerprint_matches if requires_exact else True
        )
        authorization[action] = authorized

        if not approvals[approval_key]:
            required.append(approval_key)
        if authorized:
            allowed_permissions.append(permission)
        else:
            blocked_permissions.append(permission)

    mutation_authorized = bool(requested_mutations) and all(
        authorization[action] for action in requested_mutations
    )
    advisory_authorized = authorization.get("externalAdvisory", False)
    unity_observation_authorized = authorization.get("unityObservation", False)

    return {
        "requiredApprovals": list(dict.fromkeys(required)),
        "actionAuthorization": authorization,
        "allowedPermissions": list(dict.fromkeys(allowed_permissions)),
        "blockedPermissions": list(dict.fromkeys(blocked_permissions)),
        "exactChangeFingerprint": exact_fingerprint,
        "approvedChangeFingerprint": approved_fingerprint,
        "mutationAuthorized": mutation_authorized,
        "unityObservationAuthorized": unity_observation_authorized,
        "externalAdvisoryAuthorized": advisory_authorized,
    }


def select_validation(
    order: Mapping[str, Any], config: Mapping[str, Any]
) -> List[str]:
    catalog = _mapping(config, "validation")
    checks: List[str] = list(catalog.get("always", []))
    actions = order["requestedActions"]
    requires = order["requires"]

    if actions["localMutation"]:
        checks.extend(catalog.get("localMutation", []))
    if actions["unityObservation"]:
        checks.extend(catalog.get("unityObservation", []))
    for trigger in (
        "code",
        "authoringRules",
        "liveUnity",
        "externalService",
        "deviceValidation",
    ):
        if requires[trigger]:
            checks.extend(catalog.get(trigger, []))
    if order["knowledgeCandidate"]:
        checks.extend(catalog.get("knowledgeCandidate", []))
    return list(dict.fromkeys(checks))


def stage_state(
    order: Mapping[str, Any], approval: Mapping[str, Any]
) -> List[Dict[str, str]]:
    mutating = any(order["requestedActions"][key] for key in MUTATION_ACTIONS)
    if approval["requiredApprovals"]:
        approval_status = "waiting"
    elif any(order["requestedActions"].values()):
        approval_status = "ready"
    else:
        approval_status = "not-required"

    if not mutating:
        implementation_status = "not-requested"
    elif approval["mutationAuthorized"]:
        implementation_status = "ready"
    else:
        implementation_status = "blocked-approval"

    if not order["knowledgeCandidate"]:
        learning_status = "not-requested"
    elif order["knowledge"]["state"] == "conflicting":
        learning_status = "blocked-reconciliation"
    elif order["validationEvidence"]:
        learning_status = "ready"
    else:
        learning_status = "blocked-validation"

    return [
        {"stage": "intake", "status": "complete"},
        {"stage": "classify", "status": "complete"},
        {"stage": "evidence", "status": "planned"},
        {"stage": "plan", "status": "pending"},
        {"stage": "rule-check", "status": "pending"},
        {"stage": "approval", "status": approval_status},
        {"stage": "implement", "status": implementation_status},
        {"stage": "validate", "status": "planned"},
        {"stage": "learn", "status": learning_status},
        {"stage": "integrate", "status": "pending"},
    ]


def route_work_order(
    raw: Mapping[str, Any], config: Mapping[str, Any]
) -> Dict[str, Any]:
    order = normalize_work_order(raw, config)
    route = select_route(order, config)
    approval = approval_state(order, config)
    controller = dict(_mapping(config, "controller"))

    return {
        "schemaVersion": 1,
        "status": (
            "approval-required"
            if approval["requiredApprovals"]
            else "routed"
        ),
        "controller": controller,
        "workOrder": order,
        "route": route,
        "capabilities": select_capabilities(order, config),
        "specialists": select_specialists(order, route["id"], config),
        "approval": approval,
        "validation": select_validation(order, config),
        "stages": stage_state(order, approval),
    }


def _read_work_order(path_value: str) -> Dict[str, Any]:
    if path_value == "-":
        try:
            value = json.load(sys.stdin)
        except json.JSONDecodeError as error:
            raise RoutingError(f"Invalid Work Order JSON from stdin: {error}") from error
        if not isinstance(value, dict):
            raise RoutingError("Work Order JSON root must be an object")
        return value
    return load_json(Path(path_value))


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description="Route a Codex-normalized Unity Architect Work Order."
    )
    parser.add_argument(
        "--input",
        required=True,
        help="Work Order JSON path, or '-' to read stdin.",
    )
    parser.add_argument(
        "--config",
        type=Path,
        default=None,
        help="Routing policy path. Defaults to .agents/agent-orchestration.json.",
    )
    parser.add_argument(
        "--compact",
        action="store_true",
        help="Emit compact JSON.",
    )
    return parser


def main(argv: Optional[List[str]] = None) -> int:
    parser = build_parser()
    args = parser.parse_args(argv)
    try:
        config = load_config(args.config)
        result = route_work_order(_read_work_order(args.input), config)
    except RoutingError as error:
        json.dump(
            {"schemaVersion": 1, "status": "invalid", "errors": [str(error)]},
            sys.stderr,
            ensure_ascii=False,
        )
        sys.stderr.write("\n")
        return 2

    json.dump(
        result,
        sys.stdout,
        ensure_ascii=False,
        indent=None if args.compact else 2,
        separators=(",", ":") if args.compact else None,
    )
    sys.stdout.write("\n")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
