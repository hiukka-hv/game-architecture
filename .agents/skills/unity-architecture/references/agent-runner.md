# Architecture Agent Runner

## Provider configuration

Keep machine-specific configuration in
`.agents/agent-runner.local.json`. The repository ignores this file.

```json
{
  "schemaVersion": 1,
  "command": ["provider-executable", "argument"],
  "timeoutSeconds": 180
}
```

Use an argument array. Do not use a shell command string, redirects, pipes, or
embedded credentials. The provider must read the generated JSON prompt from
standard input and return one raw JSON object to standard output.

## Response contract

Return:

```json
{
  "schemaVersion": 1,
  "request": "exact request from the run package",
  "proposalFingerprint": "exact fingerprint from the run package",
  "files": [
    {
      "path": "an approved non-meta create/edit path",
      "content": "complete UTF-8 file content"
    }
  ],
  "summary": "short implementation summary"
}
```

Return exactly one file for every approved non-meta create/edit operation.
Never return meta files; the runner owns their deterministic content.

## Approval workflow

1. Run `prepare-run` and inspect the bounded prompt and proposal. Pass
   `--proposal .agents/proposals/name.json` when using an exact custom proposal
   that already passed `validate-proposal`.
2. Run `run-agent` or invoke a provider manually with the prompt.
3. Inspect the normalized response, validation messages, and proposed diff.
4. Present the response and approval code to the user.
5. Run `apply-agent-response --verify --compact` only after the user approves
   that exact response.
6. Inspect the structured compilation and manifest-refresh report, inspect the
   diff, and run any remaining focused validation.
7. Never commit automatically.

The approval code is a content fingerprint, not evidence of user intent. A
changed response produces a different code and requires another review.

## Safety boundaries

- Require fresh architecture evidence before provider invocation and apply.
- Load custom proposals only from `.agents/proposals`, revalidate their source
  hashes and operation boundaries at every stage, and require their request to
  match the run exactly.
- Run the provider from an isolated temporary working directory; provide source
  only through standard input.
- Send at most four reviewed source files and redact sensitive-looking lines.
- Reject extra, missing, duplicate, oversized, empty, NUL-containing, or
  sensitive-looking generated content.
- Support create/edit only. Keep delete and rename outside the runner.
- Do not create unapproved parent directories.
- Roll back every touched file when transactional application fails.
- Store optional response artifacts only under ignored `.agents/runs/`.
- With `--verify`, wait for Unity-generated `.csproj` files to include every
  applied C# path before compiling. Never patch generated project files or
  launch a second Unity Editor against an open project.
- After compilation passes, write only the fixed manifest-refresh request
  under `Library/UnityArchitect/Architecture`. The owning Editor exports when
  idle and removes only the exact token it processed. A newer token must
  remain pending. Allow for background Editor throttling; the default wait is
  45 seconds and returns immediately when export completes.
- Treat exit code `8` as a terminal verification failure. Do not imply that
  applied source was rolled back; report the compile or refresh failure.
- Treat exit code `9` and `verificationPending: true` as applied work waiting
  for Unity import or manifest refresh. Focus/open the owning Editor, wait for
  it to become idle, then retry the hash-locked receipt. Do not label this
  state as a compile failure when no compiler ran.
- Keep the generated application receipt under ignored `.agents/runs/`. It
  contains paths, hashes, assemblies, and fingerprints, but never generated
  source content.
- Retry with `verify-agent-application <receipt> --compact`. Fail closed when
  the receipt fingerprint or any applied file hash changed; require a new
  architecture review instead of verifying different source.
- Prefer compact reports for normal agent work. Include raw build diagnostics
  only for failed assemblies and keep them bounded.
