#!/usr/bin/env python3
"""Refuses a commit or push that carries data this public repository must never publish.

Usage: check-push.py staged | commits <local-sha> [<remote-sha> [<remote-name>]]
Private values (names, folders, addresses) live outside the repository, one literal per line, in
~/.stilldeep/publish-deny.txt (or the file named by STILLDEEP_PUBLISH_DENY): any file name, line or commit address that
holds one is refused. Set STILLDEEP_PUBLIC_PUSH=1 (the pre-push hook does it for a StillDeepPOS remote) to also refuse what the public
repository leaves out.
"""
import os
import pathlib
import re
import subprocess
import sys

FORBIDDEN_PATH = re.compile(
    r"(^|/)(\.env(\..*)?|secret\.enc|secrets?\.json|appsettings\.[^/]*\.local\.json|dev\.local\.env|"
    r"user-secrets|\.claude/settings\.local\.json|\.claude/worktrees/.*|"
    r".*\.(pfx|p12|pem|key|snk|jks|keystore|kdbx|publishsettings|rdp|sqlite|sqlite3|db|bak|dump|sql|log|etl|dmp|zip|rar|7z|tar|gz|tgz|bz2|xz|cab|iso|vhd|vhdx|vmdk|ova|msi|old|orig|tmp|swp|env|zst|jar|rej|img|vdi|crt|cer|csr|gpg|pcap|har|pst|eml|msg|exe|dll|pdb|r[0-9]{2}))$",
    re.IGNORECASE)
# What the public repository leaves out: a post carries no server package but the contracts, and development packages are not
# protected.
PUBLIC_ONLY_FORBIDDEN = re.compile(
    r"^(PetStore/Web/|Tests/StillDeep\.Examples\.PetStore\.Web\.Tests/|"
    r"Core/StillDeep\.Examples\.Desktop\.[^/]*\.nupkg$|Core/StillDeep\.Server\.(?!Contracts\.\d)[^/]*\.nupkg$|Core/[^/]*-dev\.nupkg$)")
PUBLIC_PUSH = os.environ.get("STILLDEEP_PUBLIC_PUSH") == "1"
PUBLIC_ADDRESS = re.compile(r"(@users\.noreply\.github\.com|^noreply@(github|anthropic)\.com)$", re.IGNORECASE)


def private_values() -> list[str]:
    path = pathlib.Path(os.environ.get("STILLDEEP_PUBLISH_DENY") or pathlib.Path.home() / ".stilldeep" / "publish-deny.txt")
    if not path.is_file():
        return []
    lines = (line.strip() for line in path.read_text(encoding="utf-8", errors="replace").splitlines())
    return [line.lower() for line in lines if line and not line.startswith("#")]


PRIVATE = private_values()


def commit_problems(commits: list[str]) -> list[str]:
    """A public push carries only GitHub noreply addresses; a private value never appears in an address."""
    problems = []
    for commit in commits:
        for address in git("log", "-1", "--format=%ae%n%ce", commit).decode("utf-8", "replace").split():
            if PUBLIC_PUSH and not PUBLIC_ADDRESS.search(address):
                problems.append(f"commit {commit[:9]}: author or committer address is not a GitHub noreply address")
            if any(value in address.lower() for value in PRIVATE):
                problems.append(f"commit {commit[:9]}: address holds a private value")
    return problems

ALLOWED_PATH = re.compile(r"^demo/demo-identity\.enc$")
MAX_BYTES = 12 * 1024 * 1024

SECRET_PATTERNS = [
    ("private key", re.compile(r"-----BEGIN [A-Z ]*PRIVATE KEY-----")),
    ("GitHub token", re.compile(r"\b(ghp|gho|ghu|ghs|ghr)_[A-Za-z0-9]{30,}\b|\bgithub_pat_[A-Za-z0-9_]{40,}\b")),
    ("cloud key", re.compile(r"\b(AKIA|ASIA)[0-9A-Z]{16}\b|\bAIza[0-9A-Za-z_\-]{35}\b|\bsk-[A-Za-z0-9]{32,}\b|\bxox[baprs]-[A-Za-z0-9-]{10,}")),
    ("bearer token", re.compile(r"(?i)\bauthorization\s*[:=]\s*[\"']?(bearer|basic)\s+[A-Za-z0-9._~+/=-]{16,}")),
    ("password in a connection string", re.compile(r"(?i)(?:^|[;\s\"'])(password|pwd)=(?![;\"'<{$%])[^;\s\"'{}]{4,}")),
    ("local Windows path", re.compile(r"(?i)\b[A-Z]:\\(Users|StillDeep|Temp|VM)\\")),
    ("local Unix home path", re.compile(r"(?<![\w.])/(home|Users)/(?!user\b|runner\b|you\b|me\b|<)[A-Za-z0-9._-]+/")),
    ("personal e-mail address", re.compile(r"(?i)\b[A-Z0-9._%+-]+@(?!example\.|noreply\.|users\.noreply\.github\.com|anthropic\.com|stilldeeppos\.com|stilldeep\.)[A-Z0-9.-]+\.[A-Z]{2,}\b")),
]
TEXT_SKIP = re.compile(r"\.(nupkg|png|jpe?g|gif|ico|webp|enc|pdf|zip|dll|exe|woff2?|ttf|otf|mp4)$", re.IGNORECASE)
LINE_SKIP = re.compile(r"graphify-out/")


