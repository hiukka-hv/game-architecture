# Graphify

Run these commands from the repository root. Install the CLI once per machine.

```sh
uv tool install --python 3.12 graphifyy==0.9.127
```

Run the same two commands for the first build and after source changes:

```sh
graphify extract . --code-only --out graphify
graphify cluster-only graphify --no-label --no-viz
```

Use the stored graph for queries:

```sh
graphify query "UnityApplicationBootstrap" --graph graphify/graphify-out/graph.json
```

The code-only index is built locally without an API key. Open
`graphify/graphify-out/GRAPH_REPORT.md` for an overview. The graph,
report, and cache stay together in the Git-ignored `graphify-out/` subfolder.
Confirm C# references in source and verify Unity assembly dependencies and
serialized scene or prefab references in their project files.

In Codex, ask it to read [SKILL.md](SKILL.md) and use Graphify. The repository
`AGENTS.md` points to this file. Graphify reads `.graphifyignore` from the
source tree root.
