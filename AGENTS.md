# hearth

## Agent skills

### Issue tracker

Issues and specs live in GitHub Issues for jinyeow/hearth, managed with the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

The five default triage labels: `needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: one `GLOSSARY.md` and `docs/adr/` at the repo root, created when first needed. See `docs/agents/domain.md`.

### Verification

`pwsh .agents/skills/verify-hearth/scenarios.ps1 -Spec <id>-<slug> -Commit <sha>` is the Scenario runner. Each built criterion's Verification run is its frozen scenario script, and the runner's Evidence rows are the evidence. See `.agents/skills/verify-hearth/SKILL.md`.

## Merging pull requests

- Merge a pull request only after review, when CI is green on its head and no work is left on it.
- When the owner tells you to merge that pull request, merge it. If the ruleset still blocks the merge, use the owner's admin bypass, and say in your report which rule you bypassed.
- When the owner has not told you to merge it, ask the owner before you merge. Name the rule that blocks the merge.
