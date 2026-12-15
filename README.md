# hearth

hearth deploys dotfiles from a git repo to a Windows or Linux machine. It reads a manifest in the repo, compares each file with what it last wrote, and shows the plan before it changes anything. It deploys by copy and never creates a symlink, junction or hard link ([ADR 0001](docs/adr/0001-deploy-by-copy.md)).

The terms below (Manifest, Module, Placement, State, Plan, Drift, Conflict) are defined in [GLOSSARY.md](GLOSSARY.md).

## Install

Each release on the [Releases page](https://github.com/jinyeow/hearth/releases) has a self-contained `hearth` binary for Windows and Linux. It needs no .NET install. The binary has no code signature yet.

### Windows

In PowerShell, set `$version` to the release you want, then download the zip and `SHA256SUMS`:

```powershell
$version = '0.2.0'
$zip = "hearth-$version-win-x64.zip"
$base = "https://github.com/jinyeow/hearth/releases/download/v$version"
Invoke-WebRequest "$base/$zip" -OutFile $zip
Invoke-WebRequest "$base/SHA256SUMS" -OutFile SHA256SUMS
```

Check the zip against `SHA256SUMS`. The command stops with an error when they differ:

```powershell
$expected = ((Get-Content SHA256SUMS) -match " $zip$" -split '\s+')[0]
if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $expected) { throw "$zip does not match SHA256SUMS." }
```

Optionally, check that the hearth release workflow built the zip from the commit of the release tag. This needs the [GitHub CLI](https://cli.github.com), signed in with `gh auth login`:

```powershell
$commit = gh api "repos/jinyeow/hearth/commits/v$version" --jq .sha
gh attestation verify $zip --repo jinyeow/hearth --signer-workflow jinyeow/hearth/.github/workflows/release.yml --source-digest $commit
```

Extract it to `%LOCALAPPDATA%\Programs\hearth` and add that folder to your user PATH. The script reads and writes the raw registry value, so entries such as `%USERPROFILE%\bin` stay unexpanded. It then tells Windows that the environment changed, and warns you if Windows does not confirm it:

```powershell
$folder = Join-Path $env:LOCALAPPDATA 'Programs\hearth'
Expand-Archive $zip -DestinationPath $folder -Force
$key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Environment', $true)
$userPath = $key.GetValue('Path', '', 'DoNotExpandEnvironmentNames')
if (($userPath -split ';') -notcontains $folder)
{
    $key.SetValue('Path', "$userPath;$folder", 'ExpandString')
    Add-Type -Namespace Win32 -Name Environment -MemberDefinition '[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, UIntPtr wParam, string lParam, uint flags, uint timeout, out UIntPtr result);'
    $result = [UIntPtr]::Zero
    if ([Win32.Environment]::SendMessageTimeout([IntPtr]0xffff, 0x1A, [UIntPtr]::Zero, 'Environment', 2, 5000, [ref]$result) -eq [IntPtr]::Zero)
    {
        Write-Warning "The user PATH is saved, but Windows did not confirm the change. If a new terminal cannot find hearth, sign out and sign in again."
    }
}
$key.Close()
```

Open a new terminal and run:

```powershell
hearth --version
```

If you downloaded the zip in a browser, run `Unblock-File $zip` before you extract it.

### Linux

hearth needs the ICU library (`libicu`). Most distributions install it by default.

Set `version` to the release you want, then download the archive and `SHA256SUMS`:

```bash
version=0.2.0
base=https://github.com/jinyeow/hearth/releases/download/v$version
curl -fsSLO "$base/hearth-$version-linux-x64.tar.gz"
curl -fsSLO "$base/SHA256SUMS"
```

Optionally, check that the hearth release workflow built the archive from the commit of the release tag. This needs the [GitHub CLI](https://cli.github.com), signed in with `gh auth login`:

```bash
commit=$(gh api "repos/jinyeow/hearth/commits/v$version" --jq .sha)
gh attestation verify "hearth-$version-linux-x64.tar.gz" --repo jinyeow/hearth --signer-workflow jinyeow/hearth/.github/workflows/release.yml --source-digest "$commit"
```

Check the archive against `SHA256SUMS`, then extract it to `~/.local/bin`. The chain stops when the checksums differ:

```bash
sha256sum --ignore-missing -c SHA256SUMS &&
  mkdir -p ~/.local/bin &&
  tar -xzf "hearth-$version-linux-x64.tar.gz" -C ~/.local/bin &&
  hearth --version
```

If the shell cannot find `hearth`, add `~/.local/bin` to your `PATH`.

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
    "terminal": [
      // Skipped when the LocalState folder does not exist on this machine.
      { "source": "terminal/settings.json", "target": { "windows": "{localappdata}/Packages/Microsoft.WindowsTerminal_8wekyb3d8bbwe/LocalState/settings.json" }, "onlyIfParentExists": true },
    ],
  },
}
```

- A source is a path relative to the repo root, to a file or a folder. hearth follows links, so a source, or a file under a folder source, that a link leads outside the repo is a Manifest error.
- A target is one path for both operating systems, or an object with `windows` and `linux` paths. A Placement with no path for the current OS is skipped.
- After token replacement, a target must be an absolute path.
- `onlyIfParentExists` is optional and defaults to `false`. When it is `true` and the target's parent folder does not exist, `plan` lists the Placement as skip and `apply` writes nothing for it and creates no folder. For a folder source, the parent is the parent of the target folder. When the parent folder exists, the Placement works as usual.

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
hearth capture [module...] [--repo <path>] [--force|-f]
hearth prune-backups [--keep <n>]
hearth --version
```

- `plan` shows what `apply` would do and changes nothing.
- `apply` writes the plan. It stops before any write when a Conflict exists. It skips a target that exists but is not in the State. When it deletes a target that a folder source placed, it also removes each folder above that target that is now empty, up to the folder the Placement targets. That folder stays. When it deletes a target that a file source placed, it removes no folder.
- `import` records the current bytes of existing targets in the State, so the next `apply` can manage them. It writes no target.
- `capture` copies each target that `plan` lists as drift back to its source in the repo, with the target's file mode on Linux, and records it in the State. It stops before any write when a Conflict exists for a target in the Manifest, or when two targets lead to one repo file and hold different content. When a source is a link inside the repo, it writes to the file the link leads to and keeps the link. It never deletes a file in the repo. Review the result with `git diff` in the repo.
- With `apply`, `--force` makes the repo win for Conflicts and for targets not in the State. With `capture`, `--force` makes this machine win for Conflicts.
- `--backup` copies each target that `apply` replaces or deletes into a timestamped folder under the State folder.
- `prune-backups` keeps the newest `--keep` timestamped folders under `backups` in the State folder and deletes the older ones. The default is 5, and `--keep 0` deletes every backup. `--keep` takes a whole number of 0 or more; any other value exits 1. Folders with other names stay. With no `backups` folder, it does nothing. When `backups` is a link, it exits 1 and deletes nothing. It needs no repo. Nothing else deletes a backup.
- No module names means every Module in the Manifest.
- `--version` prints `hearth <version>`. It takes no other arguments.

hearth finds the repo from `--repo`, then from `HEARTH_REPO`, then from the nearest `hearth.jsonc` in the current folder or a parent.

| Exit code | Meaning |
|---|---|
| 0 | Success. Nothing is left to do, though Drift may be listed |
| 1 | An error, such as an invalid Manifest, an unresolvable repo or an IO failure |
| 2 | `plan` found changes to make |
| 3 | A Conflict exists, or `apply` skipped a target not in the State. `capture` exits 3 only for a Conflict on a target in the Manifest, or for two targets with different content for one repo file |

## State

The State records what hearth last wrote to each target.

- Windows: `%LOCALAPPDATA%\hearth`
- Linux: `$XDG_STATE_HOME/hearth`, else `$HOME/.local/state/hearth`

Two environment variables move hearth into a sandbox, for example for tests. Each takes an absolute path, and an empty value counts as unset:

- `HEARTH_HOME` replaces the home folder on both operating systems. It sets `{home}`, the `{config}` fallback, the `~` in `plan` output, and the Linux State fallback.
- `HEARTH_STATE` replaces the State folder on both operating systems. It wins over `XDG_STATE_HOME`.

On Linux, the State folder has mode `0700` and its files have mode `0600`. Each deployed target gets the mode of its source file.

`apply`, `import`, `capture` and `prune-backups` hold the file `hearth.lock` in the State folder while they run. A second one of these that starts meanwhile exits 1 and changes nothing.

Before `apply` writes a target, it saves the State entry for that target in `pending.json` in the State folder. If a run stops after the write but before the State is saved, the next run records that entry when the target's bytes still match it.

## Tests

```bash
dotnet test
```

Each acceptance criterion of a spec has tests with an `AC` trait, so one criterion runs on its own:

```bash
dotnet test --filter "AC=AC4"
```

`tests/Acceptance/Test-Acceptance.ps1` runs the same criteria against a published `hearth` binary. It needs PowerShell 7. Each run uses its own temporary folders through `HEARTH_HOME` and `HEARTH_STATE`, so it never touches your profile. It prints one PASS or FAIL line per check, and it exits 1 when a check fails. If a step throws, the run stops, the summary counts it as a failure, and the script keeps its temporary folders for inspection. CI publishes the release form of hearth on Windows and Linux and runs the script against it.

Publish hearth as a single self-contained file, then pass the binary to `-Hearth`. On Windows, use `-r win-x64` and `bin/publish/hearth.exe`.

```bash
dotnet publish src/Hearth -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -o bin/publish
```

```bash
pwsh tests/Acceptance/Test-Acceptance.ps1 -Hearth bin/publish/hearth
```

The script passes PSScriptAnalyzer with no errors or warnings, and so do the Scenario runner scripts in `.agents/skills/verify-hearth`. CI runs PSScriptAnalyzer 1.25.0 on Linux and fails on any error or warning. It does not lint the frozen scenario folders under `.agents/skills/verify-hearth/scenarios`, because only a spec change can change a frozen file. Install the same version and run it with the module's default rules from the repo root after you change a script:

```powershell
Install-PSResource -Name PSScriptAnalyzer -Version 1.25.0
Invoke-ScriptAnalyzer -Path tests -Recurse -Severity Warning, Error
Invoke-ScriptAnalyzer -Path .agents/skills/verify-hearth -Severity Warning, Error
```

`tests/Acceptance/Test-Acceptance.Tests.ps1` tests the script itself with Pester 6.3.0. `tests/Verify/Scenarios.Tests.ps1` tests the Scenario runner in `.agents/skills/verify-hearth`. Both run on Linux, and CI runs them there:

```powershell
Install-PSResource -Name Pester -Version 6.3.0
Invoke-Pester -Path tests/Acceptance, tests/Verify
```

## Release

release-please keeps a release pull request open on `main`. The pull request bumps the version in `.release-please-manifest.json` and creates or updates `CHANGELOG.md`. It takes the next version from the Conventional Commits since the last release: a breaking change bumps the major version, a `feat` commit bumps the minor version, and a `fix` commit bumps the patch version. Settings are in `release-please-config.json`. To release, merge the release pull request.

When the release pull request merges, the `release-please` workflow creates the tag `vX.Y.Z` and a draft release. Then it calls the `release` workflow with that tag. The `release` workflow builds and tests hearth from the tag, attests the binaries and publishes the release. Before it publishes, it removes the draft, because a published release cannot get new assets. It stops before the build if the tag does not point at the commit of the run, because the attestations name that commit. The version comes from the tag. `src/Hearth/Hearth.csproj` keeps `0.0.0-dev`.

The `release-please` workflow uses `GITHUB_TOKEN`. GitHub starts no workflow for a tag or pull request that `GITHUB_TOKEN` creates, so:

- The `release-please` workflow calls the `release` workflow after it creates the tag.
- Close and reopen the release pull request to run CI before you merge it. The branch rules need the CI checks. release-please updates the branch after each merge to `main`, so do this again each time.

A tag that you push by hand, such as `v0.3.0-rc.1`, still starts the `release` workflow directly. For both triggers, the `release` workflow checks that the tag is `vMAJOR.MINOR.PATCH` with an optional pre-release suffix, and that the binary prints that version.

If a release run fails after release-please created the tag, use "Re-run failed jobs" on that run. "Re-run all jobs" skips the release, because release-please has already marked the pull request as released. A re-run cannot fix a failed commit check, because the run keeps its commit. In that case, a repository admin deletes the tag and pushes it again on the same commit. The tag push starts the `release` workflow, which also removes the draft.

release-please needs this repository setting: Settings > Actions > General > Workflow permissions > "Allow GitHub Actions to create and approve pull requests".
