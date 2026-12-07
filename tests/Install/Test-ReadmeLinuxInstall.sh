#!/usr/bin/env bash
# Runs the Linux install blocks from a README against a published release, without the optional attestation check.
# Usage: Test-ReadmeLinuxInstall.sh <README.md> <version>
set -euo pipefail

readme=$1
version=$2
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

awk '
  linux && /^##? / {exit}
  /^### Linux/ {linux=1; next}
  linux && /^```bash/ {block=1; text=""; next}
  block && /^```/ {block=0; if (text !~ /gh attestation/) printf "%s", text; next}
  block {text = text $0 "\n"}
' "$readme" > "$work/block.sh"
if ! grep -q '^version=' "$work/block.sh"; then
  echo "::error::$readme has no 'version=' line in its Linux bash blocks."
  exit 1
fi
sed -i "s/^version=.*/version=$version/" "$work/block.sh"

real_curl=$(command -v curl)
mkdir -p "$work/stub" "$work/tamper"
printf '#!/bin/sh\necho "hearth 0.0.0-stub"\n' > "$work/stub/hearth"
printf '#!/bin/sh\n"%s" "$@" || exit\nif [ -f SHA256SUMS ]; then sed -i "s/^0/Z/; s/^[1-9a-f]/0/; s/^Z/1/" SHA256SUMS; fi\n' "$real_curl" > "$work/tamper/curl"
chmod +x "$work/stub/hearth" "$work/tamper/curl"

failed=0
fail() {
  echo "::error::$1"
  failed=1
}

run_block() {
  local name=$1 path_prefix=$2 dir="$work/$1"
  mkdir -p "$dir/home"
  set +e
  (cd "$dir" && HOME="$dir/home" PATH="$path_prefix:$dir/home/.local/bin:$PATH" bash "$work/block.sh") > "$dir/output" 2>&1
  local status=$?
  set -e
  echo "--- $name: exit $status"
  cat "$dir/output"
  return $status
}

if run_block as-written "$work/none"; then
  grep -qx "hearth $version" "$work/as-written/output" || fail "The README block did not print 'hearth $version'."
  test -x "$work/as-written/home/.local/bin/hearth" || fail "The README block did not install ~/.local/bin/hearth."
else
  fail "The README block failed against the published release."
fi

if run_block bad-checksum "$work/tamper:$work/bad-checksum/home/.local/bin:$work/stub"; then
  fail "The README block exited 0 after a checksum mismatch."
fi
if grep -q 'hearth 0.0.0-stub' "$work/bad-checksum/output"; then
  fail "The README block ran an older hearth after a checksum mismatch."
fi
if [ -e "$work/bad-checksum/home/.local/bin/hearth" ]; then
  fail "The README block installed hearth after a checksum mismatch."
fi

exit $failed
