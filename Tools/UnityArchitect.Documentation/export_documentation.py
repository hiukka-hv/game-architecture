#!/usr/bin/env python3
"""Export deterministic, evidence-labelled Unity Architect documentation."""

from __future__ import annotations

import argparse
import hashlib
import html
import json
import os
import re
import sys
from collections import Counter, defaultdict
from dataclasses import dataclass
from pathlib import Path
from typing import Iterable


OUTPUT_ROOT = Path("Documentation/UnityArchitect")
MANIFEST_PATH = Path("Library/UnityArchitect/Architecture/manifest.json")
PROFILE_PATH = Path(".agents/unity-architecture.json")
INVENTORY_PATH = Path(
    ".agents/knowledge/foundation-public-api-inventory.json"
)
CANDIDATES_PATH = Path(
    ".agents/knowledge/foundation-public-api-evidence-candidates.json"
)
LEDGER_PATH = Path(
    ".agents/knowledge/module-public-api-coverage-ledger.md"
)
ROOT_GUIDE_PATH = Path("AGENTS.md")
PACKAGE_ROOT = Path("Tools/UnityArchitect.Packaging/packages")

OWNER_READMES = {
    "Authentication": Path("Assets/UnityArchitect/Modules/Authentication/README.md"),
    "Optimization": Path("Assets/UnityArchitect/Modules/Optimization/README.md"),
    "PlayerProgress": Path("Assets/UnityArchitect/Modules/PlayerProgress/README.md"),
    "Advertising": Path("Assets/UnityArchitect/Modules/Advertising/README.md"),
    "Analytics": Path("Assets/UnityArchitect/Modules/Analytics/README.md"),
    "ApplicationShell": Path("Assets/Game/README.md"),
    "Audio": Path("Assets/UnityArchitect/Modules/Audio/README.md"),
    "Bootstrap": Path("Assets/UnityArchitect/README.md"),
    "Core": Path("Assets/UnityArchitect/README.md"),
    "Diagnostics": Path("Assets/UnityArchitect/Modules/Diagnostics/README.md"),
    "Events": Path("Assets/UnityArchitect/Modules/Events/README.md"),
    "GameFlow": Path("Assets/UnityArchitect/Foundation/GameFlow/README.md"),
    "Haptics": Path("Assets/UnityArchitect/Modules/Haptics/README.md"),
    "IAP": Path("Assets/UnityArchitect/Modules/IAP/README.md"),
    "Input": Path("Assets/UnityArchitect/Modules/Input/README.md"),
    "Lifecycle": Path("Assets/UnityArchitect/Modules/Lifecycle/README.md"),
    "LocalNotifications": Path(
        "Assets/UnityArchitect/Modules/LocalNotifications/README.md"
    ),
    "Localization": Path("Assets/UnityArchitect/Modules/Localization/README.md"),
    "Logging": Path("Assets/UnityArchitect/Modules/Logging/README.md"),
    "MVP": Path("Assets/UnityArchitect/Modules/MVP/README.md"),
    "Network": Path("Assets/UnityArchitect/Modules/Network/README.md"),
    "Pooling": Path("Assets/UnityArchitect/Modules/Pooling/README.md"),
    "Presentation": Path("Assets/UnityArchitect/Modules/Presentation/README.md"),
    "Privacy": Path("Assets/UnityArchitect/Modules/Privacy/README.md"),
    "Quality": Path("Assets/UnityArchitect/Modules/Quality/README.md"),
    "RemoteConfig": Path("Assets/UnityArchitect/Modules/RemoteConfig/README.md"),
    "Resource": Path("Assets/UnityArchitect/Modules/Resource/README.md"),
    "Save": Path("Assets/UnityArchitect/Modules/Save/README.md"),
    "Scene": Path("Assets/UnityArchitect/Modules/Scene/README.md"),
    "Scheduling": Path("Assets/UnityArchitect/Modules/Scheduling/README.md"),
    "Threading": Path("Assets/UnityArchitect/Modules/Threading/README.md"),
    "Time": Path("Assets/UnityArchitect/Modules/Time/README.md"),
    "Transition": Path("Assets/UnityArchitect/Modules/Transition/README.md"),
    "UINavigation": Path("Assets/UnityArchitect/Modules/UINavigation/README.md"),
}

LEDGER_ALIASES = {
    "Application shell": "ApplicationShell",
    "Local Notifications": "LocalNotifications",
    "Platforms.Unity.Bootstrap": "Bootstrap",
    "Remote Config": "RemoteConfig",
    "UI Navigation": "UINavigation",
}

READINESS_LABELS = {
    "fresh-reference-candidate": "Fresh reference candidate",
    "stale-reference-candidate": "Stale reference candidate",
    "passive-owning-contract-review": "Owning-contract review candidate",
    "provider-pending": "Provider/device review pending",
    "missing": "No compiled-reference candidate",
}

DOCUMENT_PATHS = [
    Path("README.md"),
    Path("Governance/EvidencePolicy.md"),
    Path("Project/Overview.md"),
    Path("Project/ArchitectureAndDependencies.md"),
    Path("Project/CompositionAndOwnership.md"),
    Path("Flows/StartupAndShutdown.md"),
    Path("Flows/ApplicationRoutingAndScenes.md"),
    Path("Flows/PresentationAndUI.md"),
    Path("Flows/GameplayReference.md"),
    Path("Tools/EditorTools.md"),
    Path("Tools/RuntimeDebug.md"),
    Path("Tools/AutomationAndPackaging.md"),
    Path("Adoption/NewProjectSetup.md"),
    Path("Adoption/AddingModulesAndProviders.md"),
    Path("Validation/EvidenceStatus.md"),
    Path("Validation/DeferredWork.md"),
    Path("Reference/Glossary.md"),
    Path("Reference/AssemblyIndex.md"),
    Path("Reference/PublicApiIndex.md"),
    Path("Reference/ChatGPTEvidencePack.md"),
    Path("Modules/README.md"),
]


class ExportError(RuntimeError):
    """Raised when authoritative documentation evidence is invalid."""


@dataclass(frozen=True)
class Evidence:
    manifest: dict
    profile: dict
    inventory: dict
    candidates: dict
    ledger: str
    packages: tuple[dict, ...]

    @property
    def generated_at(self) -> str:
        return str(self.manifest.get("generatedAtUtc", ""))

    @property
    def project_fingerprint(self) -> str:
        return str(self.manifest.get("projectFingerprint", ""))


def read_json(path: Path) -> dict:
    try:
        value = json.loads(path.read_text(encoding="utf-8-sig"))
    except (OSError, json.JSONDecodeError) as error:
        raise ExportError(f"Could not read JSON evidence '{path}': {error}") from error
    if not isinstance(value, dict):
        raise ExportError(f"JSON evidence '{path}' must contain an object.")
    return value


def read_text(path: Path) -> str:
    try:
        return path.read_text(encoding="utf-8-sig")
    except OSError as error:
        raise ExportError(f"Could not read evidence '{path}': {error}") from error


def load_evidence(project_root: Path) -> Evidence:
    manifest_path = project_root / MANIFEST_PATH
    manifest = read_json(manifest_path)
    inventory = read_json(project_root / INVENTORY_PATH)
    candidates = read_json(project_root / CANDIDATES_PATH)
    profile = read_json(project_root / PROFILE_PATH)
    ledger = read_text(project_root / LEDGER_PATH)

    if manifest.get("schemaVersion") != 4:
        raise ExportError("Architecture manifest schema 4 is required.")
    if inventory.get("apiSurfaceFingerprint") != candidates.get(
        "inventoryApiSurfaceFingerprint"
    ):
        raise ExportError(
            "Public API inventory and evidence-candidate map fingerprints differ."
        )
    inventory_ids = [str(api.get("id", "")) for api in inventory.get("apis", [])]
    candidate_ids = [str(api.get("id", "")) for api in candidates.get("apis", [])]
    if not inventory_ids or Counter(inventory_ids) != Counter(candidate_ids):
        raise ExportError(
            "Evidence-candidate map must reconcile every inventory API exactly once."
        )

    source_times = [
        path.stat().st_mtime
        for root in (project_root / "Assets/UnityArchitect", project_root / "Assets/Game")
        if root.is_dir()
        for path in root.rglob("*.cs")
    ]
    if source_times and manifest_path.stat().st_mtime < max(source_times):
        raise ExportError(
            "Architecture manifest is older than project-authored C# source."
        )

    packages = []
    package_root = project_root / PACKAGE_ROOT
    for package_path in sorted(package_root.glob("*.json")):
        packages.append(read_json(package_path))

    return Evidence(
        manifest=manifest,
        profile=profile,
        inventory=inventory,
        candidates=candidates,
        ledger=ledger,
        packages=tuple(packages),
    )


