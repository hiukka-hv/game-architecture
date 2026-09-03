from __future__ import annotations

import sys
import unittest
from pathlib import Path


SKILL_ROOT = Path(__file__).resolve().parents[1]
PROJECT_ROOT = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(SKILL_ROOT / "scripts"))

from route_work_order import RoutingError, load_config, route_work_order  # noqa: E402


def work_order(**overrides):
    value = {
        "request": "Explain the current architecture boundary",
        "taskKind": "discussion",
        "risk": "low",
        "knowledge": {"state": "fresh", "scope": "project"},
        "requires": {},
        "requestedActions": {},
        "approvals": {},
        "knowledgeCandidate": False,
        "validationEvidence": False,
    }
    value.update(overrides)
    return value


class WorkOrderRoutingTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.config = load_config(PROJECT_ROOT / ".agents" / "agent-orchestration.json")

    def test_fast_route_keeps_codex_as_the_only_dispatcher(self):
        result = route_work_order(work_order(), self.config)

        self.assertEqual("fast", result["route"]["id"])
        self.assertEqual("Codex", result["controller"]["logicOwner"])
        self.assertTrue(result["controller"]["exclusiveDispatcher"])
        self.assertFalse(result["controller"]["specialistsMayDispatch"])
        self.assertEqual(
            "sha256-canonical-exact-changes",
            result["controller"]["approvalBinding"],
        )
        self.assertEqual(
            ["task-analyst", "result-integrator"],
            [item["id"] for item in result["specialists"]],
        )
        self.assertEqual(["project-knowledge"], [item["id"] for item in result["capabilities"]])
        self.assertFalse(result["approval"]["mutationAuthorized"])

    def test_code_change_uses_standard_route_without_unneeded_web_or_mcp(self):
        result = route_work_order(
            work_order(
                request="Add a focused runtime service",
                taskKind="implementation",
                risk="medium",
                requires={
                    "architecture": True,
                    "authoringRules": True,
                    "code": True,
                    "formatting": True,
                },
                requestedActions={"localMutation": True},
            ),
            self.config,
        )

        self.assertEqual("standard", result["route"]["id"])
        capability_ids = [item["id"] for item in result["capabilities"]]
        self.assertIn("focused-source", capability_ids)
        self.assertIn("architecture-manifest", capability_ids)
        self.assertIn("code-engineering-gate", capability_ids)
        self.assertIn("formatter-linter", capability_ids)
        self.assertIn("local-compiler", capability_ids)
        self.assertNotIn("official-web", capability_ids)
        self.assertNotIn("unity-mcp", capability_ids)
        self.assertIn(
            "code-engineering-change-shape-check",
            result["validation"],
        )
        self.assertEqual(
            ["exactChangeList", "localMutation"],
            result["approval"]["requiredApprovals"],
        )
        self.assertFalse(result["approval"]["mutationAuthorized"])

    def test_documentation_change_does_not_use_code_engineering_gate(self):
        result = route_work_order(
            work_order(
                request="Update one project guide",
                taskKind="documentation",
                requires={"formatting": True},
                requestedActions={"localMutation": True},
            ),
            self.config,
        )

        capability_ids = [item["id"] for item in result["capabilities"]]
        self.assertNotIn("code-engineering-gate", capability_ids)
        self.assertNotIn(
            "code-engineering-change-shape-check",
            result["validation"],
        )

    def test_exact_local_approval_authorizes_only_the_requested_mutation(self):
        order = work_order(
            request="Update one approved documentation file",
            taskKind="documentation",
            requestedActions={"localMutation": True},
            exactChanges=[
                {
                    "target": "localMutation",
                    "action": "edit",
                    "resource": "AGENTS.md",
                }
            ],
        )
        draft = route_work_order(order, self.config)
        order["approvals"] = {
            "exactChangeListFingerprint": draft["workOrder"]["exactChangeFingerprint"],
            "localMutation": True,
        }
        result = route_work_order(order, self.config)

        self.assertTrue(result["approval"]["mutationAuthorized"])
        self.assertIn("mutate-local", result["approval"]["allowedPermissions"])
        self.assertNotIn("mutate-unity", result["approval"]["allowedPermissions"])
        self.assertEqual([], result["approval"]["requiredApprovals"])

    def test_live_unity_mutation_forces_deep_route_and_explicit_permission(self):
        order = work_order(
            request="Inspect and then apply an approved scene operation",
            taskKind="implementation",
            requires={"liveUnity": True},
            requestedActions={"unityMutation": True},
            exactChanges=[
                {
                    "target": "unityMutation",
                    "action": "edit",
                    "resource": "Assets/Scenes/Menu.unity",
                }
            ],
        )
        draft = route_work_order(order, self.config)
        order["approvals"] = {
            "exactChangeListFingerprint": draft["workOrder"]["exactChangeFingerprint"],
            "unityObservation": True,
            "unityMutation": True,
        }
        result = route_work_order(order, self.config)

        self.assertEqual("deep", result["route"]["id"])
        self.assertIn("unity-mcp", [item["id"] for item in result["capabilities"]])
        self.assertTrue(result["approval"]["mutationAuthorized"])
        self.assertIn("observe-unity", result["approval"]["allowedPermissions"])
        self.assertIn("mutate-unity", result["approval"]["allowedPermissions"])

    def test_live_unity_observation_requires_explicit_authorization(self):
        order = work_order(
            request="Inspect the current Unity console",
            taskKind="diagnosis",
            requires={"liveUnity": True},
        )

        blocked = route_work_order(order, self.config)
        order["approvals"] = {"unityObservation": True}
        approved = route_work_order(order, self.config)

        self.assertIn("unityObservation", blocked["approval"]["requiredApprovals"])
        capability = next(
            item for item in blocked["capabilities"] if item["id"] == "unity-mcp"
        )
        self.assertEqual("approval-required", capability["status"])
        self.assertNotIn("observe-unity", blocked["approval"]["allowedPermissions"])
        self.assertFalse(blocked["approval"]["unityObservationAuthorized"])
        self.assertEqual([], approved["approval"]["requiredApprovals"])
        self.assertIn("observe-unity", approved["approval"]["allowedPermissions"])
        self.assertTrue(approved["approval"]["unityObservationAuthorized"])
        self.assertFalse(approved["approval"]["mutationAuthorized"])

    def test_explicit_unity_observation_action_enables_live_requirement(self):
        result = route_work_order(
            work_order(
                request="Inspect the live Unity console",
                requestedActions={"unityObservation": True},
                approvals={"unityObservation": True},
            ),
            self.config,
        )

        self.assertTrue(result["workOrder"]["requires"]["liveUnity"])
        self.assertEqual("deep", result["route"]["id"])
        self.assertIn("observe-unity", result["approval"]["allowedPermissions"])

    def test_changed_exact_list_invalidates_prior_approval(self):
        order = work_order(
            request="Edit one approved project file",
            taskKind="documentation",
            requestedActions={"localMutation": True},
            exactChanges=[
                {
                    "target": "localMutation",
                    "action": "edit",
                    "resource": "AGENTS.md",
                }
            ],
        )
        draft = route_work_order(order, self.config)
        order["approvals"] = {
            "exactChangeListFingerprint": draft["workOrder"]["exactChangeFingerprint"],
            "localMutation": True,
        }
        order["exactChanges"][0]["resource"] = ".agents/agent-orchestration.json"

        result = route_work_order(order, self.config)

        self.assertFalse(result["approval"]["mutationAuthorized"])
        self.assertIn(
            "exactChangeListFingerprint",
            result["approval"]["requiredApprovals"],
        )

    def test_exact_change_rejects_wildcard_and_parent_traversal(self):
        for resource in ("Assets/*", "../AGENTS.md"):
            with self.subTest(resource=resource), self.assertRaises(RoutingError):
                route_work_order(
                    work_order(
                        requestedActions={"localMutation": True},
                        exactChanges=[
                            {
                                "target": "localMutation",
                                "action": "edit",
                                "resource": resource,
                            }
                        ],
                    ),
                    self.config,
                )

    def test_work_order_preserves_scope_and_validation_contract(self):
        result = route_work_order(
            work_order(
                invariants=["Codex remains the exclusive dispatcher"],
                excludedAreas=["Unity UI"],
                validationObligations=["Run focused routing tests"],
            ),
            self.config,
        )

        self.assertEqual(
            ["Codex remains the exclusive dispatcher"],
            result["workOrder"]["invariants"],
        )
        self.assertEqual(["Unity UI"], result["workOrder"]["excludedAreas"])
        self.assertEqual(
            ["Run focused routing tests"],
            result["workOrder"]["validationObligations"],
        )

    def test_web_is_selected_for_stale_external_knowledge_not_missing_project_fact(self):
        external = route_work_order(
            work_order(
                knowledge={"state": "stale", "scope": "unity-api"},
            ),
            self.config,
        )
        project = route_work_order(
            work_order(
                knowledge={"state": "missing", "scope": "project"},
            ),
            self.config,
        )

        self.assertIn("official-web", [item["id"] for item in external["capabilities"]])
        self.assertIn("observe-external", external["approval"]["allowedPermissions"])
        self.assertNotIn("official-web", [item["id"] for item in project["capabilities"]])
        self.assertIn("knowledge-researcher", [item["id"] for item in project["specialists"]])

    def test_external_advisor_is_bounded_and_never_authorizes_mutation(self):
        blocked = route_work_order(
            work_order(
                request="Get an independent planning opinion",
                requires={"externalPlanningOpinion": True},
            ),
            self.config,
        )
        approved = route_work_order(
            work_order(
                request="Get an approved independent planning opinion",
                requires={"externalPlanningOpinion": True},
                approvals={"externalAdvisory": True},
            ),
            self.config,
        )

        self.assertEqual("deep", blocked["route"]["id"])
        self.assertIn("externalAdvisory", blocked["approval"]["requiredApprovals"])
        advisory = next(item for item in blocked["capabilities"] if item["id"] == "chatgpt-advisory")
        self.assertEqual("approval-required", advisory["status"])
        self.assertTrue(approved["approval"]["externalAdvisoryAuthorized"])
        self.assertFalse(approved["approval"]["mutationAuthorized"])

    def test_learning_waits_for_validation_evidence(self):
        blocked = route_work_order(
            work_order(knowledgeCandidate=True),
            self.config,
        )
        ready = route_work_order(
            work_order(knowledgeCandidate=True, validationEvidence=True),
            self.config,
        )

        blocked_stage = next(item for item in blocked["stages"] if item["stage"] == "learn")
        ready_stage = next(item for item in ready["stages"] if item["stage"] == "learn")
        self.assertEqual("blocked-validation", blocked_stage["status"])
        self.assertEqual("ready", ready_stage["status"])
        self.assertIn("knowledge-curator", [item["id"] for item in ready["specialists"]])

    def test_unknown_normalized_signal_fails_closed(self):
        with self.assertRaises(RoutingError):
            route_work_order(
                work_order(requires={"inventedCapability": True}),
                self.config,
            )


if __name__ == "__main__":
    unittest.main()
