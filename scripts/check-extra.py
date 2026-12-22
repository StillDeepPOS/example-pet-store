#!/usr/bin/env python3
"""Checks that complete check-push.py for a push to the public (StillDeepPOS) repository; .githooks/pre-push runs it.

Usage: check-extra.py <local-sha> <remote-sha> <remote-name>
Refuses an outgoing commit when a private value of ~/.stilldeep/publish-deny.txt (or STILLDEEP_PUBLISH_DENY) appears in
its author or committer name, its message, or inside a package or archive it adds (.nupkg, .zip, .snupkg: every entry,
native libraries included, read as text and as UTF-16), and when a local build folder appears inside such a package.
Never prints the private value itself.
"""
import io
import os
import pathlib
import re
import subprocess
import sys
import zipfile

ARCHIVE = re.compile(r"\.(nupkg|snupkg|zip)$", re.IGNORECASE)
LOCAL_PATH = re.compile(rb"(?i)\b[A-Z]:\\(Users|StillDeep|Temp|VM)\\|(?<![\w.])/(home|Users)/(?!user\b|runner\b|you\b|me\b)[A-Za-z0-9._-]+/")


def git(*args: str) -> bytes:
    return subprocess.run(["git", *args], check=True, capture_output=True).stdout


def private_values() -> list[str]:
    path = pathlib.Path(os.environ.get("STILLDEEP_PUBLISH_DENY") or pathlib.Path.home() / ".stilldeep" / "publish-deny.txt")
    if not path.is_file():
        return []
    lines = (line.strip() for line in path.read_text(encoding="utf-8", errors="replace").splitlines())
    return [line.lower() for line in lines if line and not line.startswith("#")]


def mask(value: str) -> str:
    return "***" if len(value) <= 4 else value[:2] + "..." + value[-1]


def outgoing(local: str, remote: str, remote_name: str) -> list[str]:
    args = ["rev-list", local]
    known = []
    if remote.strip("0") and subprocess.run(["git", "cat-file", "-e", remote + "^{commit}"], capture_output=True).returncode == 0:
        known.append(remote)
    if remote_name and not remote_name.startswith(("http", "git@", "ssh:", "/", ".")) and not re.match(r"^[A-Za-z]:[\\/]", remote_name):
        known.append("--remotes=" + remote_name)
    if known:
        args += ["--not", *known]
    return git(*args).decode().split()


def main() -> int:
    local, remote, remote_name = (sys.argv[1:] + ["", "", ""])[:3]
    private = private_values()
    problems: list[str] = []
    seen: set[str] = set()
    for commit in outgoing(local, remote, remote_name):
        short = commit[:9]
        names = git("log", "-1", "--format=%an%n%cn%n%ae%n%ce", commit).decode("utf-8", "replace").lower()
        message = git("log", "-1", "--format=%B", commit).decode("utf-8", "replace").lower()
        for value in private:
            if value in names:
                problems.append(f"commit {short}: author or committer holds a private value ({mask(value)})")
            if value in message:
                problems.append(f"commit {short}: message holds a private value ({mask(value)})")
        out = git("diff-tree", "--root", "-m", "--no-commit-id", "--no-renames", "-r", "--name-only", "--diff-filter=AMT", "-z", commit)
        for path in out.decode("utf-8", "replace").split("\0"):
            if not path or not ARCHIVE.search(path):
                continue
            blob = git("rev-parse", f"{commit}:{path}").decode().strip()
            if blob in seen:
                continue
            seen.add(blob)
            try:
                archive = zipfile.ZipFile(io.BytesIO(git("cat-file", "blob", blob)))
            except zipfile.BadZipFile:
                problems.append(f"{path}: unreadable archive")
                continue
            for entry in archive.infolist():
                data = archive.read(entry)
                texts = (data.decode("latin-1").lower(), data.decode("utf-8", "replace").lower(),
                         data.decode("utf-16-le", "replace").lower())
                name = entry.filename.lower()
                shown = "<entry>" if any(value in name for value in private) else entry.filename
                for value in private:
                    if value in name:
                        problems.append(f"{path}: entry name holds a private value ({mask(value)})")
                    if any(value in text for text in texts):
                        problems.append(f"{path}!{shown}: private value ({mask(value)})")
                if LOCAL_PATH.search(data) or LOCAL_PATH.search(data.decode("utf-16-le", "replace").encode("latin-1", "replace")):
                    problems.append(f"{path}!{shown}: local build folder inside the package")
    if problems:
        print("Refused (public push): this push carries data that must not be published.", file=sys.stderr)
        for problem in sorted(set(problems)):
            print("  " + problem, file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
