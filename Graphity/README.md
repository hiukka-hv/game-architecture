# Graphify

Run these commands from the repository root. Install the CLI once per machine.

```sh
uv tool install --python 3.12 graphifyy==0.9.127
```

Build or refresh the index after source changes:

```sh
graphify extract . --code-only --out Graphity
```

Use the stored graph for queries:

```sh
graphify query "UnityApplicationBootstrap" --graph Graphity/graphify-out/graph.json
```

Generate or refresh the Markdown report when you need it:

```sh
graphify cluster-only Graphity --no-label --no-viz
```

The report is at `Graphity/graphify-out/GRAPH_REPORT.md`. The graph, report,
and cache stay together in the Git-ignored `graphify-out/` subfolder.
The code-only build runs locally without an API key and reads
`.graphifyignore` from the source tree root.

See the [project workflow](../Documentation/README.md#working-on-a-part-of-the-project)
for how to use Graphify during project changes.
