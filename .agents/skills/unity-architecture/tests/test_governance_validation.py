from __future__ import annotations

import json
import sys
import tempfile
import unittest
from pathlib import Path


SKILL_ROOT = Path(__file__).resolve().parents[1]
PROJECT_ROOT = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(SKILL_ROOT / "scripts"))

from validate_governance import build_index, query_knowledge, validate  # noqa: E402


class GovernanceValidationTests(unittest.TestCase):
    def test_task_skills_are_discovered_with_distinct_metadata_and_resolvable_references(self) -> None:
        result = build_index(PROJECT_ROOT)
        skills = {item["name"]: item for item in result["items"] if item["kind"] == "skill"}
        expected = (
            "unity-project-context", "unity-review", "unity-design",
            "unity-create", "unity-change", "unity-verify",
            "project-knowledge-maintenance",
        )
        descriptions = []
        for name in expected:
            with self.subTest(skill=name):
                self.assertIn(name, skills)
                item = skills[name]
                self.assertEqual(f".agents/skills/{name}/SKILL.md", item["path"])
                self.assertTrue(item["description"])
                self.assertEqual(item["description"], item["trigger"])
                self.assertNotIn("content", item)
                descriptions.append(item["description"])
                for reference in item["references"]:
                    target = (PROJECT_ROOT / item["path"]).parent / reference
                    self.assertTrue(target.is_file(), f"{name}: {reference}")
        self.assertEqual(len(expected), len(set(descriptions)))

    def test_current_project_governance_has_no_errors(self) -> None:
        result = validate(PROJECT_ROOT)

        errors = [
            message
            for message in result["messages"]
            if message["severity"] == "error"
        ]
        self.assertEqual([], errors)

    def test_index_reports_metadata_without_embedding_file_content(self) -> None:
        result = build_index(PROJECT_ROOT)
        skill = next(
            item
            for item in result["items"]
            if item["path"] == ".agents/skills/unity-architecture/SKILL.md"
        )

        self.assertEqual("unity-architecture", skill["name"])
        self.assertEqual("skill", skill["kind"])
        self.assertEqual(skill["description"], skill["trigger"])
        self.assertGreater(skill["approxTokens"], 0)
        self.assertNotIn("content", skill)

        records = [item for item in result["items"] if item["kind"] == "knowledge"]
        self.assertTrue(records)
        for record in records:
            with self.subTest(path=record["path"]):
                self.assertEqual("complete", record["knowledge"]["metadataState"])
                self.assertNotIn("content", record)

    def test_index_keeps_legacy_knowledge_navigation_only(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = self._fixture(Path(directory))
            (root / ".agents/knowledge/legacy.md").write_text(
                "# Legacy Record\n\nHistorical observation without structured metadata.\n",
                encoding="utf-8",
            )

            result = build_index(root)

        legacy = next(item for item in result["items"] if item["kind"] == "knowledge")
        self.assertEqual("legacy", legacy["knowledge"]["metadataState"])
        self.assertEqual("navigation-only", legacy["knowledge"]["authority"])
        self.assertEqual("unknown", legacy["knowledge"]["freshnessState"])
        self.assertNotIn("content", legacy)

    def test_index_reads_complete_knowledge_metadata(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = self._fixture(Path(directory))
            self._write_knowledge(
                root,
                "save-commits.md",
                name="Crash-Safe Save Commits",
                topics="save, atomic commit",
            )

            result = build_index(root)

        record = next(item for item in result["items"] if item["kind"] == "knowledge")
        self.assertEqual("complete", record["knowledge"]["metadataState"])
        self.assertEqual(["save", "atomic commit"], record["knowledge"]["topics"])
        self.assertEqual("supporting-evidence", record["knowledge"]["authority"])

    def test_knowledge_query_is_relevant_bounded_and_metadata_only(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = self._fixture(Path(directory))
            self._write_knowledge(
                root,
                "save-commits.md",
                name="Crash-Safe Save Commits",
                topics="save, atomic commit",
            )
            self._write_knowledge(
                root,
                "audio-routing.md",
                name="Audio Routing",
                topics="audio, mixer",
            )

            result = query_knowledge(build_index(root), "save atomic commit", maximum=1)

        self.assertEqual(1, result["limits"]["returned"])
        self.assertEqual(".agents/knowledge/save-commits.md", result["items"][0]["path"])
        self.assertNotIn("content", result["items"][0])
        self.assertIn(
            "Current repository, configuration, generated, live, or device evidence "
            "outranks stored knowledge.",
            result["limitations"],
        )

    def test_knowledge_query_excludes_inactive_records_by_default(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = self._fixture(Path(directory))
            self._write_knowledge(
                root,
                "current-plan.md",
                name="Current Plan",
                topics="campaign plan",
            )
            self._write_knowledge(
                root,
                "old-plan.md",
                name="Old Plan",
                topics="campaign plan",
                knowledge_type="archived",
                claim_state="archived",
            )
            index = build_index(root)

            current = query_knowledge(index, "campaign plan")
            with_history = query_knowledge(
                index,
                "campaign plan",
                include_inactive=True,
            )

        self.assertEqual(1, current["limits"]["returned"])
        self.assertEqual(2, with_history["limits"]["returned"])

    def test_current_external_query_requires_refresh(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = self._fixture(Path(directory))
            self._write_knowledge(
                root,
                "vendor-sdk.md",
                name="Vendor SDK Research",
                topics="latest vendor sdk",
                scope="external vendor",
                freshness="date-bound",
            )

            result = query_knowledge(build_index(root), "latest vendor sdk")

        knowledge = result["items"][0]["knowledge"]
        self.assertEqual("requires-external-refresh", knowledge["freshnessState"])
        self.assertEqual("navigation-only", knowledge["authority"])

    def test_mixed_knowledge_requires_separate_hypotheses(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = self._fixture(Path(directory))
            self._write_knowledge(
                root,
                "incident.md",
                name="Reload Incident",
                topics="domain reload",
                claim_state="mixed",
                include_hypotheses=False,
            )

            result = validate(root)

        self.assertIn(
            "KNOWLEDGE_HYPOTHESIS_NOT_SEPARATED",
            {message["code"] for message in result["messages"]},
        )

    def test_verified_knowledge_cannot_hide_a_hypothesis_section(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = self._fixture(Path(directory))
            self._write_knowledge(
                root,
                "verified-with-hypothesis.md",
                name="Verified With Hypothesis",
                topics="claim state",
                include_hypotheses=True,
            )

            result = validate(root)

        self.assertIn(
            "KNOWLEDGE_CLAIM_STATE_MISMATCH",
            {message["code"] for message in result["messages"]},
        )

    def test_partial_knowledge_metadata_is_an_error(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = self._fixture(Path(directory))
            record = root / ".agents/knowledge/partial.md"
            record.write_text(
                "---\nknowledgeType: decision\ntopics: routing\n---\n\n# Partial\n",
                encoding="utf-8",
            )

            result = validate(root)

        self.assertIn(
            "INCOMPLETE_KNOWLEDGE_METADATA",
            {message["code"] for message in result["messages"]},
        )

    def test_index_prefers_declared_trigger_metadata(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = self._fixture(Path(directory))
            skill = root / ".agents/skills/unity-architecture/SKILL.md"
            skill.write_text(
                "---\n"
                "name: unity-architecture\n"
                "description: Route bounded Unity architecture work.\n"
                "trigger: Use only for repository architecture work.\n"
                "---\n\n"
                "# Unity Architecture\n",
                encoding="utf-8",
            )

            result = build_index(root)

        item = next(candidate for candidate in result["items"] if candidate["kind"] == "skill")
        self.assertEqual("Use only for repository architecture work.", item["trigger"])

    def test_index_uses_agent_scope_instead_of_operational_prose(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = self._fixture(Path(directory))
            nested = root / "Assets/Game"
            nested.mkdir(parents=True)
            (nested / "AGENTS.md").write_text(
                "# Game Rules\n\n"
                "These rules apply to project-owned Game content.\n\n"
                "## Workflow\n\n"
                "Use a device when runtime evidence is required.\n",
                encoding="utf-8",
            )

            result = build_index(root)

        root_rules = next(item for item in result["items"] if item["path"] == "AGENTS.md")
        game_rules = next(
            item for item in result["items"] if item["path"] == "Assets/Game/AGENTS.md"
        )
        self.assertEqual(
            "Applies to the entire repository; the nearest nested AGENTS.md owns local "
            "conventions.",
            root_rules["trigger"],
        )
        self.assertEqual(
            "These rules apply to project-owned Game content.",
            game_rules["trigger"],
        )

    def test_index_reads_only_a_dedicated_trigger_section(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = self._fixture(Path(directory))
            record = root / ".agents/knowledge/example.md"
            record.write_text(
                "# Example\n\n"
                "Use this operation when rendering a result.\n\n"
                "## When to use\n\n"
                "Read this record when validating example ownership.\n\n"
                "## Procedure\n\n"
                "Do work.\n",
                encoding="utf-8",
            )

            result = build_index(root)

        item = next(
            candidate
            for candidate in result["items"]
            if candidate["path"] == ".agents/knowledge/example.md"
        )
        self.assertEqual(
            "Read this record when validating example ownership.",
            item["trigger"],
        )

    def test_index_does_not_mine_arbitrary_trigger_like_prose(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = self._fixture(Path(directory))
            record = root / ".agents/knowledge/example.md"
            record.write_text(
                "# Example\n\n"
                "A verified project fact.\n\n"
                "## Procedure\n\n"
                "Use a device when runtime evidence is required.\n",
                encoding="utf-8",
            )

            result = build_index(root)

        item = next(
            candidate
            for candidate in result["items"]
            if candidate["path"] == ".agents/knowledge/example.md"
        )
        self.assertEqual(
            "Load only when explicitly referenced by governing instructions or the "
            "current task.",
            item["trigger"],
        )

    def test_broken_markdown_reference_is_an_error(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = self._fixture(Path(directory))
            (root / "AGENTS.md").write_text(
                "# Rules\n\n[Missing](missing.md)\n\n"
                "Keep dependency direction:\n\n"
                "`Core -> Systems -> Platforms.Unity -> GameFlow -> Genres -> Game`.\n",
                encoding="utf-8",
            )

            result = validate(root)

        self.assertIn(
            "MISSING_REFERENCE",
            {message["code"] for message in result["messages"]},
        )

    def test_dependency_direction_drift_is_an_error(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = self._fixture(Path(directory))

            result = validate(root)

        self.assertIn(
            "DEPENDENCY_DIRECTION_DRIFT",
            {message["code"] for message in result["messages"]},
        )

    def test_archived_agent_reference_requires_explicit_resume_boundary(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = self._fixture(Path(directory))
            (root / ".agents/knowledge/old-plan.md").write_text(
                "# Old Plan (Archived)\n",
                encoding="utf-8",
            )
            (root / "AGENTS.md").write_text(
                "# Rules\n\nRead [Old Plan](.agents/knowledge/old-plan.md).\n\n"
                "Keep dependency direction:\n\n"
                "`Core -> Systems -> Platforms.Unity -> GameFlow -> Genres -> Game`.\n",
                encoding="utf-8",
            )

            result = validate(root)

        self.assertIn(
            "ARCHIVED_REFERENCE_MARKED_CURRENT",
            {message["code"] for message in result["messages"]},
        )

    def test_missing_unity_observation_policy_is_an_error(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = self._fixture(Path(directory))
            (root / ".agents/agent-orchestration.json").write_text(
                json.dumps({"actions": {}}),
                encoding="utf-8",
            )

            result = validate(root)

        self.assertIn(
            "UNITY_OBSERVATION_APPROVAL_MISSING",
            {message["code"] for message in result["messages"]},
        )

    def test_invalid_structured_governance_file_is_an_error(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = self._fixture(Path(directory))
            (root / ".codex/config.toml").write_text(
                "invalid = [\n",
                encoding="utf-8",
            )

            result = validate(root)

        self.assertIn(
            "INVALID_STRUCTURED_FILE",
            {message["code"] for message in result["messages"]},
        )

    def _fixture(self, root: Path) -> Path:
        skill = root / ".agents/skills/unity-architecture"
        references = skill / "references"
        knowledge = root / ".agents/knowledge"
        codex = root / ".codex"
        references.mkdir(parents=True)
        knowledge.mkdir(parents=True)
        codex.mkdir(parents=True)
        (root / "AGENTS.md").write_text(
            "# Rules\n\nKeep dependency direction:\n\n"
            "`Core -> Systems -> Platforms.Unity -> GameFlow -> Genres -> Game`.\n",
            encoding="utf-8",
        )
        (skill / "SKILL.md").write_text(
            "---\nname: unity-architecture\n"
            "description: Route bounded Unity architecture work.\n---\n"
            "\n# Unity Architecture\n",
            encoding="utf-8",
        )
        (references / "unity-authoring-conventions.md").write_text(
            "# Unity Authoring Conventions\n\nKeep dependency direction:\n\n"
            "`Core -> Systems -> Platforms.Unity -> GameFlow -> Game`.\n",
            encoding="utf-8",
        )
        (root / ".agents/agent-orchestration.json").write_text(
            json.dumps(
                {
                    "actions": {
                        "unityObservation": {
                            "permission": "observe-unity",
                            "approvalKey": "unityObservation",
                            "requiresExactChanges": False,
                        }
                    }
                }
            ),
            encoding="utf-8",
        )
        (codex / "config.toml").write_text("model_verbosity = \"medium\"\n", encoding="utf-8")
        return root

    def _write_knowledge(
        self,
        root: Path,
        filename: str,
        *,
        name: str,
        topics: str,
        knowledge_type: str = "project-fact",
        scope: str = "project",
        claim_state: str = "verified",
        freshness: str = "source-bound",
        include_hypotheses: bool = False,
    ) -> None:
        hypotheses = "\n## Hypotheses\n\nNeeds validation.\n" if include_hypotheses else ""
        (root / ".agents/knowledge" / filename).write_text(
            "---\n"
            f"knowledgeType: {knowledge_type}\n"
            f"topics: {topics}\n"
            f"scope: {scope}\n"
            f"claimState: {claim_state}\n"
            "confidence: high\n"
            "verifiedAt: 2026-09-03\n"
            "evidence: fixture evidence\n"
            f"freshness: {freshness}\n"
            "invalidatedBy: changed fixture source\n"
            "---\n\n"
            f"# {name}\n\nVerified fixture record.\n"
            f"{hypotheses}",
            encoding="utf-8",
        )


if __name__ == "__main__":
    unittest.main()
