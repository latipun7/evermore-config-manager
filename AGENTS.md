# Working on Evermore Config Manager

- Start with Git status, recent commits, current code and tests. Keep session
  handoffs, personal notes, development logs and temporary reports outside
  the repository. Preserve unrelated working-tree changes.
- Read [Product, UI and UX](docs/product-ui-ux.md) before changing behavior.
  It records design decisions and separates shipped features from future work.
  Use [Architecture](docs/architecture.md) for boundaries and data flows.
  Check implementation and tests before describing something as shipped.
- Write code, comments, UI text, documentation and commit messages in English.
  Update affected guides and design decisions in the same change. Keep the
  release version in Directory.Build.props. Never publish or upload implicitly.

## Regression testing

For each feature or fix, start with a focused failing regression test. Verify
the intended failure, implement the smallest useful change, then refactor
with tests passing. Keep the test. Exercise production paths with disposable
fixtures. For formatting and serialization, verify displayed text and decoded
data. Never write to a player's Mods folder or use private configs as fixtures.
Use synthetic data for screenshots.

Follow the [regression guide](tests/README.md). Run affected tests, the full
smoke suite and the desktop build for code changes. Run navigation tests on
an interactive Windows desktop for UI changes. Test packaging changes against
the generated package. Report skipped checks and manual coverage gaps.

For documentation-only changes, check links, examples, UI labels, referenced
assets and `git diff --check`. A build is only needed if the change affects
generated output or executable behavior.