def slug(value: str) -> str:
    separated = re.sub(r"(?<=[a-z0-9])(?=[A-Z])", "-", value.strip())
    normalized = re.sub(r"[^a-z0-9]+", "-", separated.lower())
    return normalized.strip("-") or "document"


def yaml_value(value: object) -> str:
    if value is None:
        return "null"
    if isinstance(value, bool):
        return "true" if value else "false"
    if isinstance(value, (int, float)):
        return str(value)
    return json.dumps(str(value), ensure_ascii=False)


def front_matter(
    evidence: Evidence,
    document_id: str,
    title: str,
    document_type: str,
    status: str = "generated",
    verification_level: str = "repository-evidence",
    implementation_state: str = "mixed",
    sources: Iterable[Path] = (),
) -> str:
    source_values = [path.as_posix() for path in sources]
    lines = [
        "---",
        f"document_id: {yaml_value(document_id)}",
        f"title: {yaml_value(title)}",
        f"document_type: {yaml_value(document_type)}",
        f"status: {yaml_value(status)}",
        f"verification_level: {yaml_value(verification_level)}",
        f"implementation_state: {yaml_value(implementation_state)}",
        f"last_verified_at: {yaml_value(evidence.generated_at)}",
        f"project_fingerprint: {yaml_value(evidence.project_fingerprint)}",
        "source_scope:",
    ]
    lines.extend(f"  - {yaml_value(value)}" for value in source_values)
    if not source_values:
        lines.append("  - null")
    lines.extend(["---", ""])
    return "\n".join(lines)


def cell(value: object) -> str:
    return html.escape(str(value), quote=False).replace("|", "&#124;").replace("\n", " ")


def rel_link(project_root: Path, document: Path, target: Path, label: str) -> str:
    document_path = project_root / OUTPUT_ROOT / document
    target_path = project_root / target
    relative = os.path.relpath(target_path, document_path.parent).replace("\\", "/")
    return f"[{label}]({relative})"


def doc_link(document: Path, target: Path, label: str) -> str:
    relative = os.path.relpath(target, document.parent).replace("\\", "/")
    return f"[{label}]({relative})"


def first_paragraph(markdown: str) -> str:
    paragraphs: list[str] = []
    current: list[str] = []
    fenced = False
    for raw_line in markdown.splitlines():
        line = raw_line.strip()
        if line.startswith("```"):
            fenced = not fenced
            continue
        if fenced or line.startswith("#") or line.startswith("---"):
            if current:
                paragraphs.append(" ".join(current))
                current = []
            continue
        if not line:
            if current:
                paragraphs.append(" ".join(current))
                current = []
            continue
        if line.startswith(("- ", "* ", ">", "|")):
            if current:
                paragraphs.append(" ".join(current))
                current = []
            continue
        current.append(line)
    if current:
        paragraphs.append(" ".join(current))
    for paragraph in paragraphs:
        if len(paragraph) >= 20:
            return re.sub(r"\s+", " ", paragraph).strip()
    return "No concise overview is available in the canonical README."


def ledger_statuses(ledger: str) -> dict[str, str]:
    result: dict[str, str] = {}
    pattern = re.compile(r"^- \*\*(.+?) — (.+?)\*\*$", re.MULTILINE)
    for match in pattern.finditer(ledger):
        raw_owner = match.group(1).strip()
        owner = LEDGER_ALIASES.get(raw_owner, raw_owner.replace(" ", ""))
        result.setdefault(owner, match.group(2).strip())
    return result


def owner_records(evidence: Evidence) -> list[dict]:
    return sorted(evidence.inventory.get("owners", []), key=lambda item: item["owner"])


def apis_by_owner(evidence: Evidence) -> dict[str, list[dict]]:
    result: dict[str, list[dict]] = defaultdict(list)
    for api in evidence.inventory.get("apis", []):
        result[str(api["primaryOwner"])].append(api)
    for values in result.values():
        values.sort(key=lambda item: (item["assembly"], item["type"], item["kind"], item["signature"], item["id"]))
    return result


def candidates_by_id(evidence: Evidence) -> dict[str, dict]:
    return {str(api["id"]): api for api in evidence.candidates.get("apis", [])}


def assemblies_by_owner(evidence: Evidence) -> dict[str, list[dict]]:
    result: dict[str, list[dict]] = defaultdict(list)
    for assembly in evidence.inventory.get("assemblies", []):
        result[str(assembly["primaryOwner"])].append(assembly)
    for values in result.values():
        values.sort(key=lambda item: item["name"])
    return result


def package_owners(evidence: Evidence, owner_apis: dict[str, list[dict]]) -> dict[str, list[dict]]:
    result: dict[str, list[dict]] = defaultdict(list)
    sources = {
        owner: {str(api.get("sourcePath", "")) for api in apis}
        for owner, apis in owner_apis.items()
    }
    for package in evidence.packages:
        mappings = package.get("contentMappings", [])
        roots = [str(mapping.get("sourceDirectory", "")).rstrip("/") + "/" for mapping in mappings]
        for owner, paths in sources.items():
            if any(any(path.startswith(root) for root in roots) for path in paths):
                result[owner].append(package)
    for values in result.values():
        values.sort(key=lambda item: item.get("name", ""))
    return result


def source_roots(apis: list[dict]) -> list[str]:
    roots: set[str] = set()
    for api in apis:
        path = str(api.get("sourcePath", ""))
        parts = Path(path).parts
        if len(parts) < 3:
            continue
        boundary = len(parts) - 1
        for marker in ("Runtime", "Editor", "Providers", "Tests"):
            if marker in parts:
                boundary = parts.index(marker) + 1
                break
        roots.add(Path(*parts[:boundary]).as_posix())
    return sorted(roots)


def internal_references(evidence: Evidence, assembly_names: set[str]) -> list[str]:
    result: set[str] = set()
    for assembly in evidence.manifest.get("assemblies", []):
        if assembly.get("name") not in assembly_names:
            continue
        for reference in assembly.get("references", []):
            if str(reference).startswith(("UnityArchitect.", "Game.")) and reference not in assembly_names:
                result.add(str(reference))
    return sorted(result)


def module_descriptions(
    project_root: Path,
    evidence: Evidence,
    owner_packages: dict[str, list[dict]],
) -> dict[str, str]:
    result = {}
    for owner in (item["owner"] for item in owner_records(evidence)):
        package_name = f"com.unityarchitect.{slug(owner)}"
        package = next(
            (
                item
                for item in owner_packages.get(owner, [])
                if item.get("name") == package_name
            ),
            None,
        )
        if package is None and owner == "Bootstrap":
            package = next(
                (
                    item
                    for item in owner_packages.get(owner, [])
                    if item.get("name")
                    == "com.unityarchitect.platforms.unity.bootstrap"
                ),
                None,
            )
        if package and package.get("description"):
            result[owner] = str(package["description"])
            continue
        readme = OWNER_READMES.get(owner)
        if readme and (project_root / readme).is_file():
            result[owner] = first_paragraph(read_text(project_root / readme))
        else:
            result[owner] = "No canonical module README is assigned to this inventory owner."
    return result


def literal_menu_items(project_root: Path) -> list[tuple[str, str]]:
    pattern = re.compile(r"\[MenuItem\(\s*\"([^\"]+)\"", re.MULTILINE)
    result: list[tuple[str, str]] = []
    for base in (project_root / "Assets/UnityArchitect", project_root / "Assets/Game"):
        if not base.is_dir():
            continue
        for path in sorted(base.rglob("*.cs")):
            text = path.read_text(encoding="utf-8-sig", errors="replace")
            for match in pattern.finditer(text):
                menu = match.group(1)
                if not menu.endswith(" Validation"):
                    result.append((menu, path.relative_to(project_root).as_posix()))
    return sorted(set(result))


def runtime_debug_pages(project_root: Path) -> list[str]:
    root = project_root / "Assets/Game/Runtime/Debugging/Pages"
    if not root.is_dir():
        return []
    return [path.relative_to(project_root).as_posix() for path in sorted(root.glob("*.cs"))]


