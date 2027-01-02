"""Check non-merge commit authors since the previous stable release."""
import argparse
from pathlib import Path
import re
import subprocess
import tomllib


def git(*args):
    return subprocess.check_output(["git", *args], encoding="utf-8").splitlines()


parser = argparse.ArgumentParser()
parser.add_argument("--strict", action="store_true")
parser.add_argument("--tag")
args = parser.parse_args()
stable = re.compile(r"v[0-9]+\.[0-9]+\.[0-9]+")
if args.tag and not stable.fullmatch(args.tag):
    parser.error("Expected a stable release tag")

target = f"refs/tags/{args.tag}" if args.tag else "HEAD"
tags = git("tag", "--merged", target, "--sort=-version:refname")
previous = next((t for t in tags if stable.fullmatch(t) and t != args.tag), None)
revision = f"refs/tags/{previous}..{target}" if previous else target
authors = set(git("log", "--no-merges", "--format=%an", revision))
config = tomllib.loads(Path("cog.toml").read_text(encoding="utf-8"))
mapped = {a["signature"] for a in config["changelog"]["authors"] if a["username"].strip()}
exceptions = Path(".cog/plain-authors.txt").read_text(encoding="utf-8").splitlines()
missing = authors.difference(mapped, exceptions)
print(f"Checking release authors in {revision}")
for name in sorted(missing):
    level = "error" if args.strict else "warning"
    safe = name.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")
    print(f"::{level}::Add an author mapping in cog.toml for {safe}")
if missing and args.strict:
    raise SystemExit(1)
