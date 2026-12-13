"""Local package registry (Verdaccio) for Unity Architect packages.

The registry runs on this machine only (127.0.0.1). Its data, configuration and publish token live outside the
repository, in ~/.unityarchitect-registry. Not %LOCALAPPDATA%: Microsoft Store Python redirects its writes there into a
private folder that Verdaccio cannot read.

    python -B Tools/UnityArchitect.Packaging/registry.py start            # runs in the foreground
    python -B Tools/UnityArchitect.Packaging/registry.py login            # once: creates the local publish account
    python -B Tools/UnityArchitect.Packaging/registry.py publish core     # exported package -> registry
    python -B Tools/UnityArchitect.Packaging/registry.py publish --all
    python -B Tools/UnityArchitect.Packaging/registry.py status

publish uses the package's last export in Build/UnityArchitectPackages; export it first. A version already in the
registry is skipped, never overwritten: bump the version to publish a change.
"""

from __future__ import annotations

import argparse
import json
import secrets
import shutil
import subprocess
import sys
import urllib.error
import urllib.request
from pathlib import Path

REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
PACKAGES_DIRECTORY = REPOSITORY_ROOT / "Tools/UnityArchitect.Packaging/packages"
HOST = "127.0.0.1"
PORT = 4873
URL = f"http://{HOST}:{PORT}"
USER = "unityarchitect"
SCOPE = "com.unityarchitect"

CONFIG = f"""storage: ./storage
auth:
  htpasswd:
    file: ./htpasswd
    max_users: 1
packages:
  '{SCOPE}.*':
    access: $all
    publish: $authenticated
    unpublish: $authenticated
  '**':
    access: $all
    publish: $authenticated
listen: {HOST}:{PORT}
max_body_size: 512mb
log: {{ type: stdout, format: pretty, level: warn }}
"""


class RegistryError(RuntimeError):
    pass


def data_directory() -> Path:
    return Path.home() / ".unityarchitect-registry"


def npmrc_path() -> Path:
    return data_directory() / "publish.npmrc"


def tool(name: str) -> str:
    found = shutil.which(name) or shutil.which(name + ".cmd")
    if not found:
        raise RegistryError(f"'{name}' is not installed. Install Node.js, then: npm install -g verdaccio@6")
    return found


def write_config() -> Path:
    directory = data_directory()
    (directory / "storage").mkdir(parents=True, exist_ok=True)
    config = directory / "config.yaml"
    config.write_text(CONFIG, encoding="utf-8")
    return config


def is_running() -> bool:
    try:
        with urllib.request.urlopen(f"{URL}/-/ping", timeout=2) as response:
            return response.status == 200
    except (urllib.error.URLError, OSError):
        return False


def require_running() -> None:
    if not is_running():
        raise RegistryError(f"The registry is not running at {URL}. Start it with: registry.py start")


def start() -> int:
    if is_running():
        print(f"Already running at {URL}")
        return 0
    config = write_config()
    print(f"Registry at {URL}, data in {config.parent}")
    return subprocess.call([tool("verdaccio"), "--config", str(config)])


def login() -> int:
    require_running()
    password_file = data_directory() / "publish.password"
    password = password_file.read_text(encoding="utf-8").strip() if password_file.exists() else secrets.token_urlsafe(24)
    body = json.dumps({"name": USER, "password": password}).encode("utf-8")
    request = urllib.request.Request(
        f"{URL}/-/user/org.couchdb.user:{USER}", data=body, method="PUT",
        headers={"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(request, timeout=10) as response:
            token = json.loads(response.read().decode("utf-8"))["token"]
    except urllib.error.HTTPError as error:
        raise RegistryError(f"Login failed ({error.code}): {error.read().decode('utf-8', 'replace')}") from error
    password_file.write_text(password, encoding="utf-8")
    npmrc_path().write_text(f"//{HOST}:{PORT}/:_authToken={token}\n", encoding="utf-8")
    print(f"Logged in as {USER}; token in {npmrc_path()}")
    return 0


def published_versions(name: str) -> set[str]:
    try:
        with urllib.request.urlopen(f"{URL}/{name}", timeout=10) as response:
            return set(json.loads(response.read().decode("utf-8")).get("versions", {}))
    except urllib.error.HTTPError as error:
        if error.code == 404:
            return set()
        raise


def definitions() -> dict[str, dict]:
    return {path.stem: json.loads(path.read_text(encoding="utf-8")) for path in sorted(PACKAGES_DIRECTORY.glob("*.json"))}


def unresolvable_pins(definition: dict, catalog: dict[str, dict]) -> list[str]:
    """Internal pins that are neither published nor the catalog's current version, so UPM could not resolve them."""
    current = {entry["name"]: entry["version"] for entry in catalog.values()}
    return [f"{dependency}@{pin}" for dependency, pin in definition.get("dependencies", {}).items()
            if dependency in current and pin != current[dependency] and pin not in published_versions(dependency)]


def publish(keys: list[str]) -> int:
    require_running()
    if not npmrc_path().exists():
        raise RegistryError("No publish account yet. Run: registry.py login")
    catalog = definitions()
    unknown = [key for key in keys if key not in catalog]
    if unknown:
        raise RegistryError(f"Unknown package definitions: {', '.join(unknown)}")
    failures = 0
    for key in keys:
        definition = catalog[key]
        name, version = definition["name"], definition["version"]
        output = REPOSITORY_ROOT / definition["outputDirectory"]
        manifest = output / "package.json"
        if not manifest.exists():
            print(f"FAIL {name}: not exported ({output})")
            failures += 1
            continue
        exported = json.loads(manifest.read_text(encoding="utf-8")).get("version")
        if exported != version:
            print(f"FAIL {name}: export is {exported}, definition is {version}; export again")
            failures += 1
            continue
        if version in published_versions(name):
            print(f"skip {name}@{version}: already published")
            continue
        unresolvable = unresolvable_pins(definition, catalog)
        if unresolvable:
            print(f"FAIL {name}@{version}: pins versions the registry will not have: {', '.join(unresolvable)}; "
                  "run align_dependencies.py --apply")
            failures += 1
            continue
        result = subprocess.run(
            [tool("npm"), "publish", str(output), "--registry", URL, "--userconfig", str(npmrc_path()),
             "--tag", "latest", "--ignore-scripts"],
            capture_output=True, text=True)
        if result.returncode != 0:
            print(f"FAIL {name}@{version}:\n{result.stderr.strip()}")
            failures += 1
        else:
            print(f"published {name}@{version}")
    return 1 if failures else 0


def status() -> int:
    if not is_running():
        print(f"not running ({URL})")
        return 1
    for key, definition in definitions().items():
        versions = sorted(published_versions(definition["name"]))
        mark = "ok " if definition["version"] in versions else "-- "
        print(f"{mark}{definition['name']} {definition['version']}  registry: {', '.join(versions) or 'none'}")
    return 0


def main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("start")
    commands.add_parser("login")
    commands.add_parser("status")
    publish_parser = commands.add_parser("publish")
    publish_parser.add_argument("packages", nargs="*")
    publish_parser.add_argument("--all", action="store_true")
    arguments = parser.parse_args(argv)
    try:
        if arguments.command == "start":
            return start()
        if arguments.command == "login":
            return login()
        if arguments.command == "status":
            return status()
        keys = list(definitions()) if arguments.all else arguments.packages
        if not keys:
            parser.error("name packages to publish, or pass --all")
        return publish(keys)
    except RegistryError as error:
        print(error, file=sys.stderr)
        return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
