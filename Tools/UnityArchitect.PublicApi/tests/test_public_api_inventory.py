import json
import shutil
import subprocess
import tempfile
import unittest
from datetime import datetime, timedelta, timezone
from pathlib import Path


TOOL_ROOT = Path(__file__).resolve().parents[1]
TOOL_PROJECT = TOOL_ROOT / "UnityArchitect.PublicApi.csproj"
TOOL_DLL = TOOL_ROOT / "bin" / "Debug" / "net9.0" / "UnityArchitect.PublicApi.dll"


class PublicApiInventoryTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        subprocess.run(
            ["dotnet", "build", str(TOOL_PROJECT), "--nologo"],
            check=True,
            capture_output=True,
            text=True,
        )

    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.root = Path(self.temporary.name)
        self.runtime = (
            self.root
            / "Assets"
            / "UnityArchitect"
            / "Modules"
            / "Fixture"
            / "Runtime"
        )
        self.runtime.mkdir(parents=True)
        self.tests = (
            self.root
            / "Assets"
            / "UnityArchitect"
            / "Modules"
            / "Fixture"
            / "Tests"
            / "Editor"
        )
        self.tests.mkdir(parents=True)
        self.consumer = self.root / "Assets" / "Game" / "Runtime"
        self.consumer.mkdir(parents=True)
        (self.root / "ProjectSettings").mkdir()
        (self.root / "Library" / "ScriptAssemblies").mkdir(parents=True)
        (self.root / "Library" / "UnityArchitect" / "Architecture").mkdir(
            parents=True
        )
        self.source = self.runtime / "FixtureApi.cs"
        self.source.write_text(self._fixture_source(), encoding="utf-8")
        (self.runtime / "Fixture.asmdef").write_text(
            json.dumps(
                {
                    "name": "Fixture",
                    "defineConstraints": ["FIXTURE_OPTIONAL"],
                    "optionalUnityReferences": [],
                }
            ),
            encoding="utf-8",
        )
        self.test_source = self.tests / "FixtureApiEvidenceTests.cs"
        self.test_source.write_text(self._test_source(), encoding="utf-8")
        (self.tests / "Fixture.Tests.asmdef").write_text(
            json.dumps(
                {
                    "name": "Fixture.Tests",
                    "references": ["Fixture"],
                    "optionalUnityReferences": ["TestAssemblies"],
                    "defineConstraints": [],
                }
            ),
            encoding="utf-8",
        )
        self.consumer_source = self.consumer / "FixtureConsumer.cs"
        self.consumer_source.write_text(self._consumer_source(), encoding="utf-8")
        (self.consumer / "Fixture.Consumer.asmdef").write_text(
            json.dumps(
                {
                    "name": "Fixture.Consumer",
                    "references": ["Fixture"],
                    "optionalUnityReferences": [],
                    "defineConstraints": [],
                }
            ),
            encoding="utf-8",
        )
        self.scope = self.root / "scope.json"
        self.scope.write_text(
            json.dumps(
                {
                    "schemaVersion": 1,
                    "expectedPrimaryModuleCount": 1,
                    "expectedAssemblyCount": 2,
                    "includeRoots": [
                        "Assets/UnityArchitect/Modules",
                        "Assets/Game",
                    ],
                    "excludedPathSegments": ["Tests"],
                    "primaryModules": ["Fixture"],
                    "moduleCampaigns": {"Fixture": 1},
                    "ownershipOverrides": {
                        "Assets/Game": {
                            "kind": "application-shell",
                            "primaryOwner": "ApplicationShell",
                            "owners": ["ApplicationShell"],
                            "campaign": 6,
                        }
                    },
                }
            ),
            encoding="utf-8",
        )
        self.output = self.root / "inventory.json"
        self.evidence_output = self.root / "evidence.json"
        self._write_manifest()
        self._compile_fixture()

    def tearDown(self):
        self.temporary.cleanup()

    def test_default_output_paths_support_generate_check_and_query(self):
        command = [
            "dotnet", str(TOOL_DLL), "--project-root", str(self.root),
            "--scope", str(self.scope),
        ]
        generated = subprocess.run(command, capture_output=True, text=True)
        self.assertEqual(0, generated.returncode, generated.stderr)
        output_dir = self.root / "Build" / "UnityArchitect" / "PublicApi"
        inventory = output_dir / "inventory.json"
        evidence = output_dir / "evidence-candidates.json"
        self.assertTrue(inventory.is_file())
        self.assertTrue(evidence.is_file())
        self.assertFalse((self.root / ".agents").exists())

        checked = subprocess.run(command + ["--check"], capture_output=True, text=True)
        self.assertEqual(0, checked.returncode, checked.stderr)
        queried = subprocess.run(command + ["--query", "--owner", "Fixture"],
                                 capture_output=True, text=True)
        self.assertEqual(0, queried.returncode, queried.stderr)
        self.assertGreater(json.loads(queried.stdout)["summary"]["matched"], 0)

    def test_compiled_inventory_covers_public_and_protected_contract(self):
        result = self._run()

        self.assertEqual(0, result.returncode, result.stderr)
        snapshot = self._read_snapshot()
        self.assertEqual(2, snapshot["summary"]["compiledAssemblies"])
        self.assertEqual(0, snapshot["summary"]["sourceFallbackAssemblies"])
        signatures = [entry["signature"] for entry in snapshot["apis"]]
        kinds = [entry["kind"] for entry in snapshot["apis"]]
        self.assertTrue(any("Run(System.Int32 value)" in item for item in signatures))
        self.assertTrue(any("Run(System.String value)" in item for item in signatures))
        self.assertTrue(any("Convert<U>" in item for item in signatures))
        self.assertTrue(any("Name" in item and "get;" in item for item in signatures))
        self.assertTrue(any("Changed" in item and "event" in item for item in signatures))
        self.assertIn("enum-value", kinds)
        self.assertFalse(any("Hidden" in item for item in signatures))
        self.assertFalse(any("InternalOnly" in item for item in signatures))
        self.assertTrue(all(len(entry["id"]) == 64 for entry in snapshot["apis"]))

    def test_evidence_map_matches_exact_members_without_claiming_verification(self):
        result = self._run()

        self.assertEqual(0, result.returncode, result.stderr)
        evidence = self._read_evidence()
        inventory = self._read_snapshot()
        self.assertEqual(len(inventory["apis"]), len(evidence["apis"]))
        self.assertEqual(
            len(evidence["apis"]),
            len({entry["id"] for entry in evidence["apis"]}),
        )
        int_overload = self._find_evidence("Run(System.Int32 value)")
        string_overload = self._find_evidence("Run(System.String value)")
        name_property = self._find_evidence("Name {")
        changed_event = self._find_evidence("Changed { public add;")
        runtime_field = self._find_evidence("RuntimeAnswer")
        enum_value = self._find_evidence("Running = 2")
        protected_generic = self._find_evidence("Convert<U>")

        self.assertEqual(
            ["Fixture.Tests"],
            [item["assembly"] for item in int_overload["references"]],
        )
        self.assertEqual(
            ["Fixture.Consumer"],
            [item["assembly"] for item in string_overload["references"]],
        )
        self.assertEqual("fresh-reference-candidate", name_property["readiness"])
        self.assertEqual("fresh-reference-candidate", changed_event["readiness"])
        self.assertEqual("fresh-reference-candidate", runtime_field["readiness"])
        self.assertEqual("passive-owning-contract-review", enum_value["readiness"])
        self.assertEqual("fresh-reference-candidate", protected_generic["readiness"])
        self.assertEqual(
            ["Fixture.Tests"],
            [item["assembly"] for item in protected_generic["references"]],
        )
        self.assertEqual(0, evidence["summary"]["semanticDecisions"])
        self.assertEqual(0, evidence["summary"]["verifiedDecisions"])
        self.assertTrue(
            all(entry["semanticDecision"] == "unreviewed" for entry in evidence["apis"])
        )

    def test_evidence_map_reports_missing_and_stale_evidence_assemblies(self):
        initial = self._run()
        self.assertEqual(0, initial.returncode, initial.stderr)

        self.test_source.write_text(
            self._test_source() + "\n// Evidence source changed.\n",
            encoding="utf-8",
        )
        stale = self._run("--check")
        self.assertEqual(3, stale.returncode, stale.stderr)
        self.assertIn("evidence-map-stale", stale.stdout)

        (self.root / "Library" / "ScriptAssemblies" / "Fixture.Tests.dll").unlink()
        missing = self._run()
        self.assertEqual(0, missing.returncode, missing.stderr)
        evidence = self._read_evidence()
        test_assembly = next(
            item
            for item in evidence["evidenceAssemblies"]
            if item["name"] == "Fixture.Tests"
        )
        self.assertEqual("missing", test_assembly["freshness"])

    def test_fingerprint_is_deterministic_and_check_accepts_current_snapshot(self):
        first = self._run()
        first_snapshot = self._read_snapshot()
        second = self._run()
        second_snapshot = self._read_snapshot()
        check = self._run("--check")

        self.assertEqual(0, first.returncode, first.stderr)
        self.assertEqual(0, second.returncode, second.stderr)
        self.assertEqual(0, check.returncode, check.stderr)
        self.assertEqual(
            first_snapshot["apiSurfaceFingerprint"],
            second_snapshot["apiSurfaceFingerprint"],
        )
        self.assertEqual(
            first_snapshot["sourceFingerprint"],
            second_snapshot["sourceFingerprint"],
        )
        self.assertIn("snapshot-current", check.stdout)

    def test_missing_optional_assembly_uses_source_fallback(self):
        (self.root / "Library" / "ScriptAssemblies" / "Fixture.dll").unlink()

        result = self._run()

        self.assertEqual(0, result.returncode, result.stderr)
        snapshot = self._read_snapshot()
        self.assertEqual(1, snapshot["summary"]["compiledAssemblies"])
        self.assertEqual(1, snapshot["summary"]["sourceFallbackAssemblies"])
        assembly = snapshot["assemblies"][0]
        self.assertEqual("source-fallback", assembly["sourceMode"])
        self.assertEqual("optional-assembly-not-compiled", assembly["fallbackReason"])
        self.assertTrue(
            all(entry["sourceMode"] == "source-fallback" for entry in snapshot["apis"])
        )
        evidence = self._read_evidence()
        fixture_entries = [
            item for item in evidence["apis"] if item["assembly"] == "Fixture"
        ]
        self.assertTrue(
            all(item["readiness"] == "provider-pending" for item in fixture_entries)
        )

    def test_check_rejects_source_drift_even_when_api_surface_is_unchanged(self):
        initial = self._run()
        self.assertEqual(0, initial.returncode, initial.stderr)
        self.source.write_text(
            self._fixture_source() + "\n// Source identity changed.\n",
            encoding="utf-8",
        )
        self._write_manifest()

        result = self._run("--check")

        self.assertEqual(3, result.returncode, result.stderr)
        self.assertIn("snapshot-stale", result.stdout)

    def test_query_by_id_joins_snapshots_without_writing_them(self):
        generated = self._run()
        self.assertEqual(0, generated.returncode, generated.stderr)
        inventory_before = self.output.read_bytes()
        evidence_before = self.evidence_output.read_bytes()
        api = self._read_snapshot()["apis"][0]

        result = self._run("--query", "--id", api["id"])

        self.assertEqual(0, result.returncode, result.stderr)
        response = json.loads(result.stdout)
        self.assertEqual(1, response["summary"]["matched"])
        self.assertEqual(api["id"], response["apis"][0]["id"])
        self.assertIsNotNone(response["apis"][0]["evidence"])
        self.assertEqual(
            self._read_snapshot()["apiSurfaceFingerprint"],
            response["snapshot"]["apiSurfaceFingerprint"],
        )
        self.assertEqual(inventory_before, self.output.read_bytes())
        self.assertEqual(evidence_before, self.evidence_output.read_bytes())

    def test_query_combines_filters_and_bounds_results(self):
        generated = self._run()
        self.assertEqual(0, generated.returncode, generated.stderr)

        result = self._run(
            "--query",
            "--owner",
            "fixture",
            "--assembly",
            "fixture",
            "--type",
            "sample",
            "--member",
            "run",
            "--readiness",
            "fresh-reference-candidate",
            "--limit",
            "1",
        )

        self.assertEqual(0, result.returncode, result.stderr)
        response = json.loads(result.stdout)
        self.assertGreater(response["summary"]["matched"], 1)
        self.assertEqual(1, response["summary"]["returned"])
        self.assertTrue(response["summary"]["truncated"])
        self.assertEqual("Fixture", response["apis"][0]["primaryOwner"])

    def test_query_rejects_missing_selectors_and_invalid_limits(self):
        self.assertEqual(2, self._run("--query").returncode)
        self.assertEqual(
            2,
            self._run("--query", "--owner", "Fixture", "--limit", "0").returncode,
        )
        self.assertEqual(2, self._run("--owner", "Fixture").returncode)

    def test_query_rejects_snapshot_fingerprint_mismatch(self):
        generated = self._run()
        self.assertEqual(0, generated.returncode, generated.stderr)
        evidence = self._read_evidence()
        evidence["inventoryApiSurfaceFingerprint"] = "0" * 64
        self.evidence_output.write_text(json.dumps(evidence), encoding="utf-8")

        result = self._run("--query", "--owner", "Fixture")

        self.assertEqual(2, result.returncode)
        self.assertIn("fingerprints do not match", result.stderr)

    def _compile_fixture(self):
        project = self.root / "Fixture.csproj"
        project.write_text(
            """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
    <AssemblyName>Fixture</AssemblyName>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="Assets/UnityArchitect/Modules/Fixture/Runtime/FixtureApi.cs" />
  </ItemGroup>
</Project>
""",
            encoding="utf-8",
        )
        result = subprocess.run(
            ["dotnet", "build", str(project), "--nologo"],
            capture_output=True,
            text=True,
        )
        if result.returncode != 0:
            self.fail(result.stdout + result.stderr)
        shutil.copy2(
            self.root / "bin" / "Debug" / "net9.0" / "Fixture.dll",
            self.root / "Library" / "ScriptAssemblies" / "Fixture.dll",
        )
        self._compile_evidence_assembly(
            "Fixture.Tests",
            self.test_source,
            self.root / "Library" / "ScriptAssemblies" / "Fixture.Tests.dll",
        )
        self._compile_evidence_assembly(
            "Fixture.Consumer",
            self.consumer_source,
            self.root / "Library" / "ScriptAssemblies" / "Fixture.Consumer.dll",
        )

    def _compile_evidence_assembly(self, assembly_name, source, destination):
        project = self.root / f"{assembly_name}.csproj"
        fixture_dll = self.root / "bin" / "Debug" / "net9.0" / "Fixture.dll"
        project.write_text(
            f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
    <AssemblyName>{assembly_name}</AssemblyName>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="{source.as_posix()}" />
    <Reference Include="Fixture">
      <HintPath>{fixture_dll.as_posix()}</HintPath>
    </Reference>
  </ItemGroup>
</Project>
""",
            encoding="utf-8",
        )
        result = subprocess.run(
            ["dotnet", "build", str(project), "--nologo"],
            capture_output=True,
            text=True,
        )
        if result.returncode != 0:
            self.fail(result.stdout + result.stderr)
        shutil.copy2(
            self.root / "bin" / "Debug" / "net9.0" / f"{assembly_name}.dll",
            destination,
        )

    def _write_manifest(self):
        generated_at = datetime.now(timezone.utc) + timedelta(minutes=1)
        manifest = {
            "schemaVersion": 4,
            "generatedAtUtc": generated_at.isoformat().replace("+00:00", "Z"),
            "projectFingerprint": "f" * 64,
            "typeIndex": [],
        }
        path = (
            self.root
            / "Library"
            / "UnityArchitect"
            / "Architecture"
            / "manifest.json"
        )
        path.write_text(json.dumps(manifest), encoding="utf-8")

    def _run(self, *extra):
        command = [
            "dotnet",
            str(TOOL_DLL),
            "--project-root",
            str(self.root),
            "--scope",
            str(self.scope),
            "--output",
            str(self.output),
            "--evidence-output",
            str(self.evidence_output),
            *extra,
        ]
        return subprocess.run(command, capture_output=True, text=True)

    def _read_snapshot(self):
        return json.loads(self.output.read_text(encoding="utf-8"))

    def _read_evidence(self):
        return json.loads(self.evidence_output.read_text(encoding="utf-8"))

    def _find_evidence(self, signature_fragment):
        return next(
            item
            for item in self._read_evidence()["apis"]
            if signature_fragment in item["signature"]
        )

    @staticmethod
    def _fixture_source():
        return """using System;

namespace Fixture.Api;

public class Sample<T>
    where T : class, new()
{
    public const int Answer = 42;

    public static readonly int RuntimeAnswer = 42;

    public event Action? Changed;

    public string Name { get; protected set; } = string.Empty;

    public void Run(int value)
    {
        Changed?.Invoke();
    }

    public void Run(string value)
    {
        Changed?.Invoke();
    }

    protected virtual T Convert<U>(ref U value)
    {
        return new T();
    }

    private void Hidden()
    {
    }
}

public enum State
{
    Idle,
    Running = 2,
}

internal sealed class InternalOnly
{
    public void NotAnApi()
    {
    }
}
"""

    @staticmethod
    def _test_source():
        return """using Fixture.Api;

namespace Fixture.Tests;

internal static class FixtureApiEvidenceTests
{
    public static string Exercise()
    {
        Sample<object> sample = new();
        sample.Changed += OnChanged;
        sample.Run(1);
        DerivedSample derived = new();
        derived.ExerciseConvert();
        return sample.Name + Sample<object>.RuntimeAnswer;
    }

    public static State ReadState()
    {
        return State.Running;
    }

    private static void OnChanged()
    {
    }
}

internal sealed class DerivedSample : Sample<object>
{
    public object ExerciseConvert()
    {
        int value = 1;
        return Convert<int>(ref value);
    }
}
"""

    @staticmethod
    def _consumer_source():
        return """using Fixture.Api;

namespace Fixture.Consumer;

internal static class FixtureConsumer
{
    public static void Run(Sample<object> sample)
    {
        sample.Run("consumer");
    }
}
"""


if __name__ == "__main__":
    unittest.main()
