# hearth

hearth is a declarative dotfiles manager. It treats a dotfiles repo as the desired state of a machine's configuration files and applies it idempotently.

## Language

**Manifest**:
The declaration in a dotfiles repo of every **Placement** hearth applies, with sensible defaults that each entry can override.
_Avoid_: link table, config, template

**Placement**:
One source in the dotfiles repo copied to one target path on a machine.
_Avoid_: link, symlink, mapping

**State**:
The per-machine record of every **Placement** hearth has applied and what it last wrote there. hearth owns exactly the targets in its **State**.
_Avoid_: lock file, cache

**Apply**:
Making each target on a machine match its **Placement**, as the **Plan** for that machine describes.
_Avoid_: deploy, sync, install

**Plan**:
The preview of what an **Apply** would change on a machine, without changing anything. It lists each **Placement** as add, modify, drift, **Conflict**, **Unmanaged target**, skip or no change, and each **State** entry that no **Placement** matches any more as a delete.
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
A named group of **Placements**, such as `neovim` or `git`, that a user applies, plans or captures as one unit.
_Avoid_: package, group

**Capture**:
Bringing changes made at a target back into its source in the dotfiles repo, so the repo holds what the machine holds.
_Avoid_: absorb, pull, sync back

**Import**:
Taking ownership of an existing target that is not in the **State**, so that the next **Apply** makes it match the repo.
_Avoid_: adopt, claim

**Unmanaged target**:
A path that a **Placement** would write to but that already exists and is not in the **State**.
_Avoid_: foreign file, existing file

**Conflict**:
A target with **Drift** whose desired content has also changed, so an **Apply** would lose the change made on the machine. A changed source and a removed **Placement** both change the desired content. A target that already holds its source's content is not a **Conflict**, because no change is lost.
_Avoid_: collision, clash

**Delete guard**:
The rule that stops an **Apply** whose **Plan** would delete more than five targets and more than half of the targets in the **State** that it covers.
_Avoid_: max-delete, safety threshold
