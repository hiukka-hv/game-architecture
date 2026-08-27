"""Build a bounded feature context pack from an architecture manifest."""

from __future__ import annotations

import re
import unicodedata
from typing import Any, Iterable, Tuple


STOP_WORDS = {
    "a",
    "add",
    "an",
    "and",
    "after",
    "app",
    "before",
    "cai",
    "can",
    "cho",
    "co",
    "cua",
    "de",
    "dung",
    "feature",
    "for",
    "create",
    "god",
    "growing",
    "in",
    "inspect",
    "into",
    "khi",
    "la",
    "mot",
    "new",
    "nay",
    "no",
    "not",
    "of",
    "on",
    "or",
    "sau",
    "su",
    "se",
    "them",
    "the",
    "that",
    "to",
    "trong",
    "truoc",
    "tao",
    "use",
    "using",
    "va",
    "vao",
    "with",
    "without",
    "voi",
}

REQUIREMENT_TERMS = {
    "atomic",
    "atomically",
    "duplicate",
    "empty",
    "typed",
    "validation",
}

GENERIC_TERMS = {
    "asset",
    "config",
    "control",
    "controls",
    "debug",
    "editor",
    "game",
    "load",
    "module",
    "page",
    "provider",
    "runtime",
    "scene",
    "service",
    "start",
    "step",
    "system",
    "workflow",
}

CAPABILITY_TERMS = {
    "bam",
    "button",
    "click",
    "nut",
    "tap",
}

PHRASE_ALIASES = {
    "feature flag": "featureflag",
    "game flow": "gameflow",
    "remote config": "remoteconfig",
    "scene catalog": "scenecatalog",
}

UI_INTERACTION_WORDS = {
    "bam",
    "button",
    "click",
    "nut",
    "tap",
}

NAVIGATION_WORDS = {
    "chuyen",
    "navigate",
    "navigation",
    "transition",
}

STARTUP_INTENT_WORDS = {
    "bootstrap",
    "loading",
    "remoteconfig",
    "splash",
    "startup",
}

EDITOR_INTENT_WORDS = {
    "authoring",
    "editor",
    "inspector",
    "tool",
    "workflow",
    "window",
}

DEBUG_INTENT_WORDS = {
    "debug",
    "diagnostic",
    "diagnostics",
}

RUNTIME_SCOPE_WORDS = {
    "bootstrap",
    "gameflow",
    "installer",
    "loading",
    "provider",
    "scene",
    "service",
    "startup",
}


def normalize_text(value: Any) -> str:
    raw = str(value or "")
    separated = re.sub(r"(?<=[a-z0-9])(?=[A-Z])", " ", raw)
    separated = re.sub(r"(?<=[A-Z])(?=[A-Z][a-z])", " ", separated)
    decomposed = unicodedata.normalize("NFKD", separated)
    without_marks = "".join(
        character
        for character in decomposed
        if not unicodedata.combining(character)
    )
    return " ".join(
        re.findall(r"[^\W_]+", without_marks.casefold(), flags=re.UNICODE)
    )


def feature_terms(request: str) -> list[str]:
    normalized = normalize_text(request)
    terms: list[str] = []
    for word in normalized.split():
        if len(word) >= 2 and word not in STOP_WORDS and word not in terms:
            terms.append(word)
    for phrase, alias in PHRASE_ALIASES.items():
        if phrase in normalized and alias not in terms:
            terms.append(alias)
    return terms


def has_negative_scope(
    normalized_request: str,
    phrases: Iterable[str],
) -> bool:
    prefixes = (
        "avoid",
        "do not add",
        "do not create",
        "exclude",
        "khong them",
        "no",
        "not add",
        "without",
    )
    return any(
        f"{prefix} {phrase}" in normalized_request
        for prefix in prefixes
        for phrase in phrases
    )