def git(*args: str) -> bytes:
    return subprocess.run(["git", *args], check=True, capture_output=True).stdout


COMMITS: list[str] = []


def exists(sha: str) -> bool:
    return subprocess.run(["git", "cat-file", "-e", sha + "^{commit}"], capture_output=True).returncode == 0


def staged_files() -> list[tuple[str, str]]:
    """Added, modified and renamed-to files of the index, as (path, blob spec); renames count as additions."""
    out = git("diff", "--cached", "--no-renames", "--name-only", "--diff-filter=AMT", "-z").decode("utf-8", "replace")
    return [(p, ":" + p) for p in out.split("\0") if p]


def pushed_files(local: str, remote: str, remote_name: str) -> list[tuple[str, str]]:
    """
    Files introduced by each outgoing commit (not only the net change of the range), so a secret added then removed is
    seen; merge commits are compared with every parent. Only history known to exist at the destination is skipped: the
    remote's own tracking refs, never another remote's.
    """
    args = ["rev-list", local]
    known = []
    if remote.strip("0") and exists(remote):
        known.append(remote)
    if remote_name and not remote_name.startswith(("http", "git@", "ssh:", "/", ".")):
        known.append("--remotes=" + remote_name)
    if known:
        args += ["--not", *known]
    found: dict[str, tuple[str, str]] = {}
    commits = git(*args).decode().split()
    COMMITS.extend(commits)
    for commit in commits:
        out = git("diff-tree", "--root", "-m", "--no-commit-id", "--no-renames", "-r", "--name-only", "--diff-filter=AMT", "-z", commit)
        for path in out.decode("utf-8", "replace").split("\0"):
            if path:
                blob = git("rev-parse", f"{commit}:{path}").decode().strip()
                found.setdefault(blob + path, (path, f"{commit}:{path}"))
    return list(found.values())


def main() -> int:
    mode = sys.argv[1] if len(sys.argv) > 1 else "staged"
    if mode == "commits":
        files = pushed_files(sys.argv[2], sys.argv[3] if len(sys.argv) > 3 else "", sys.argv[4] if len(sys.argv) > 4 else "")
    else:
        files = staged_files()
    problems: list[str] = commit_problems(COMMITS)
    for path, blob in files:
        if ALLOWED_PATH.match(path):
            continue
        if any(value in path.lower() for value in PRIVATE):
            problems.append(f"{path}: file name holds a private value")
            continue
        if FORBIDDEN_PATH.search(path) or (PUBLIC_PUSH and PUBLIC_ONLY_FORBIDDEN.match(path)):
            problems.append(f"{path}: file never published here")
            continue
        size = int(git("cat-file", "-s", blob).decode().strip())
        if size > MAX_BYTES:
            problems.append(f"{path}: {size // 1024} KiB exceeds the {MAX_BYTES // 1024 // 1024} MiB limit")
            continue
        if TEXT_SKIP.search(path):
            continue
        data = git("show", blob)
        if b"\0" in data[:4096]:
            continue
        for number, line in enumerate(data.decode("utf-8", "replace").splitlines(), 1):
            lowered = line.lower()
            if any(value in lowered for value in PRIVATE):
                problems.append(f"{path}:{number}: private value")
            if LINE_SKIP.search(path):
                continue
            for label, pattern in SECRET_PATTERNS:
                if pattern.search(line):
                    problems.append(f"{path}:{number}: {label}")
    if problems:
        print("Refused: this change carries data that must not be published.", file=sys.stderr)
        for problem in problems[:50]:
            print("  " + problem, file=sys.stderr)
        print("Remove it (or, if it is a false positive, fix the pattern in scripts/check-push.py), then retry.", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
