"""Exercise the release checks in a disposable repository."""
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

root = Path(__file__).resolve().parents[1]
check = root / ".github/scripts/ReleaseAuthors.py"


def git(*args):
    subprocess.run(["git", *args], cwd=repo, check=True, capture_output=True)


def commit(author, subject):
    git("-c", "user.name=Fixture", "-c", "user.email=test@example.org",
        "commit", "--no-gpg-sign", "--allow-empty", "--author",
        f"{author} <test@example.org>", "-m", subject)


def validate(*args):
    return subprocess.run([sys.executable, check, *args], cwd=repo,
                          capture_output=True, text=True)


with tempfile.TemporaryDirectory() as folder:
    repo = Path(folder)
    git("init")
    config = repo / "cog.toml"
    shutil.copytree(root / ".cog", repo / ".cog")
    shutil.copy(root / "cog.toml", config)
    commit("Latipun", "feat(ui): first")
    commit("Latif Sulistyo", "feat: second")
    for kind in ("docs", "build", "ci"):
        commit("renovate[bot]", f"{kind}(deps): internal-only {kind}")
    commit("renovate[bot]", "fix(deps): update runtime")
    assert validate("--strict").returncode == 0
    commit("New Contributor", "feat(cli): third")
    warning = validate()
    assert warning.returncode == 0 and "::warning::" in warning.stdout
    assert "New Contributor" in warning.stdout
    assert validate("--strict").returncode == 1
    exceptions = repo / ".cog/plain-authors.txt"
    with exceptions.open("a", encoding="utf-8") as file:
        file.write("\nNew Contributor\n")
    assert validate("--strict").returncode == 0
    shutil.copy(root / ".cog/plain-authors.txt", exceptions)
    git("-c", "tag.gpgSign=false", "tag", "v1.0.0")
    commit("Latipun", "fix: next")
    assert validate("--strict").returncode == 0
    commit("Another Contributor", "feat: new")
    git("-c", "tag.gpgSign=false", "tag", "v1.1.0")
    assert validate("--strict", "--tag", "v1.1.0").returncode == 1
    assert validate("--strict", "--tag", "v1.0.0").returncode == 1
    if "--render" in sys.argv:
        notes = subprocess.check_output(
            ["cog", "changelog", "--at", "v1.0.0", "-t", ".cog/gh-release.tera"],
            cwd=repo, encoding="utf-8")
        assert notes.count("@latipun7") == 2, notes
        assert notes.index("(**cli**)") < notes.index("(**ui**)") < notes.index("second")
        assert "internal-only" not in notes, notes
        assert "update runtime - [renovate[bot]](https://github.com/apps/renovate)" in notes, notes
        assert "@renovate" not in notes
print("Release author checks passed.")