def module_document(
    project_root: Path,
    evidence: Evidence,
    owner: str,
    owner_summary: dict,
    apis: list[dict],
    candidate_index: dict[str, dict],
    assemblies: list[dict],
    packages: list[dict],
    descriptions: dict[str, str],
    ledger: dict[str, str],
) -> str:
    document = Path(f"Modules/{owner}.md")
    readme = OWNER_READMES.get(owner)
    sources = [INVENTORY_PATH, CANDIDATES_PATH, LEDGER_PATH, MANIFEST_PATH]
    if readme:
        sources.append(readme)
    text = front_matter(
        evidence,
        f"UA-MODULE-{slug(owner).upper()}",
        owner,
        "module",
        status="generated-current",
        verification_level="mixed-curated-and-inventory",
        implementation_state=ledger.get(owner, "Inventory snapshot only"),
        sources=sources,
    )
    text += f"# {owner}\n\n"
    text += f"{descriptions[owner]}\n\n"
    text += "## Evidence classification\n\n"
    text += f"- Curated ledger status: **{ledger.get(owner, 'Not classified in the ledger')}**.\n"
    text += f"- Inventory campaign: `{owner_summary.get('campaign', 'n/a')}`.\n"
    text += f"- Public types: **{owner_summary.get('types', 0)}**.\n"
    text += f"- Public API entries: **{len(apis)}**.\n"
    text += "- API inventory proves surface identity only. Candidate references below are navigation evidence, not behavioral verification.\n"
    if readme:
        text += f"- Canonical operational guide: {rel_link(project_root, document, readme, readme.as_posix())}.\n"
    text += f"- Coverage ledger: {rel_link(project_root, document, LEDGER_PATH, 'module-public-api-coverage-ledger.md')}.\n\n"

    manifest_modules = []
    assembly_names = {assembly["name"] for assembly in assemblies}
    for module in evidence.manifest.get("modules", []):
        if module.get("assembly") in assembly_names:
            manifest_modules.append(module)
    text += "## Runtime composition records\n\n"
    if manifest_modules:
        text += "| Module type | Assembly | Layer | Declared module dependencies | Status |\n"
        text += "|---|---|---|---|---|\n"
        for module in sorted(manifest_modules, key=lambda item: (item.get("assembly", ""), item.get("typeName", ""))):
            dependencies = ", ".join(module.get("dependencies", [])) or "—"
            text += f"| `{cell(module.get('typeName', ''))}` | `{cell(module.get('assembly', ''))}` | {cell(module.get('layer', ''))} | {cell(dependencies)} | {cell(module.get('dependencyStatus', ''))} |\n"
    else:
        text += "No `IModule` composition record is attributed to this owner in the manifest. This can be valid for a Game-owned shell or a contract-only surface.\n"
    text += "\n"

    text += "## Assemblies and dependency boundary\n\n"
    text += "| Assembly | Owner kind | Source mode | Types | APIs |\n"
    text += "|---|---|---|---:|---:|\n"
    for assembly in assemblies:
        text += f"| `{cell(assembly['name'])}` | {cell(assembly.get('ownerKind', ''))} | {cell(assembly.get('sourceMode', ''))} | {assembly.get('typeCount', 0)} | {assembly.get('apiEntryCount', 0)} |\n"
    references = internal_references(evidence, assembly_names)
    text += "\nInternal assembly references outside this owner:\n\n"
    if references:
        text += "\n".join(f"- `{reference}`" for reference in references) + "\n"
    else:
        text += "- None recorded.\n"

    text += "\n## Source and package adoption\n\n"
    roots = source_roots(apis)
    text += "Project-authored source boundaries observed in the inventory:\n\n"
    text += "\n".join(f"- `{root}`" for root in roots) if roots else "- No source path recorded."
    text += "\n\n"
    if packages:
        text += "Package specifications that include this owner's source:\n\n"
        text += "| Package | Version | Description | Dependencies |\n"
        text += "|---|---|---|---|\n"
        for package in packages:
            deps = ", ".join(sorted(package.get("dependencies", {}))) or "—"
            text += f"| `{cell(package.get('name', ''))}` | `{cell(package.get('version', ''))}` | {cell(package.get('description', ''))} | {cell(deps)} |\n"
    else:
        text += "No standalone package specification is currently mapped to this owner.\n"

    readiness = Counter(candidate_index[api["id"]].get("readiness", "missing") for api in apis)
    text += "\n## Validation and lifecycle review boundary\n\n"
    text += "| Candidate class | Count | Meaning |\n"
    text += "|---|---:|---|\n"
    for key in sorted(READINESS_LABELS):
        text += f"| `{key}` | {readiness.get(key, 0)} | {READINESS_LABELS[key]} |\n"
    lifecycle_types = sorted(
        {
            api["type"]
            for api in apis
            if re.search(
                r"(Initialize|Shutdown|Dispose|Enter|Exit|Load|Unload|Release|Cancel|Start|Stop)",
                f"{api['type']} {api['signature']}",
            )
        }
    )
    text += "\nLifecycle-related types found by name (review candidates, not proof):\n\n"
    if lifecycle_types:
        text += "\n".join(f"- `{item}`" for item in lifecycle_types) + "\n"
    else:
        text += "- None found by the bounded naming scan.\n"

    text += "\n## Public API inventory\n\n"
    text += "Each `api:<sha256>` value is a stable inventory identifier. Readiness is only a pointer to possible evidence.\n\n"
    text += "| Stable API ID | Assembly | Declaring type | Kind | Visibility | Signature | Source | Readiness |\n"
    text += "|---|---|---|---|---|---|---|---|\n"
    for api in apis:
        candidate = candidate_index[api["id"]]
        text += (
            f"| `api:{api['id']}` | `{cell(api['assembly'])}` | "
            f"`{cell(api['type'])}` | {cell(api['kind'])} | "
            f"{cell(api['visibility'])} | `{cell(api['signature'])}` | "
            f"`{cell(api.get('sourcePath', ''))}` | "
            f"`{cell(candidate.get('readiness', 'missing'))}` |\n"
        )
    text += "\n## Deferred work\n\n"
    text += "Promote individual APIs or this module only after the canonical coverage ledger records the owning contract and current evidence. Provider/device boundaries and missing candidates remain explicit; this generated file never changes those semantic decisions.\n"
    return text


