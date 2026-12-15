---
name: verify-hearth
description: "Run a hearth spec's frozen scenarios against a commit with the Scenario runner, and get the Evidence rows for its acceptance criteria. Use when a factory skill asks for this repo's Scenario runner or a Verification run."
---

# Verify hearth

## Scenarios

A Scenario is the case that proves one acceptance criterion. Its frozen script `AC<n>-<slug>.ps1`
lives in `scenarios/<id>-<slug>/`, the spec's folder, with `frozen.sha256`. The script's first line
is `# Base: red "<regex>"` or `# Base: same`. It takes `-Repo <checkout under test>` and
`-Out <folder>`, prints its transcript and ends with one `PASS:` or `FAIL:` line.

A scenario drives the shipped `hearth` binary. It gets the binary of the commit under test from
`publish-hearth.ps1`, which publishes `src/Hearth` the way CI does (self-contained, single file)
into `<Repo>/bin/publish`, once per checkout:

```powershell
$hearth = & (Join-Path $PSScriptRoot '../../publish-hearth.ps1') -Repo $Repo
```

A scenario keeps hearth away from the machine: it sets `HEARTH_HOME` and `HEARTH_STATE` to folders under
`-Out`, as `tests/Acceptance/Test-Acceptance.ps1` does.

`/formalize-spec` writes the folder as untracked files and runs it on the base. On approval,
`/critique-spec` freezes it as the first commit of the build branch. No slice may change it.

## Scenario runner

```
pwsh .agents/skills/verify-hearth/scenarios.ps1 -Spec <id>-<slug> -Commit <sha>
```

It checks the folder against `frozen.sha256` and refuses to run, naming the file, when a scenario
changed or is gone. It runs each scenario against a detached worktree of `<sha>`, with its own
HOME and temp folder, and removes the worktree after. `NUGET_PACKAGES` keeps the caller's package
cache, so the publish does not download its packages again. It prints each transcript, then one
Evidence row per scenario: `| <scenario> | <commit> | <exit code> | <key output> | <PASS, RED or FAIL> |`.
The key output is the last non-empty line. PASS is exit 0; RED is a non-zero exit whose output
matches the `red` signature; anything else is FAIL. The runner exits 0 only when every row is
PASS. It needs the .NET SDK that `global.json` names. CI runs the runner's tests
(`tests/Verify`), not the scenarios.
