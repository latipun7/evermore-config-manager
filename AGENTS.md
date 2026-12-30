# Project context

Start with [the session handoff](docs/handoff.md) for the latest verified build, known gaps and next steps. Update it when handing work to a future session.

Read [the product and UX decisions](docs/product-ux.md) before planning or changing application behavior. Use [the architecture notes](docs/architecture.md) for technical context and check current code for implementation status. Keep accepted product decisions up to date as the user revises them.

## Regression testing and TDD

For every feature and bug fix, write a focused failing regression test first.
Verify that it fails for the intended behavior, implement the smallest useful
change, then refactor with tests passing. Keep the test in the repository.
Exercise the real production path with disposable fixtures. Verify both the
displayed text and the decoded data when formatting or serialization changes.
Never write to a player's Mods folder or use private configs as test fixtures.

Follow [the regression guide](tests/README.md). Run the affected tests, the
full smoke suite and the desktop build. Run the navigation suite for UI changes
on an interactive Windows desktop. Explicitly report any untested paths or
manual checks, including the reason when automation is unavailable.