def classify_intent(request: str) -> dict:
    normalized_request = normalize_text(request)
    words = set(normalized_request.split())
    excluded_areas: list[str] = []

    debug_excluded = has_negative_scope(
        normalized_request,
        ("debug", "runtime debug", "runtime debug page"),
    )
    editor_excluded = has_negative_scope(
        normalized_request,
        ("editor", "editor tool", "editor workflow"),
    )
    if debug_excluded:
        excluded_areas.append("Runtime Debug")
    if editor_excluded:
        excluded_areas.append("Editor authoring")

    editor_requested = (
        bool(words.intersection(EDITOR_INTENT_WORDS))
        and not editor_excluded
    )
    debug_requested = (
        bool(words.intersection(DEBUG_INTENT_WORDS))
        and not debug_excluded
    )
    editor_surface = (
        "window"
        if "editor window" in normalized_request
        else "inspector"
        if "inspector" in words
        else ""
    )
    editor_focused = (
        editor_requested
        and not debug_requested
        and (
            bool(editor_surface)
            or not words.intersection(RUNTIME_SCOPE_WORDS)
        )
    )
    ui_interaction_requested = bool(
        words.intersection(UI_INTERACTION_WORDS)
    )
    scene_navigation_requested = (
        bool(words.intersection(NAVIGATION_WORDS))
        or (
            ui_interaction_requested
            and "scene" in words
        )
    )
    startup_flow_requested = bool(
        words.intersection(STARTUP_INTENT_WORDS)
    )

    return {
        "editorRequested": editor_requested,
        "editorFocused": editor_focused,
        "editorSurface": editor_surface,
        "runtimeDebugRequested": debug_requested,
        "uiInteractionRequested": ui_interaction_requested,
        "sceneNavigationRequested": scene_navigation_requested,
        "startupFlowRequested": startup_flow_requested,
        "excludedAreas": excluded_areas,
    }


def match_term(term: str, normalized: str) -> int:
    words = set(normalized.split())
    if term in words:
        return 3
    if (
        term in PHRASE_ALIASES.values()
        and term in normalized.replace(" ", "")
    ):
        return 2
    return 0


def scalar_values(value: Any) -> Iterable[str]:
    if isinstance(value, dict):
        for nested in value.values():
            yield from scalar_values(nested)
    elif isinstance(value, (list, tuple)):
        for nested in value:
            yield from scalar_values(nested)
    elif value is not None:
        yield str(value)


def score_entry(value: Any, terms: Iterable[str]) -> Tuple[int, list[str]]:
    term_list = list(terms)
    distinctive = [
        term for term in term_list if term not in GENERIC_TERMS
    ]
    weights = {
        term: 3 + len(distinctive) - index
        for index, term in enumerate(distinctive)
    }
    normalized = normalize_text(" ".join(scalar_values(value)))
    score = 0
    matched: list[str] = []

    for term in term_list:
        weight = (
            1
            if distinctive and term in GENERIC_TERMS
            else weights.get(term, 1)
        )
        match_strength = match_term(term, normalized)
        if match_strength == 0:
            continue
        score += weight * match_strength
        matched.append(term)

    if len(matched) > 1:
        score += len(matched)
    return score, matched


def ranked(
    values: Iterable[dict],
    terms: Iterable[str],
    maximum: int,
    label,
    projection=None,
    tie_breaker=None,
) -> list[Tuple[int, list[str], dict]]:
    term_list = list(terms)
    distinctive = {
        term for term in term_list if term not in GENERIC_TERMS
    }
    matches: list[Tuple[int, list[str], dict]] = []
    for value in values:
        ranked_value = projection(value) if projection else value
        score, matched_terms = score_entry(
            ranked_value,
            term_list,
        )
        if score > 0 and (
            not distinctive or distinctive.intersection(matched_terms)
        ):
            matches.append((score, matched_terms, value))
    matches.sort(
        key=lambda match: (
            -match[0],
            tie_breaker(match[2]) if tie_breaker else 0,
            normalize_text(label(match[2])),
        )
    )
    return matches[:maximum]


def explicit_type_matches(
    values: Iterable[dict],
    request: str,
) -> list[dict]:
    normalized_request = f" {normalize_text(request)} "
    matches = []
    for value in values:
        short_name = str(
            value.get("fullName") or ""
        ).rsplit(".", 1)[-1]
        normalized_name = normalize_text(short_name)
        if (
            normalized_name
            and f" {normalized_name} " in normalized_request
        ):
            matches.append(
                (
                    normalized_request.index(
                        f" {normalized_name} "
                    ),
                    normalized_name,
                    value,
                )
            )
    matches.sort(key=lambda entry: (entry[0], entry[1]))
    return [entry[2] for entry in matches]