def build_documents(project_root: Path, evidence: Evidence) -> dict[Path, str]:
    documents: dict[Path, str] = {}
    owners = owner_records(evidence)
    owner_names = [item["owner"] for item in owners]
    owner_index = {item["owner"]: item for item in owners}
    owner_apis = apis_by_owner(evidence)
    candidate_index = candidates_by_id(evidence)
    owner_assemblies = assemblies_by_owner(evidence)
    packages = package_owners(evidence, owner_apis)
    descriptions = module_descriptions(project_root, evidence, packages)
    ledger = ledger_statuses(evidence.ledger)
    menus = literal_menu_items(project_root)
    debug_pages = runtime_debug_pages(project_root)
    inventory_summary = evidence.inventory.get("summary", {})
    candidate_summary = evidence.candidates.get("summary", {})
    scenes = [scene for catalog in evidence.manifest.get("sceneCatalogs", []) for scene in catalog.get("scenes", [])]
    phases = [phase for pipeline in evidence.manifest.get("gameFlowPipelines", []) for phase in pipeline.get("phases", [])]

    path = Path("README.md")
    documents[path] = front_matter(
        evidence,
        "UA-DOCS-INDEX",
        "Unity Architect Documentation",
        "index",
        implementation_state="generated-from-current-evidence",
        sources=[MANIFEST_PATH, INVENTORY_PATH, CANDIDATES_PATH, LEDGER_PATH],
    ) + f"""# Unity Architect Documentation

This documentation workspace is generated deterministically from repository evidence. It covers the project architecture, {len(owner_names)} owner modules, {inventory_summary.get('apiEntries', 0)} public API entries, GameFlow, scene/UI/gameplay flows, tools and adoption.

## Start here

- {doc_link(path, Path('Project/Overview.md'), 'Project overview')}
- {doc_link(path, Path('Project/ArchitectureAndDependencies.md'), 'Architecture and dependencies')}
- {doc_link(path, Path('Project/CompositionAndOwnership.md'), 'Composition and ownership')}
- {doc_link(path, Path('Modules/README.md'), 'Module catalog')}
- {doc_link(path, Path('Reference/PublicApiIndex.md'), 'Public API index')}
- {doc_link(path, Path('Flows/StartupAndShutdown.md'), 'Startup and shutdown')}
- {doc_link(path, Path('Flows/ApplicationRoutingAndScenes.md'), 'Application routing and scenes')}
- {doc_link(path, Path('Flows/PresentationAndUI.md'), 'Presentation and UI')}
- {doc_link(path, Path('Tools/EditorTools.md'), 'Editor tools')}
- {doc_link(path, Path('Adoption/NewProjectSetup.md'), 'New project setup')}
- {doc_link(path, Path('Validation/EvidenceStatus.md'), 'Evidence status')}

## Reading rules

`repository-evidence` means the content is traced to source, an asset/config snapshot or a canonical document. It does not mean every behavior has been tested. Semantic status comes only from the coverage ledger; the inventory and candidate map never upgrade verification on their own.
"""

    path = Path("Governance/EvidencePolicy.md")
    documents[path] = front_matter(
        evidence,
        "UA-GOV-EVIDENCE",
        "Evidence Policy",
        "governance",
        implementation_state="policy",
        sources=[ROOT_GUIDE_PATH, LEDGER_PATH, INVENTORY_PATH, CANDIDATES_PATH],
    ) + """# Evidence Policy

## Classification

- **Verified project fact**: read directly from source, assets/config, a fresh manifest or a current validation result.
- **Curated behavioral evidence**: the coverage ledger links the API/contract to a specific test, consumer, lifecycle, Editor or device evidence.
- **Reference candidate**: a compiled test/consumer references the API; read its behavior before treating it as proof.
- **Inferred structure**: a relationship inferred from names/types/paths; always label it as inference.
- **Pending**: no sufficiently authoritative evidence yet, or the evidence is stale or missing.

## Boundaries

The inventory proves public-surface identity and drift. The candidate map supports navigation. Neither replaces the coverage ledger, runtime evidence or device measurement. Generated documentation does not change semantic status and does not turn plans into implementation.

## Refresh

1. Import source in the correct Unity project and export the manifest.
2. Require Architecture Doctor to pass 9/9.
3. Regenerate the inventory and the evidence-candidate map.
4. Run the documentation exporter.
5. Run the exporter with `--check` and review the diff before publishing an Evidence Pack.
"""

    path = Path("Project/Overview.md")
    counts = {
        "Assemblies": len(evidence.manifest.get("assemblies", [])),
        "Composition modules": len(evidence.manifest.get("modules", [])),
        "Indexed types": len(evidence.manifest.get("typeIndex", [])),
        "Scene catalog entries": len(scenes),
        "GameFlow phases": len(phases),
        "Manifest validation records": len(evidence.manifest.get("validation", [])),
        "Public API entries": inventory_summary.get("apiEntries", 0),
    }
    documents[path] = front_matter(
        evidence,
        "UA-PROJECT-OVERVIEW",
        "Project Overview",
        "overview",
        implementation_state="current-manifest-snapshot",
        sources=[MANIFEST_PATH, PROFILE_PATH, ROOT_GUIDE_PATH],
    ) + "# Project Overview\n\nUnity Architect is a reusable, production-oriented Unity architecture. Source is organized into Core, Systems, Unity platform adapters, GameFlow and Game-owned composition.\n\n## Current snapshot\n\n| Metric | Value |\n|---|---:|\n" + "".join(f"| {label} | {value} |\n" for label, value in counts.items()) + f"""

- Unity: `{evidence.manifest.get('unityVersion', '')}`
- Active build target: `{evidence.manifest.get('activeBuildTarget', '')}`
- Manifest fingerprint: `{evidence.project_fingerprint}`
- API surface fingerprint: `{evidence.inventory.get('apiSurfaceFingerprint', '')}`

## Architectural direction

`Core -> Systems -> Platforms.Unity -> GameFlow -> Genres -> Game`

Bootstrap constructs the application and starts GameFlow. Persistent owns shared services across routes. Presentation owns presentation-scoped infrastructure. Game owns final composition, feature installers, presenters and content policy.
"""

    path = Path("Project/ArchitectureAndDependencies.md")
    assembly_rows = []
    for assembly in sorted(evidence.manifest.get("assemblies", []), key=lambda item: item["name"]):
        internal = [reference for reference in assembly.get("references", []) if str(reference).startswith(("UnityArchitect.", "Game."))]
        assembly_rows.append(f"| `{cell(assembly['name'])}` | {'Editor' if assembly.get('editorOnly') else 'Runtime'} | {assembly.get('sourceCount', 0)} | {cell(', '.join(internal) or '—')} |\n")
    documents[path] = front_matter(
        evidence,
        "UA-PROJECT-DEPENDENCIES",
        "Architecture and Dependencies",
        "architecture",
        sources=[MANIFEST_PATH, PROFILE_PATH, ROOT_GUIDE_PATH],
    ) + """# Architecture and Dependencies

Profile order is the canonical permitted layer order. The fresh manifest proves current assembly references are internally resolvable and pass the repository dependency-order validator.

## Assemblies

| Assembly | Scope | Sources | Internal references |
|---|---|---:|---|
""" + "".join(assembly_rows) + f"""

See {doc_link(path, Path('Reference/AssemblyIndex.md'), 'Assembly Index')} for the compact complete index and {doc_link(path, Path('Modules/README.md'), 'module ownership')} for API ownership.
"""

    path = Path("Project/CompositionAndOwnership.md")
    module_rows = []
    for module in sorted(evidence.manifest.get("modules", []), key=lambda item: (item.get("layer", ""), item.get("assembly", ""), item.get("typeName", ""))):
        module_rows.append(f"| `{cell(module.get('typeName', ''))}` | `{cell(module.get('assembly', ''))}` | {cell(module.get('layer', ''))} | {cell(', '.join(module.get('dependencies', [])) or '—')} | {cell(module.get('dependencyStatus', ''))} |\n")
    documents[path] = front_matter(
        evidence,
        "UA-PROJECT-COMPOSITION",
        "Composition and Ownership",
        "architecture",
        sources=[MANIFEST_PATH, ROOT_GUIDE_PATH],
    ) + """# Composition and Ownership

Composition order is declared through modules/installers and service dependencies, not GameObject hierarchy or Inspector component order. Foundation owns lifecycle mechanics; reusable modules own capabilities/provider boundaries; Game owns final composition and product policy.

## Manifest composition records

| Module type | Assembly | Layer | Declared dependencies | Status |
|---|---|---|---|---|
""" + "".join(module_rows) + """

## Runtime ownership

- Bootstrap constructs and starts the application through GameFlow.
- Persistent services survive scene navigation and shut down through application ownership.
- Route-local scenes own local services and release them with route leases.
- Application UI remains outside route lifetime; screen and popup ownership remains inside UI Navigation scopes.
- Feature contributors prepare and release route content without owning the global navigation transaction.
"""

    path = Path("Flows/StartupAndShutdown.md")
    phase_sections = []
    for phase in phases:
        lines = [f"### {phase.get('index', 0) + 1}. {phase.get('name', '')}", "", f"Mode: `{phase.get('executionMode', '')}` · Weight: `{phase.get('totalProgressWeight', 0)}`"]
        condition = phase.get("condition", {}).get("type", "")
        if condition:
            lines.append(f"Condition: `{condition}`")
        lines.extend(["", "| Step | Type | Failure | Retry | Timeout | Scenes |", "|---:|---|---|---:|---:|---|"])
        for step in phase.get("steps", []):
            lines.append(f"| {step.get('index', 0) + 1} | `{cell(step.get('asset', {}).get('type', ''))}` | {cell(step.get('failureMode', ''))} | {step.get('maxRetryCount', 0)} | {step.get('timeoutSeconds', 0)}s | {cell(', '.join(step.get('referencedSceneIds', [])) or '—')} |")
        phase_sections.append("\n".join(lines))
    documents[path] = front_matter(
        evidence,
        "UA-FLOW-STARTUP",
        "Startup and Shutdown",
        "flow",
        sources=[MANIFEST_PATH, ROOT_GUIDE_PATH, Path("Assets/UnityArchitect/Foundation/GameFlow/README.md")],
    ) + "# Startup and Shutdown\n\nThe phase and step table below is asset evidence from the fresh architecture manifest. Runtime guarantees must still be read from the coverage ledger.\n\n## Startup pipeline\n\n" + "\n\n".join(phase_sections) + """

## Shutdown ownership

Application shutdown runs through the Core application owner. Scene/route/UI resources release through their owning scopes and leases. Repeated shutdown, cancellation and failure cleanup are normal lifecycle paths; exact behavioral coverage remains classified in the ledger.
"""

    path = Path("Flows/ApplicationRoutingAndScenes.md")
    scene_rows = []
    for scene in sorted(scenes, key=lambda item: item.get("index", 0)):
        scene_rows.append(f"| `{cell(scene.get('id', ''))}` | `{cell(scene.get('address', ''))}` | {'Yes' if scene.get('persistent') else 'No'} | `{cell(scene.get('detectedServiceScope', 'None'))}` | `{cell(scene.get('sceneAsset', {}).get('assetPath', ''))}` | {cell(', '.join(scene.get('sceneInstallerTypes', [])) or '—')} |\n")
    routing_types = sorted({item["fullName"] for item in evidence.manifest.get("typeIndex", []) if "ApplicationRouting" in item.get("sourcePath", "")})
    documents[path] = front_matter(
        evidence,
        "UA-FLOW-ROUTING",
        "Application Routing and Scenes",
        "flow",
        sources=[MANIFEST_PATH, OWNER_READMES["Scene"], OWNER_READMES["Transition"], OWNER_READMES["UINavigation"]],
    ) + """# Application Routing and Scenes

Application Routing owns startup entry and later route handoffs. A configured navigation-loading scene may own the visual gap; when omitted, the shared transition keeps a valid visual owner until the target commits. Routes select scene assets/configuration rather than hard-coded scene strings in consumers.

## Scene catalog

| ID | Address | Persistent | Detected scope | Scene asset | Installers |
|---|---|---|---|---|---|
""" + "".join(scene_rows) + "\n## Routing implementation types\n\n" + "\n".join(f"- `{item}`" for item in routing_types) + """

## Ownership sequence

1. Keep the source visual owner active.
2. Cover with navigation loading or the shared transition.
3. Load and prepare the target route and ordered feature contributors.
4. Commit target ownership and active scene.
5. Release the exited route according to its retention policy.
6. Reveal the target and release temporary loading ownership.

Failure before commit restores the source and releases partial target ownership. Exact cancellation and rollback claims remain bounded by the ledger evidence.
"""

    path = Path("Flows/PresentationAndUI.md")
    presentation_types = sorted({item["fullName"] for item in evidence.manifest.get("typeIndex", []) if any(token in item.get("assembly", "") for token in ("Presentation", "UINavigation", "MVP"))})
    documents[path] = front_matter(
        evidence,
        "UA-FLOW-PRESENTATION",
        "Presentation and UI",
        "flow",
        sources=[OWNER_READMES["Presentation"], OWNER_READMES["UINavigation"], Path("Assets/Game/Runtime/Persistent/ApplicationUi/README.md"), MANIFEST_PATH],
    ) + """# Presentation and UI

## Ownership model

- `UnityUIScope` coordinates UI lifecycle within a valid UI scope.
- Each UI object owns its own motion, localization participation and sensory feedback configuration.
- UI Navigation owns screen/popup routing and route-local UI lifetime.
- Application UI owns cross-route surfaces such as connectivity presentation, toast, banner and app-level dialogs.
- UGUI is the current implementation. Base presentation contracts remain separated from Localization, MVP, Audio, Haptics and Game policy through thin integrations/adapters.
- Nested prefab children discover their nearest valid scope; they do not require a parent button or screen to proxy localization ownership.

## Typical hierarchy

```text
Canvas
├── FullScreenLayer        # may ignore Safe Area for backgrounds
└── SafeArea
    ├── Screens
    ├── Popups
    └── Overlay
```

Canvas scaling and Safe Area adaptation are presentation infrastructure. Full-screen backgrounds can remain outside the Safe Area subtree while interactive content stays inside it.

## Indexed implementation types

""" + "\n".join(f"- `{item}`" for item in presentation_types) + "\n"

    path = Path("Flows/GameplayReference.md")
    gameplay_types = sorted({item["fullName"] for item in evidence.manifest.get("typeIndex", []) if "/Gameplay/" in item.get("sourcePath", "") or "Gameplay" in item.get("sourcePath", "")})
    gameplay_scene = next((scene for scene in scenes if scene.get("id") == "gameplay"), None)
    documents[path] = front_matter(
        evidence,
        "UA-FLOW-GAMEPLAY",
        "Gameplay Reference Flow",
        "flow",
        sources=[MANIFEST_PATH, Path("Assets/Game/README.md"), LEDGER_PATH],
    ) + f"""# Gameplay Reference Flow

Gameplay is a Game-owned consumer proof, not a genre requirement. The current scene entry is `{gameplay_scene.get('address', 'pending') if gameplay_scene else 'pending'}` and its lifetime is owned by Application Routing plus route contributors.

The reference slice exercises route loading, local scene composition, input, time/pause, scheduling, pooling, notifications and result presentation. It must not make Foundation depend on one game mode or genre.

## Indexed gameplay types

""" + "\n".join(f"- `{item}`" for item in gameplay_types) + """

## Extension rule

New game modes contribute route content through explicit contracts and leases. Puzzle, midcore hub, direct-to-gameplay and multi-area games select different initial routes/configuration without changing Bootstrap or GameFlow mechanics.
"""

    path = Path("Tools/EditorTools.md")
    menu_rows = "".join(f"| `{cell(menu)}` | `{cell(source)}` |\n" for menu, source in menus)
    documents[path] = front_matter(
        evidence,
        "UA-TOOLS-EDITOR",
        "Editor Tools",
        "tool-index",
        sources=[MANIFEST_PATH],
    ) + """# Editor Tools

This index contains literal project-authored `MenuItem` paths discoverable from current source. Menu paths defined only through constants require the owning module README or Inspector to discover.

| Menu path | Source |
|---|---|
""" + menu_rows + """

Editor tools author assets/configuration and cross-asset setup. Runtime device interaction belongs in Runtime Debug. Mutating operations must be idempotent, Undo-aware and disabled during Play Mode when they can race runtime state.
"""

    path = Path("Tools/RuntimeDebug.md")
    debug_rows = "\n".join(f"- `{item}`" for item in debug_pages) or "- No Game-owned runtime debug page files were found."
    documents[path] = front_matter(
        evidence,
        "UA-TOOLS-RUNTIME-DEBUG",
        "Runtime Debug",
        "tool-index",
        sources=[Path("Assets/Game/Runtime/Debugging")],
    ) + "# Runtime Debug\n\nRuntime Debug is reserved for recurring device/QA workflows, not one-off correctness probes. Each provider remains in its own file under `Assets/Game/Runtime/Debugging/Pages`.\n\n## Current page providers\n\n" + debug_rows + "\n"

    path = Path("Tools/AutomationAndPackaging.md")
    documents[path] = front_matter(
        evidence,
        "UA-TOOLS-AUTOMATION",
        "Automation and Packaging",
        "tool-index",
        sources=[Path("Tools/UnityArchitect.Automation/README.md"), Path("Tools/UnityArchitect.Packaging/README.md"), Path("Tools/UnityArchitect.PublicApi/README.md")],
    ) + f"""# Automation and Packaging

## Filesystem automation

The Unity automation bridge accepts bounded compile/test requests tied to source hashes and writes machine-readable results. Domain reload, timeout, stale active state and exact NUnit result freshness are explicit lifecycle boundaries. See {rel_link(project_root, path, Path('Tools/UnityArchitect.Automation/README.md'), 'Automation README')}.

## Package export

Package specifications map approved source directories into versioned UPM packages with explicit internal and consumer dependencies. {len(evidence.packages)} package specifications are present. See {rel_link(project_root, path, Path('Tools/UnityArchitect.Packaging/README.md'), 'Packaging README')}.

## Public API inventory

The inventory tool reads imported assemblies, uses declared source fallback only where configured, and generates identity plus evidence-navigation snapshots. See {rel_link(project_root, path, Path('Tools/UnityArchitect.PublicApi/README.md'), 'Public API README')}.
"""

    path = Path("Adoption/NewProjectSetup.md")
    documents[path] = front_matter(
        evidence,
        "UA-ADOPTION-NEW-PROJECT",
        "New Project Setup",
        "adoption",
        sources=[ROOT_GUIDE_PATH, Path("Tools/UnityArchitect.Packaging/README.md"), Path("Assets/UnityArchitect/README.md")],
    ) + """# New Project Setup

## Run this repository

1. Open the repository root in the Unity version pinned in
   `ProjectSettings/ProjectVersion.txt`. Let Package Manager resolve the existing
   manifest and wait for compilation to finish.
2. Open `Assets/Game/Scenes/Application/Bootstrap.unity`. Check the Game-owned
   runtime configuration and the service configurations under
   `Assets/Game/Configs/Services`; keep test environments separate from production.
3. Enter Play Mode from Bootstrap. The configured GameFlow pipeline should load
   Persistent services and reach the initial application route. Stop Play Mode
   to verify shutdown; report the first failed startup step if it cannot proceed.
4. Use the owning module README for external providers. Unity Hub sign-in alone
   does not configure provider credentials, project environments or cloud access.
   Do not reset user data as an onboarding step.

## Adopt packages in a different project

This is a separate composition task; copying the sample Bootstrap scene does
not establish that all required packages and provider assets exist.

1. Read `Tools/UnityArchitect.Packaging/README.md` and choose published/exported
   packages with their declared dependencies. Install Core and the Unity Bootstrap package plus their declared consumer dependencies.
2. Add only the capability packages required by the game.
3. Create the Game-owned composition/installers and validate the full service graph before build.
4. Configure Persistent services and the GameFlow startup pipeline.
5. Add scene catalog/routes and choose an initial route in Game-owned configuration.
6. Add presentation integrations only when the game uses Localization, MVP, Audio or Haptics.
7. Run first-use validators, compile affected assemblies and verify startup/shutdown in Play Mode.

Expected acceptance: the new consumer compiles, its configured initial route
loads, shutdown releases its owned services, and missing optional providers have
an explicit supported outcome. Package installation alone does not prove this.

Packages remain independent: UI base does not hard-depend on Localization, MVP, Audio, Haptics or Game. Providers keep external credentials/platform-console setup explicit.
"""

    path = Path("Adoption/AddingModulesAndProviders.md")
    package_rows = []
    for package in sorted(evidence.packages, key=lambda item: item.get("name", "")):
        dependencies = ", ".join(sorted(package.get("dependencies", {}))) or "—"
        package_rows.append(f"| `{cell(package.get('name', ''))}` | `{cell(package.get('version', ''))}` | {cell(package.get('description', ''))} | {cell(dependencies)} |\n")
    documents[path] = front_matter(
        evidence,
        "UA-ADOPTION-MODULES",
        "Adding Modules and Providers",
        "adoption",
        sources=[PACKAGE_ROOT / "core.json", Path("Tools/UnityArchitect.Packaging/README.md"), ROOT_GUIDE_PATH],
    ) + """# Adding Modules and Providers

Use one explicit extension semantic: `Configure`, `Replace`, ordered `Add`, or `Decorate`. Module dependencies order capabilities; provider packages adapt external SDKs without moving provider policy into base modules.

## Package catalog

| Package | Version | Capability | Internal dependencies |
|---|---|---|---|
""" + "".join(package_rows) + """

## Adoption review

For every module/provider identify package references, assembly references, module dependencies, installer/config assets, scene objects, Addressables/catalog entries, provider credentials and platform settings. Setup tools should be discoverable, idempotent and safe to rerun; do not add a custom Editor for a few clear fields.
"""

    path = Path("Validation/EvidenceStatus.md")
    evidence_rows = "".join(f"| {cell(item['owner'])} | {cell(ledger.get(item['owner'], 'Not classified'))} | {item.get('apiEntries', 0)} | {item.get('sourceFallbackAssemblies', 0)} |\n" for item in owners)
    documents[path] = front_matter(
        evidence,
        "UA-VALIDATION-STATUS",
        "Evidence Status",
        "validation",
        sources=[MANIFEST_PATH, INVENTORY_PATH, CANDIDATES_PATH, LEDGER_PATH],
    ) + f"""# Evidence Status

## Snapshot health

- Architecture manifest: schema `{evidence.manifest.get('schemaVersion')}`, fresh at export, `{len(evidence.manifest.get('validation', []))}` validation records, `{sum(1 for item in evidence.manifest.get('validation', []) if not item.get('success'))}` issues.
- Public API inventory: `{inventory_summary.get('apiEntries', 0)}` entries, fingerprint `{evidence.inventory.get('apiSurfaceFingerprint', '')}`.
- Candidate map: `{candidate_summary.get('freshReferenceCandidates', 0)}` fresh, `{candidate_summary.get('staleReferenceCandidates', 0)}` stale, `{candidate_summary.get('passiveOwningContractReview', 0)}` owning-contract review, `{candidate_summary.get('providerPending', 0)}` provider/device pending, `{candidate_summary.get('missing', 0)}` missing.
- Semantic decisions assigned automatically: `{candidate_summary.get('semanticDecisions', 0)}`. Expected: zero.

## Owner status

| Owner | Curated ledger status | APIs | Source-fallback assemblies |
|---|---|---:|---:|
""" + evidence_rows + "\n"

    path = Path("Validation/DeferredWork.md")
    stale_assemblies = [item for item in evidence.candidates.get("evidenceAssemblies", []) if item.get("freshness") != "fresh"]
    deferred_rows = "".join(f"| `{cell(item.get('name', ''))}` | {cell(item.get('kind', ''))} | {cell(item.get('freshness', ''))} | `{cell(item.get('asmdefPath', ''))}` |\n" for item in stale_assemblies)
    documents[path] = front_matter(
        evidence,
        "UA-VALIDATION-DEFERRED",
        "Deferred Work",
        "validation",
        verification_level="explicit-pending-boundaries",
        implementation_state="pending",
        sources=[CANDIDATES_PATH, LEDGER_PATH],
    ) + f"""# Deferred Work

Generated candidate gaps are navigation data, not a prioritized roadmap:

- No compiled-reference candidate: **{candidate_summary.get('missing', 0)}** APIs.
- Stale reference candidate: **{candidate_summary.get('staleReferenceCandidates', 0)}** APIs.
- Provider/device review pending: **{candidate_summary.get('providerPending', 0)}** APIs.
- Owning-contract review candidates: **{candidate_summary.get('passiveOwningContractReview', 0)}** APIs.

## Non-fresh evidence assemblies

| Assembly | Kind | Freshness | asmdef |
|---|---|---|---|
""" + deferred_rows + """

Use the coverage ledger for the semantic gap and campaign order. Device performance, visual quality, physical input, provider consoles and platform behavior remain pending unless an exact ledger entry says otherwise.
"""

    path = Path("Reference/Glossary.md")
    documents[path] = front_matter(
        evidence,
        "UA-REFERENCE-GLOSSARY",
        "Glossary",
        "reference",
        sources=[ROOT_GUIDE_PATH, LEDGER_PATH],
    ) + """# Glossary

- **Application UI** — persistent cross-route UI owner for app-level surfaces.
- **Application Route** — configured destination and lifetime policy coordinated by the route navigator.
- **Candidate evidence** — exact compiled reference that helps locate possible proof but is not proof by itself.
- **Composition root** — Game-owned location that selects modules, providers, replacements and ordered extensions.
- **GameFlow** — ordered startup execution with condition, scope, cancellation, progress and failure policy.
- **Inventory API ID** — SHA-256 identity of one public/protected API surface entry.
- **Persistent** — shared services and objects that survive route/scene navigation.
- **Provider** — adapter from a provider-neutral module contract to an SDK/platform implementation.
- **Route lease** — owned content prepared for a route and released according to route lifetime.
- **Runtime Debug** — on-device development/QA controls for recurring workflows.
- **UI scope** — lifecycle boundary that discovers and coordinates UI participants.
"""

    path = Path("Reference/AssemblyIndex.md")
    assembly_index_rows = []
    inventory_assembly_index = {item["name"]: item for item in evidence.inventory.get("assemblies", [])}
    for assembly in sorted(evidence.manifest.get("assemblies", []), key=lambda item: item["name"]):
        inventory_assembly = inventory_assembly_index.get(assembly["name"])
        owner = inventory_assembly.get("primaryOwner", "Not in public API scope") if inventory_assembly else "Not in public API scope"
        assembly_index_rows.append(f"| `{cell(assembly['name'])}` | {cell(owner)} | {'Editor' if assembly.get('editorOnly') else 'Runtime'} | {assembly.get('sourceCount', 0)} | {len(assembly.get('references', []))} |\n")
    documents[path] = front_matter(
        evidence,
        "UA-REFERENCE-ASSEMBLIES",
        "Assembly Index",
        "reference",
        sources=[MANIFEST_PATH, INVENTORY_PATH],
    ) + """# Assembly Index

| Assembly | Public API owner | Scope | Sources | References |
|---|---|---|---:|---:|
""" + "".join(assembly_index_rows)

    path = Path("Reference/PublicApiIndex.md")
    api_owner_rows = "".join(f"| {doc_link(path, Path('Modules') / (item['owner'] + '.md'), item['owner'])} | {item.get('types', 0)} | {item.get('apiEntries', 0)} | {item.get('sourceFallbackAssemblies', 0)} |\n" for item in owners)
    documents[path] = front_matter(
        evidence,
        "UA-REFERENCE-PUBLIC-API",
        "Public API Index",
        "api-index",
        sources=[INVENTORY_PATH, CANDIDATES_PATH, LEDGER_PATH],
    ) + f"""# Public API Index

- API surface fingerprint: `{evidence.inventory.get('apiSurfaceFingerprint', '')}`
- Inventory source fingerprint: `{evidence.inventory.get('sourceFingerprint', '')}`
- Candidate-map fingerprint: `{evidence.candidates.get('candidateMapFingerprint', '')}`
- Total entries: **{inventory_summary.get('apiEntries', 0)}**

Every stable API identifier is emitted exactly once in its primary owner's module document. This index intentionally does not duplicate identifiers.

| Owner | Types | APIs | Source-fallback assemblies |
|---|---:|---:|---:|
""" + api_owner_rows

    path = Path("Reference/ChatGPTEvidencePack.md")
    module_pack_rows = "".join(f"| {cell(item['owner'])} | {cell(ledger.get(item['owner'], 'Not classified'))} | {item.get('apiEntries', 0)} |\n" for item in owners)
    scene_pack_rows = "".join(f"| `{cell(scene.get('id', ''))}` | `{cell(scene.get('address', ''))}` | {'persistent' if scene.get('persistent') else 'route/local'} | `{cell(scene.get('detectedServiceScope', 'None'))}` |\n" for scene in scenes)
    phase_pack_rows = "".join(f"| {phase.get('index', 0) + 1} | {cell(phase.get('name', ''))} | {cell(phase.get('executionMode', ''))} | {len(phase.get('steps', []))} |\n" for phase in phases)
    documents[path] = front_matter(
        evidence,
        "UA-EVIDENCE-PACK-CHATGPT",
        "ChatGPT Evidence Pack",
        "evidence-pack",
        sources=[MANIFEST_PATH, INVENTORY_PATH, CANDIDATES_PATH, LEDGER_PATH],
    ) + f"""# ChatGPT Evidence Pack

This bounded pack may be sent to the dedicated ChatGPT project chat. It contains repository-relative evidence only and grants no source mutation authority.

## Snapshot identity

- Unity `{evidence.manifest.get('unityVersion', '')}`, build target `{evidence.manifest.get('activeBuildTarget', '')}`.
- Project fingerprint `{evidence.project_fingerprint}`.
- API surface fingerprint `{evidence.inventory.get('apiSurfaceFingerprint', '')}`.
- Candidate-map fingerprint `{evidence.candidates.get('candidateMapFingerprint', '')}`.
- Manifest: {len(evidence.manifest.get('assemblies', []))} assemblies, {len(evidence.manifest.get('modules', []))} composition modules, {len(evidence.manifest.get('typeIndex', []))} indexed types, {len(scenes)} scenes, {len(phases)} startup phases, {sum(1 for item in evidence.manifest.get('validation', []) if not item.get('success'))} manifest validation issues.
- Public API: {inventory_summary.get('apiEntries', 0)} entries across {len(owners)} owners. API presence and candidate references are not behavioral proof.

## Architecture invariants

- Dependency direction: `Core -> Systems -> Platforms.Unity -> GameFlow -> Genres -> Game`.
- Bootstrap constructs the application and starts GameFlow.
- Persistent owns shared cross-route services; Game owns final composition and product policy.
- Routes and scopes own cleanup through explicit leases/lifecycle contracts.
- A valid visual owner remains active until the next route commits.
- Base Presentation stays independent from Localization, MVP, Audio, Haptics and Game through optional integrations/adapters.

## Module evidence status

| Owner | Curated ledger status | API entries |
|---|---|---:|
{module_pack_rows}
## Scenes

| ID | Address | Lifetime | Scope |
|---|---|---|---|
{scene_pack_rows}
## Startup phases

| # | Phase | Mode | Steps |
|---:|---|---|---:|
{phase_pack_rows}
## Tool surfaces

- {len(menus)} literal Editor menu commands were found in current source.
- {len(debug_pages)} Game-owned Runtime Debug page providers were found.
- {len(evidence.packages)} package specifications are present.
- Deterministic tools cover architecture queries, filesystem Unity automation, public API inventory, package export and this documentation export.

## Explicit limits

- Candidate map: {candidate_summary.get('freshReferenceCandidates', 0)} fresh-reference, {candidate_summary.get('staleReferenceCandidates', 0)} stale-reference, {candidate_summary.get('passiveOwningContractReview', 0)} owning-contract review, {candidate_summary.get('providerPending', 0)} provider/device pending, {candidate_summary.get('missing', 0)} missing.
- Semantic verification decisions are curated only in the coverage ledger.
- Device performance, visual quality, physical input and provider-console behavior remain pending unless explicitly recorded in that ledger.
- Ask Codex for a new verified Evidence Pack whenever the working tree changes materially.
"""

    path = Path("Modules/README.md")
    module_rows = "".join(f"| {doc_link(path, Path('Modules') / (item['owner'] + '.md'), item['owner'])} | {cell(descriptions[item['owner']])} | {cell(ledger.get(item['owner'], 'Not classified'))} | {item.get('apiEntries', 0)} |\n" for item in owners)
    documents[path] = front_matter(
        evidence,
        "UA-MODULE-INDEX",
        "Module Index",
        "module-index",
        sources=[INVENTORY_PATH, LEDGER_PATH],
    ) + """# Module Index

| Owner | Purpose | Curated ledger status | APIs |
|---|---|---|---:|
""" + module_rows

    for owner in owner_names:
        document = Path(f"Modules/{owner}.md")
        documents[document] = module_document(
            project_root,
            evidence,
            owner,
            owner_index[owner],
            owner_apis.get(owner, []),
            candidate_index,
            owner_assemblies.get(owner, []),
            packages.get(owner, []),
            descriptions,
            ledger,
        )

    expected = set(DOCUMENT_PATHS) | {Path(f"Modules/{owner}.md") for owner in owner_names}
    if set(documents) != expected:
        missing = sorted(expected - set(documents))
        unexpected = sorted(set(documents) - expected)
        raise ExportError(f"Document set mismatch. Missing={missing}, unexpected={unexpected}")
    return documents


