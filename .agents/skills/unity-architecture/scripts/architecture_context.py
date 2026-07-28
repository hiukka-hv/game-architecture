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
    "them",
    "the",
    "that",
    "to",
    "trong",
    "truoc",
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
    "step",
    "system",
    "workflow",
}

PHRASE_ALIASES = {
    "feature flag": "featureflag",
    "game flow": "gameflow",
    "remote config": "remoteconfig",
    "scene catalog": "scenecatalog",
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
    editor_focused = (
        editor_requested
        and not debug_requested
        and not words.intersection(RUNTIME_SCOPE_WORDS)
    )

    return {
        "editorRequested": editor_requested,
        "editorFocused": editor_focused,
        "runtimeDebugRequested": debug_requested,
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
            normalize_text(label(match[2])),
        )
    )
    return matches[:maximum]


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
    module_matches = ranked(
        manifest.get("modules", []),
        terms,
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

    type_matches = ranked(
        (
            entry
            for entry in manifest.get("typeIndex", [])
            if (editor_intent or not is_editor_type(entry))
            and (debug_intent or not is_debug_type(entry))
        ),
        terms,
        min(category_limit, max(3, category_limit // 2)),
        lambda entry: entry.get("fullName"),
    )
    editor_convention_matches = (
        ranked(
            (
                entry
                for entry in manifest.get("typeIndex", [])
                if is_editor_type(entry)
            ),
            ("editor", "config"),
            min(3, category_limit),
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

    selected_types: dict[str, dict] = {
        match[2].get("fullName"): match[2]
        for match in type_matches
        if match[2].get("fullName")
    }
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
    relation_reasons: dict[str, list[str]] = {}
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
        and term not in REQUIREMENT_TERMS
        and term not in manifest_matches
    ]

    return {
        "request": request,
        "intent": intent,
        "searchTerms": terms,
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
