# Deploy every placement by copy, never by link

hearth deploys each file as a plain copy, on Windows and on Linux, and never creates a symlink, junction or hard link. On Windows, file symlinks need Developer Mode or admin rights, and work machines do not guarantee either. Hard links break when git or an editor replaces a file. A copy needs no privilege and gives every placement the same state, plan and drift model on both operating systems.

## Considered options

- Junctions for directories with symlinks for files. The previous `setup.ps1` did this. File symlinks fail without Developer Mode.
- Junctions for directories with hard links for files. A hard link fails across volumes and splits silently when either side is replaced on save.
- Symlinks when the machine allows them, with a fallback otherwise. Machines then behave differently, and CI must prove two paths.

## Consequences

An edit made at a target does not reach the dotfiles repo. hearth reports it as drift, and the user brings it back with capture. Tools that write to their own config, such as Neovim's plugin lock file or Claude Code's `settings.json`, produce drift in the same way.