def output_fingerprint(documents: dict[Path, str]) -> str:
    digest = hashlib.sha256()
    for path, content in sorted(documents.items(), key=lambda item: item[0].as_posix()):
        digest.update(path.as_posix().encode("utf-8"))
        digest.update(b"\0")
        digest.update(content.encode("utf-8"))
        digest.update(b"\0")
    return digest.hexdigest()


def write_documents(project_root: Path, documents: dict[Path, str]) -> tuple[int, int]:
    created = 0
    updated = 0
    root = project_root / OUTPUT_ROOT
    for relative, content in sorted(documents.items(), key=lambda item: item[0].as_posix()):
        path = root / relative
        normalized = content.rstrip() + "\n"
        if path.is_file():
            if path.read_text(encoding="utf-8-sig") == normalized:
                continue
            updated += 1
        else:
            created += 1
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(normalized, encoding="utf-8", newline="\n")
    return created, updated


def validate_documents(project_root: Path, evidence: Evidence, documents: dict[Path, str]) -> list[str]:
    errors: list[str] = []
    expected_ids = [str(api["id"]) for api in evidence.inventory.get("apis", [])]
    emitted_ids: list[str] = []
    api_pattern = re.compile(r"`api:([0-9a-f]{64})`")
    link_pattern = re.compile(r"\[[^\]]+\]\(([^)]+)\)")
    required_metadata = (
        "document_id:",
        "document_type:",
        "verification_level:",
        "last_verified_at:",
        "project_fingerprint:",
        "source_scope:",
    )
    for relative, content in documents.items():
        normalized = content.rstrip() + "\n"
        if not normalized.startswith("---\n"):
            errors.append(f"{relative}: missing front matter")
        for key in required_metadata:
            if f"\n{key} " not in normalized and f"\n{key}\n" not in normalized:
                errors.append(f"{relative}: missing metadata '{key}'")
        emitted_ids.extend(api_pattern.findall(normalized))
        for target in link_pattern.findall(normalized):
            clean_target = target.split("#", 1)[0]
            if not clean_target or re.match(r"^[a-z]+://", clean_target):
                continue
            resolved = ((project_root / OUTPUT_ROOT / relative).parent / clean_target).resolve()
            output_root = (project_root / OUTPUT_ROOT).resolve()
            try:
                generated_target = resolved.relative_to(output_root)
            except ValueError:
                generated_target = None
            if generated_target in documents:
                continue
            if not resolved.exists():
                errors.append(f"{relative}: broken link '{target}'")
    if Counter(emitted_ids) != Counter(expected_ids):
        missing = sorted((Counter(expected_ids) - Counter(emitted_ids)).elements())
        duplicates = sorted(api_id for api_id, count in Counter(emitted_ids).items() if count != 1)
        errors.append(
            "Public API ID coverage mismatch: "
            f"expected={len(expected_ids)}, emitted={len(emitted_ids)}, "
            f"missing={len(missing)}, duplicate-or-extra={len(duplicates)}"
        )
    manifest_assemblies = {item["name"] for item in evidence.manifest.get("assemblies", [])}
    assembly_doc = documents.get(Path("Reference/AssemblyIndex.md"), "")
    missing_assemblies = sorted(name for name in manifest_assemblies if f"`{name}`" not in assembly_doc)
    if missing_assemblies:
        errors.append(f"Assembly index missing {len(missing_assemblies)} assemblies.")
    owner_names = {item["owner"] for item in owner_records(evidence)}
    module_paths = {path.stem for path in documents if path.parent == Path("Modules") and path.name != "README.md"}
    if module_paths != owner_names:
        errors.append("Module document owner coverage differs from inventory owners.")
    return errors


