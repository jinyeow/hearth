# JSONC manifest, minimal NuGet use, and git for merge and diff

The manifest is `hearth.jsonc`, read with System.Text.Json, and the `hearth` tool project has no NuGet package references. The work PC may build hearth from source, and its access to nuget.org is unknown, so every package in the tool is a build risk there. Test projects may use NuGet packages, because the work PC only needs `dotnet publish` of the tool. hearth calls git for three-way merges (`git merge-file`) and diffs (`git diff --no-index`), so git must be on PATH. A machine that cloned a dotfiles repo already has git.

## Considered options

- YAML with YamlDotNet. It reads better than JSONC, but it adds a NuGet package to the tool.
- TOML with Tomlyn. It also adds a package, and lists of placements become long blocks of `[[modules.<name>]]` tables.
- `Microsoft.Extensions.FileSystemGlobbing` for ignore globs. It is a NuGet package for a console app and does not support `!` negation. hearth has its own matcher for the gitignore subset instead.
- A diff library for merge and diff. git already gives the same merge rules, conflict markers and the user's configured pager.

## Consequences

A new package in the tool project needs a reason that no reasonable in-repo alternative exists. JSONC is noisier to read than YAML. The JSON Schema gives editor completion to offset this.