def scene_entries(manifest: dict) -> Iterable[dict]:
    for catalog in manifest.get("sceneCatalogs", []):
        yield from catalog.get("scenes", [])


def pipeline_phase_entries(manifest: dict) -> Iterable[dict]:
    for pipeline in manifest.get("gameFlowPipelines", []):
        for phase in pipeline.get("phases", []):
            yield {
                "pipeline": pipeline.get("pipeline", {}),
                "phase": phase,
            }


def asset_label(asset: dict | None) -> str:
    if not asset:
        return ""
    return asset.get("type") or asset.get("name") or ""


def compact_type(entry: dict) -> dict:
    return {
        "fullName": entry.get("fullName"),
        "assembly": entry.get("assembly"),
        "sourcePath": entry.get("sourcePath"),
        "baseType": entry.get("baseType"),
        "interfaces": entry.get("interfaces", []),
        "categories": entry.get("categories", []),
    }


def compact_module(entry: dict) -> dict:
    return {
        "typeName": entry.get("typeName"),
        "assembly": entry.get("assembly"),
        "layer": entry.get("layer"),
        "dependencyStatus": entry.get("dependencyStatus"),
        "dependencies": entry.get("dependencies", []),
    }


def compact_scene(entry: dict) -> dict:
    return {
        "id": entry.get("id"),
        "address": entry.get("address"),
        "persistent": entry.get("persistent"),
        "configPath": entry.get("config", {}).get("assetPath"),
        "scenePath": entry.get("sceneAsset", {}).get("assetPath"),
        "serviceScope": entry.get("detectedServiceScope"),
        "installerTypes": entry.get("sceneInstallerTypes", []),
        "compositionEvidence": entry.get("compositionEvidence"),
    }


def compact_phase(entry: dict) -> dict:
    phase = entry.get("phase", {})
    pipeline = entry.get("pipeline", {})
    return {
        "pipeline": pipeline.get("name"),
        "pipelinePath": pipeline.get("assetPath"),
        "index": phase.get("index"),
        "name": phase.get("name"),
        "executionMode": phase.get("executionMode"),
        "executionScope": asset_label(phase.get("executionScope")),
        "steps": [
            {
                "index": step.get("index"),
                "name": step.get("asset", {}).get("name"),
                "type": step.get("asset", {}).get("type"),
                "assetPath": step.get("asset", {}).get("assetPath"),
                "sceneIds": step.get("referencedSceneIds", []),
            }
            for step in phase.get("steps", [])
        ],
    }


def add_unique_path(
    values: list[dict],
    seen: set[str],
    kind: str,
    path: Any,
    reason: str,
    maximum: int,
) -> None:
    normalized_path = str(path or "")
    if (
        not normalized_path
        or normalized_path in seen
        or len(values) >= maximum
    ):
        return
    seen.add(normalized_path)
    values.append(
        {
            "kind": kind,
            "path": normalized_path,
            "reason": reason,
        }
    )