def check_documents(project_root: Path, documents: dict[Path, str]) -> list[str]:
    errors: list[str] = []
    root = project_root / OUTPUT_ROOT
    for relative, content in documents.items():
        path = root / relative
        expected = content.rstrip() + "\n"
        if not path.is_file():
            errors.append(f"Missing generated document: {relative}")
        elif path.read_text(encoding="utf-8-sig") != expected:
            errors.append(f"Generated document drift: {relative}")
    actual = {path.relative_to(root) for path in root.rglob("*.md")} if root.is_dir() else set()
    unexpected = sorted(actual - set(documents))
    errors.extend(f"Unexpected generated document: {path}" for path in unexpected)
    return errors


SOURCE_STAMP_PATH = OUTPUT_ROOT / "source-inputs.json"
SOURCE_STAMP_SCHEMA = 2
SOURCE_GROUPS = ("technical", "documentation", "evidence", "tooling")


def source_input_group(relative: Path) -> str:
    """Classify provenance for guidance only; every group remains a failing drift gate."""
    if relative in {INVENTORY_PATH, CANDIDATES_PATH, LEDGER_PATH}:
        return "evidence"
    if relative.suffix == ".md":
        return "documentation"
    if relative.parts[0] == "Tools" and relative.suffix in {".py", ".cs"}:
        return "tooling"
    # Assets, assembly/configuration/package definitions and unknown tracked
    # inputs stay conservative. This is not a semantic freshness assessment.
    return "technical"


