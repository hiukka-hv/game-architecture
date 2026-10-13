"""Exercise a test-only package version upgrade and retain byte-identical Game content."""

import argparse
import json
import shutil
import tempfile
from pathlib import Path

import export_local_packages as exporter
import scaffold_module
import update_foundation_packages as updater


def verify(consumer: Path) -> dict:
    consumer = consumer.resolve()
    probe = consumer / "Packages/com.unityarchitect.distribution-probe"
    installed = exporter.read_json(probe / "package.json")
    if installed["version"] != "0.1.0-beta.1":
        raise ValueError("This bounded proof requires the original beta.1 test probe.")
    before = updater.file_hashes(consumer, "Assets/Game")
    with tempfile.TemporaryDirectory(prefix="ua-upgrade-proof-") as directory:
        source = Path(directory).resolve()
        scaffold_module.create(source, scaffold_module.build_plan("DistributionProbe"))
        config = source / "Tools/UnityArchitect.Packaging/packages/distribution-probe.json"
        definition = exporter.read_json(config)
        definition["version"] = "0.1.0-beta.2"
        config.write_text(json.dumps(definition, indent=2) + "\n", encoding="utf-8")
        target = source / "Assets/UnityArchitect/Modules/DistributionProbe/Runtime/Domain"
        for name in ("CheckpointCounter.cs", "CheckpointCounter.cs.meta"):
            shutil.copy2(probe / "Runtime/Domain" / name, target / name)
        # A new optional method must not require changing existing consumers.
        counter = target / "CheckpointCounter.cs"
        code = counter.read_text(encoding="utf-8")
        code = code.replace("        public void Add(int amount)",
                            "        public void Reset()\n        {\n            Value = 0;\n        }\n\n"
                            "        public void Add(int amount)")
        counter.write_text(code, encoding="utf-8", newline="\n")
        result = updater.update(source, consumer, ["distribution-probe"], True)
    if before != updater.file_hashes(consumer, "Assets/Game"):
        raise ValueError("Consumer-owned Game content changed during upgrade.")
    return {"status": "upgraded-game-preserved", "gameFiles": len(before),
            "backup": result["backup"], "next": "Run the same Unity consumer tests after import."}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("consumer", type=Path)
    args = parser.parse_args()
    try:
        print(json.dumps(verify(args.consumer), indent=2))
    except (ValueError, OSError, exporter.ExportError) as error:
        print(json.dumps({"status": "failed", "error": str(error)}))
        raise SystemExit(1)
