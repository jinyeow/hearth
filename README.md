# hearth

hearth deploys dotfiles from a git repo to a Windows or Linux machine. It reads a manifest in the repo, compares each file with what it last wrote, and shows the plan before it changes anything. It deploys by copy and never creates a symlink, junction or hard link ([ADR 0001](docs/adr/0001-deploy-by-copy.md)).

The terms below (Manifest, Module, Placement, State, Plan, Drift, Conflict) are defined in [GLOSSARY.md](GLOSSARY.md).

## Build

hearth needs the .NET SDK version that `global.json` names.

```bash
dotnet build
```

Run it from the repo with `dotnet run --project src/Hearth -- <verb> ...`.

## Manifest

Put a `hearth.jsonc` at the root of the dotfiles repo. Comments and trailing commas are allowed. The JSON Schema is [schema/hearth.schema.json](schema/hearth.schema.json).

```jsonc
{
  "version": 1,
  "modules": {
    "git": [
      { "source": "git/gitignore", "target": "{home}/.gitignore" },
    ],
    "neovim": [
      // A folder source deploys every file under it.
      { "source": "nvim", "target": { "windows": "{localappdata}/nvim", "linux": "{config}/nvim" } },
    ],
  },
}
```

- A source is a path relative to the repo root, to a file or a folder.
- A target is one path for both operating systems, or an object with `windows` and `linux` paths. A Placement with no path for the current OS is skipped.
- After token replacement, a target must be an absolute path.

| Token | Windows | Linux |
|---|---|---|
| `{home}` | The user profile folder | `$HOME` |
| `{config}` | `%XDG_CONFIG_HOME%` if set, else `{home}\.config` | `$XDG_CONFIG_HOME` if set, else `$HOME/.config` |
| `{localappdata}` | The local app data folder | Not defined |
| `{appdata}` | The roaming app data folder | Not defined |
| `{documents}` | The documents folder | Not defined |

## Commands

```text
hearth plan   [module...] [--repo <path>]
hearth apply  [module...] [--repo <path>] [--force|-f] [--backup]
hearth import [module...] [--repo <path>]
```

- `plan` shows what `apply` would do and changes nothing.
- `apply` writes the plan. It stops before any write when a Conflict exists. It skips a target that exists but is not in the State.
- `import` records the current bytes of existing targets in the State, so the next `apply` can manage them. It writes no target.
- `--force` makes the repo win for Conflicts and for targets not in the State.
- `--backup` copies each target that `apply` replaces or deletes into a timestamped folder under the State folder.
- No module names means every Module in the Manifest.

hearth finds the repo from `--repo`, then from `HEARTH_REPO`, then from the nearest `hearth.jsonc` in the current folder or a parent.

| Exit code | Meaning |
|---|---|
| 0 | Success. Nothing is left to do, though Drift may be listed |
| 1 | An error, such as an invalid Manifest, an unresolvable repo or an IO failure |
| 2 | `plan` found changes to make |
| 3 | A Conflict exists, or `apply` skipped a target not in the State |

## State

The State records what hearth last wrote to each target.

- Windows: `%LOCALAPPDATA%\hearth`
- Linux: `$XDG_STATE_HOME/hearth`, else `$HOME/.local/state/hearth`

Two environment variables move hearth into a sandbox, for example for tests. Each takes an absolute path, and an empty value counts as unset:

- `HEARTH_HOME` replaces the home folder on both operating systems. It sets `{home}`, the `{config}` fallback, the `~` in `plan` output, and the Linux State fallback.
- `HEARTH_STATE` replaces the State folder on both operating systems. It wins over `XDG_STATE_HOME`.

On Linux, the State folder has mode `0700` and its files have mode `0600`. Each deployed target gets the mode of its source file.

`apply` and `import` hold the file `hearth.lock` in the State folder while they run. A second `apply` or `import` that starts meanwhile exits 1 and changes nothing.

Before `apply` writes a target, it saves the State entry for that target in `pending.json` in the State folder. If a run stops after the write but before the State is saved, the next run records that entry when the target's bytes still match it.

## Tests

```bash
dotnet test
```

Each acceptance criterion of a spec has tests with an `AC` trait, so one criterion runs on its own:

```bash
dotnet test --filter "AC=AC4"
```

`tests/Acceptance/Test-Acceptance.ps1` runs the same criteria against a published `hearth` binary. It needs PowerShell 7. Each run uses its own temporary folders through `HEARTH_HOME` and `HEARTH_STATE`, so it never touches your profile. It prints one PASS or FAIL line per check, and it exits 1 when a check fails. CI publishes the release form of hearth on Windows and Linux and runs the script against it.

Publish hearth as a single self-contained file, then pass the binary to `-Hearth`. On Windows, use `-r win-x64` and `bin/publish/hearth.exe`.

```bash
dotnet publish src/Hearth -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -o bin/publish
```

```bash
pwsh tests/Acceptance/Test-Acceptance.ps1 -Hearth bin/publish/hearth
```

The script passes PSScriptAnalyzer with no errors or warnings. CI runs PSScriptAnalyzer 1.25.0 on Linux and fails on any error or warning. Install the same version and run it with the module's default rules from the repo root after you change the script:

```powershell
Install-PSResource -Name PSScriptAnalyzer -Version 1.25.0
Invoke-ScriptAnalyzer -Path tests -Recurse -Severity Warning, Error
```