def source_input_stamp(project_root: Path) -> dict:
    """Track authored inputs without requiring a Unity Library in source CI."""
    paths = {ROOT_GUIDE_PATH, PROFILE_PATH, INVENTORY_PATH, CANDIDATES_PATH,
             LEDGER_PATH, Path("README.md"), Path("ARCHITECTURE.md"),
             Path("ProjectSettings/ProjectVersion.txt")}
    for root in ("Assets/UnityArchitect", "Assets/Game", "Tools/UnityArchitect.Documentation",
                 "Tools/UnityArchitect.Packaging", "Tools/UnityArchitect.PublicApi"):
        for path in (project_root / root).rglob("*"):
            relative = path.relative_to(project_root)
            if (path.is_file() and not {"bin", "obj", "__pycache__"}.intersection(relative.parts)
                    and path.suffix in {".cs", ".asmdef", ".asmref", ".md", ".py", ".json",
                                        ".asset", ".unity", ".prefab", ".meta"}):
                paths.add(relative)
    digests = {group: hashlib.sha256() for group in SOURCE_GROUPS}
    counts = dict.fromkeys(SOURCE_GROUPS, 0)
    for relative in sorted(paths, key=lambda item: item.as_posix()):
        path = project_root / relative
        content_hash = hashlib.sha256(path.read_bytes()).hexdigest() if path.is_file() else "missing"
        group = source_input_group(relative)
        counts[group] += 1
        digests[group].update(f"{relative.as_posix()}\0{content_hash}\n".encode("utf-8"))
    output_root = project_root / OUTPUT_ROOT
    documents = {path.relative_to(output_root): path.read_text(encoding="utf-8-sig")
                 for path in output_root.rglob("*.md")}
    return {
        "schemaVersion": SOURCE_STAMP_SCHEMA,
        "inputCount": len(paths),
        "inputs": {group: {"count": counts[group], "fingerprint": digests[group].hexdigest()}
                   for group in SOURCE_GROUPS},
        "documentFingerprint": output_fingerprint(documents),
    }


