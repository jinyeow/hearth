# hearth

hearth is a declarative dotfiles manager. It treats a dotfiles repo as the desired state of a machine's configuration files and deploys it idempotently.

## Language

**Manifest**:
The declaration in a dotfiles repo of every **Placement** hearth deploys, with sensible defaults that each entry can override.
_Avoid_: link table, config, template

**Placement**:
One source in the dotfiles repo deployed to one target path on a machine.
_Avoid_: link, symlink, mapping

**State**:
The per-machine record of every **Placement** hearth has deployed and what it last wrote there. hearth owns exactly the targets in its **State**.
_Avoid_: lock file, cache

**Plan**:
The preview of what deploying the **Manifest** would change on a machine, listed per **Placement** as add, modify, delete or no change, without changing anything.
_Avoid_: dry run, what-if, diff

**Drift**:
A difference between a target on a machine and what the **State** says hearth last wrote there.
_Avoid_: local change, out of sync

**Profile**:
A named configuration for a kind of machine, such as `personal` or `work`, built from an ordered list of **Layers**.
_Avoid_: environment, machine config

**Layer**:
One step in a **Profile** that adds, removes, replaces or patches **Placements** declared by the layers before it.
_Avoid_: overlay, override file

**Module**:
A named group of **Placements**, such as `neovim` or `git`, that a user deploys, plans or captures as one unit.
_Avoid_: package, group

**Capture**:
Bringing changes made at a target back into the dotfiles repo source, by merging the target into the source.
_Avoid_: absorb, pull, sync back

**Import**:
Taking ownership of an existing target that is not in the **State**, so that the next deploy makes it match the repo.
_Avoid_: adopt, claim

**Unmanaged target**:
A path that a **Placement** would deploy to but that already exists and is not in the **State**.
_Avoid_: foreign file, existing file

**Conflict**:
A **Placement** whose target has **Drift** and whose source has also changed, where the two changes do not merge cleanly.
_Avoid_: collision, clash