def build_feature_context(
    manifest: dict,
    request: str,
    maximum: int,
) -> dict:
    terms = feature_terms(request)
    if not terms:
        raise ValueError(
            "Feature request has no searchable terms after normalization."
        )

    category_limit = min(maximum, 8)
    read_limit = min(maximum, 12)
    intent = classify_intent(request)
    ranking_terms = []
    if intent["uiInteractionRequested"]:
        for derived_term in ("presenter", "view"):
            if derived_term not in ranking_terms:
                ranking_terms.append(derived_term)
    if intent["sceneNavigationRequested"]:
        for derived_term in ("transition", "navigation"):
            if derived_term not in ranking_terms:
                ranking_terms.append(derived_term)
    for term in terms:
        if term not in ranking_terms:
            ranking_terms.append(term)
    module_matches = ranked(
        manifest.get("modules", []),
        ranking_terms,
        min(category_limit, 3),
        lambda entry: entry.get("typeName"),
        lambda entry: {
            "typeName": entry.get("typeName"),
            "displayName": entry.get("displayName"),
            "assembly": entry.get("assembly"),
            "layer": entry.get("layer"),
        },
    )
    normalized_request = normalize_text(request)
    editor_intent = intent["editorRequested"]
    debug_intent = intent["runtimeDebugRequested"]
    if intent["editorFocused"]:
        module_matches = []

    def is_editor_type(entry: dict) -> bool:
        return (
            "/Editor/" in str(entry.get("sourcePath") or "")
            or str(entry.get("assembly") or "").endswith(".Editor")
        )

    def is_debug_type(entry: dict) -> bool:
        return (
            "/Debugging/" in str(entry.get("sourcePath") or "")
            or "DebugPage" in str(entry.get("fullName") or "")
        )

    def type_tie_breaker(entry: dict) -> int:
        source_path = str(entry.get("sourcePath") or "")
        assembly = str(entry.get("assembly") or "")
        return int(
            "/Tests/" in source_path or assembly.endswith(".Tests")
        )

    eligible_types = [
        entry
        for entry in manifest.get("typeIndex", [])
        if (editor_intent or not is_editor_type(entry))
        and (debug_intent or not is_debug_type(entry))
    ]
    explicitly_named_types = explicit_type_matches(
        eligible_types,
        request,
    )
    explicit_editor_window = (
        intent.get("editorSurface") == "window"
        and bool(explicitly_named_types)
    )
    explicit_type_names = {
        entry.get("fullName")
        for entry in explicitly_named_types
        if entry.get("fullName")
    }
    type_matches = ranked(
        eligible_types,
        ranking_terms,
        min(category_limit, max(3, category_limit // 2)),
        lambda entry: entry.get("fullName"),
        tie_breaker=type_tie_breaker,
    )
    editor_convention_matches = (
        ranked(
            (
                entry
                for entry in manifest.get("typeIndex", [])
                if is_editor_type(entry)
            ),
            ("editor", "config"),
            min(
                1 if explicit_editor_window else 3,
                category_limit,
            ),
            lambda entry: entry.get("fullName"),
        )
        if editor_intent
        else []
    )
    scene_matches = ranked(
        scene_entries(manifest),
        terms,
        min(category_limit, 4),
        lambda entry: entry.get("id"),
    )
    phase_matches = ranked(
        pipeline_phase_entries(manifest),
        terms,
        min(category_limit, 4),
        lambda entry: entry.get("phase", {}).get("name"),
    )
    if (
        intent["sceneNavigationRequested"]
        and not intent["startupFlowRequested"]
        and "gameflow" not in terms
    ):
        phase_matches = []
    navigation_terms = {
        "gameflow",
        "loading",
        "menu",
        "scene",
        "startup",
    }
    debug_focused = (
        "runtime debug" in normalized_request
        and not navigation_terms.intersection(terms)
    )
    if debug_focused:
        scene_matches = []
        phase_matches = []
    if intent["editorFocused"]:
        scene_matches = []
        phase_matches = []

    selected_types: dict[str, dict] = {}
    navigation_contract_names: list[str] = []
    if intent["sceneNavigationRequested"]:
        navigation_contracts = []
        for entry in eligible_types:
            full_name = str(entry.get("fullName") or "")
            short_name = full_name.rsplit(".", 1)[-1]
            normalized_name = normalize_text(short_name)
            if (
                ("navigation" in normalized_name or "transition" in normalized_name)
                and (
                    short_name.startswith("I")
                    or normalized_name.endswith(" service")
                    or normalized_name.endswith(" coordinator")
                )
            ):
                navigation_contracts.append(entry)
        navigation_contracts.sort(
            key=lambda entry: (
                0
                if str(entry.get("fullName") or "")
                .rsplit(".", 1)[-1]
                .startswith("I")
                else 1,
                normalize_text(entry.get("fullName")),
            )
        )
        if navigation_contracts:
            contract = navigation_contracts[0]
            contract_name = contract.get("fullName")
            if contract_name:
                selected_types[contract_name] = contract
                navigation_contract_names.append(contract_name)
    for entry in explicitly_named_types:
        type_name = entry.get("fullName")
        if type_name and len(selected_types) < category_limit:
            selected_types[type_name] = entry
    for _, _, entry in type_matches:
        type_name = entry.get("fullName")
        if (
            explicit_editor_window
            and type_name not in explicit_type_names
            and not is_editor_type(entry)
        ):
            continue
        if type_name and len(selected_types) < category_limit:
            selected_types.setdefault(type_name, entry)

    relation_reasons: dict[str, list[str]] = {}
    for type_name in navigation_contract_names:
        relation_reasons.setdefault(type_name, []).append(
            "Scene navigation contract"
        )
    for entry in explicitly_named_types:
        type_name = entry.get("fullName")
        if type_name:
            relation_reasons.setdefault(type_name, []).append(
                "Explicit type name in request"
            )
    editor_convention_names: set[str] = set()
    for _, _, entry in editor_convention_matches:
        type_name = entry.get("fullName")
        if not type_name:
            continue
        editor_convention_names.add(type_name)
        if len(selected_types) < category_limit:
            selected_types.setdefault(type_name, entry)
    type_index = {
        entry.get("fullName"): entry
        for entry in manifest.get("typeIndex", [])
        if entry.get("fullName")
    }
    for type_name in editor_convention_names:
        relation_reasons.setdefault(type_name, []).append(
            "Editor authoring convention"
        )

    module_additions = 0
    for _, _, module in module_matches:
        type_name = module.get("typeName")
        related_type = type_index.get(type_name)
        if not related_type:
            continue
        relation_reasons.setdefault(type_name, []).append(
            f"module '{module.get('displayName') or type_name}'"
        )
        if (
            type_name not in selected_types
            and len(selected_types) < category_limit
            and module_additions < 2
        ):
            selected_types[type_name] = related_type
            module_additions += 1

    for _, _, phase_entry in phase_matches:
        phase = phase_entry.get("phase", {})
        for step in phase.get("steps", []):
            type_name = step.get("asset", {}).get("type")
            related_type = type_index.get(type_name)
            if not related_type:
                continue
            relation_reasons.setdefault(type_name, []).append(
                f"GameFlow phase '{phase.get('name')}'"
            )
            if len(selected_types) < category_limit:
                selected_types.setdefault(type_name, related_type)

    assembly_names = {
        entry.get("assembly")
        for entry in selected_types.values()
        if entry.get("assembly")
    }
    assembly_names.update(
        module.get("assembly")
        for _, _, module in module_matches
        if module.get("assembly")
    )
    assemblies = [
        {
            "name": assembly.get("name"),
            "editorOnly": assembly.get("editorOnly"),
            "references": assembly.get("references", []),
        }
        for assembly in manifest.get("assemblies", [])
        if assembly.get("name") in assembly_names
    ]

    read_first: list[dict] = []
    seen_paths: set[str] = set()
    for type_name, entry in selected_types.items():
        reasons = relation_reasons.get(type_name)
        reason = (
            "; ".join(dict.fromkeys(reasons))
            if reasons
            else "lexical match in type index"
        )
        add_unique_path(
            read_first,
            seen_paths,
            "source",
            entry.get("sourcePath"),
            reason,
            read_limit,
        )
    for _, _, scene in scene_matches:
        add_unique_path(
            read_first,
            seen_paths,
            "scene config",
            scene.get("config", {}).get("assetPath"),
            f"matched Scene Catalog id '{scene.get('id')}'",
            read_limit,
        )
        add_unique_path(
            read_first,
            seen_paths,
            "scene",
            scene.get("sceneAsset", {}).get("assetPath"),
            f"resolved from Scene Catalog id '{scene.get('id')}'",
            read_limit,
        )
    for _, _, entry in phase_matches:
        phase = compact_phase(entry)
        add_unique_path(
            read_first,
            seen_paths,
            "GameFlow pipeline",
            phase.get("pipelinePath"),
            f"contains matched phase '{phase.get('name')}'",
            read_limit,
        )
        for step in phase.get("steps", []):
            add_unique_path(
                read_first,
                seen_paths,
                "GameFlow step",
                step.get("assetPath"),
                f"configured in phase '{phase.get('name')}'",
                read_limit,
            )

    areas: list[dict] = []
    if phase_matches:
        areas.append(
            {
                "area": "GameFlow",
                "evidence": [
                    match[2].get("phase", {}).get("name")
                    for match in phase_matches
                ],
            }
        )
    if scene_matches:
        areas.append(
            {
                "area": "Scene composition",
                "evidence": [
                    match[2].get("id") for match in scene_matches
                ],
            }
        )
    if module_matches and not intent["editorFocused"]:
        areas.append(
            {
                "area": "Module composition",
                "evidence": [
                    match[2].get("typeName")
                    for match in module_matches
                ],
            }
        )
    if assembly_names:
        areas.append(
            {
                "area": "Assembly boundaries",
                "evidence": sorted(assembly_names),
            }
        )
    editor_sources = [
        entry.get("sourcePath")
        for entry in selected_types.values()
        if (
            "/Editor/" in str(entry.get("sourcePath") or "")
            or str(entry.get("assembly") or "").endswith(".Editor")
        )
    ]
    if editor_intent:
        areas.append(
            {
                "area": "Editor authoring",
                "evidence": (
                    editor_sources
                    if editor_sources
                    else ["Editor intent; convention source not indexed"]
                ),
            }
        )
    debug_sources = [
        entry.get("sourcePath")
        for entry in selected_types.values()
        if (
            "/Debugging/" in str(entry.get("sourcePath") or "")
            or "DebugPage" in str(entry.get("fullName") or "")
        )
    ]
    if debug_intent and debug_sources:
        areas.append(
            {
                "area": "Runtime Debug",
                "evidence": debug_sources,
            }
        )
    interaction_sources = [
        entry.get("sourcePath")
        for entry in selected_types.values()
        if (
            "presenter" in normalize_text(entry.get("fullName"))
            or "view" in normalize_text(entry.get("fullName"))
        )
    ]
    if intent["uiInteractionRequested"]:
        areas.append(
            {
                "area": "UI interaction",
                "evidence": (
                    interaction_sources
                    if interaction_sources
                    else ["Requested interaction; owner not indexed"]
                ),
            }
        )
    navigation_sources = [
        entry.get("sourcePath")
        for entry in selected_types.values()
        if (
            "navigation" in normalize_text(entry.get("fullName"))
            or "transition" in normalize_text(entry.get("fullName"))
        )
    ]
    if intent["sceneNavigationRequested"]:
        areas.append(
            {
                "area": "Scene navigation",
                "evidence": (
                    navigation_sources
                    if navigation_sources
                    else ["Requested navigation; owner not indexed"]
                ),
            }
        )

    issues = [
        match[2]
        for match in ranked(
            (
                entry
                for entry in manifest.get("validation", [])
                if not entry.get("success", False)
            ),
            terms,
            min(category_limit, 5),
            lambda entry: entry.get("title"),
        )
    ]
    _, manifest_matches = score_entry(manifest, terms)
    unmatched = [
        term
        for term in terms
        if term not in GENERIC_TERMS
        and term not in CAPABILITY_TERMS
        and term not in REQUIREMENT_TERMS
        and term not in manifest_matches
    ]
    requested_capabilities = []
    if intent["uiInteractionRequested"]:
        requested_capabilities.append("UI interaction")
    if intent["sceneNavigationRequested"]:
        requested_capabilities.append("Scene navigation")

    return {
        "request": request,
        "intent": intent,
        "searchTerms": terms,
        "requestedCapabilities": requested_capabilities,
        "unmatchedTerms": unmatched,
        "verifiedFacts": {
            "assemblies": assemblies,
            "modules": [
                compact_module(match[2]) for match in module_matches
            ],
            "types": [
                compact_type(entry) for entry in selected_types.values()
            ],
            "scenes": [
                compact_scene(match[2]) for match in scene_matches
            ],
            "gameFlowPhases": [
                compact_phase(match[2]) for match in phase_matches
            ],
            "validationIssues": issues,
        },
        "candidateContext": {
            "areas": areas,
            "readFirst": read_first,
        },
        "limitations": [
            "Selection is lexical plus verified manifest relationships; "
            "absence from this pack is not proof that code is unrelated.",
            "candidateContext is a navigation recommendation, not a "
            "verified architecture decision.",
            "Read the selected source before deciding dependency direction, "
            "lifecycle, ownership, or implementation.",
        ],
    }