def check_source_inputs(project_root: Path) -> list[str]:
    path = project_root / SOURCE_STAMP_PATH
    if not path.is_file():
        return ["Missing documentation source stamp; run the validated exporter with usable evidence."]
    stamp = read_json(path)
    if stamp.get("schemaVersion") != SOURCE_STAMP_SCHEMA:
        return ["Documentation stamp schema changed; run the validated exporter, not a manual stamp update."]
    current = source_input_stamp(project_root)
    inputs = stamp.get("inputs")
    if not isinstance(inputs, dict) or set(inputs) != set(SOURCE_GROUPS):
        return ["Invalid documentation input groups; regenerate through the validated exporter."]
    messages = {
        "technical": "Technical inputs changed; reconcile affected Unity/API/package evidence before export.",
        "documentation": (
            "Authored documentation changed; regenerate with existing usable evidence. "
            "Prose drift alone does not require Unity refresh or prove technical freshness."
        ),
        "evidence": "Evidence records changed; reconcile their consistency and rerun the validated exporter.",
        "tooling": "Documentation/API/package tooling changed; run affected tests and the validated exporter.",
    }
    errors = [messages[group] for group in SOURCE_GROUPS
              if inputs[group] != current["inputs"][group]]
    if stamp.get("documentFingerprint") != current["documentFingerprint"]:
        errors.append("Generated pages changed; restore or regenerate them, never accept edits by restamping.")
    if not errors and stamp != current:
        errors.append("Documentation stamp metadata differs; regenerate through the validated exporter.")
    return errors


def parse_args(argv: list[str]) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project-root", default=".", help="Unity project root.")
    parser.add_argument("--check", action="store_true", help="Fail when generated output differs.")
    parser.add_argument("--check-inputs", action="store_true",
                        help="Check committed source provenance without Unity; does not verify compiled evidence.")
    return parser.parse_args(argv)


def main(argv: list[str] | None = None) -> int:
    args = parse_args(argv or sys.argv[1:])
    project_root = Path(args.project_root).resolve()
    try:
        if args.check_inputs:
            errors = check_source_inputs(project_root)
            for error in errors:
                print(f"error: {error}", file=sys.stderr)
            if not errors:
                print("documentation-inputs-current (source-only; Unity evidence not verified)")
            return 3 if errors else 0
        evidence = load_evidence(project_root)
        documents = build_documents(project_root, evidence)
        validation_errors = validate_documents(project_root, evidence, documents)
        if validation_errors:
            for error in validation_errors:
                print(f"error: {error}", file=sys.stderr)
            return 2
        fingerprint = output_fingerprint(documents)
        if args.check:
            drift = check_documents(project_root, documents) + check_source_inputs(project_root)
            if drift:
                for error in drift:
                    print(f"error: {error}", file=sys.stderr)
                return 3
            print(
                "documentation-current "
                f"documents={len(documents)} apis={len(evidence.inventory.get('apis', []))} "
                f"fingerprint={fingerprint}"
            )
            return 0
        created, updated = write_documents(project_root, documents)
        (project_root / SOURCE_STAMP_PATH).write_text(
            json.dumps(source_input_stamp(project_root), indent=2) + "\n", encoding="utf-8")
        print(
            "documentation-written "
            f"documents={len(documents)} created={created} updated={updated} "
            f"apis={len(evidence.inventory.get('apis', []))} fingerprint={fingerprint}"
        )
        return 0
    except ExportError as error:
        print(f"error: {error}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
