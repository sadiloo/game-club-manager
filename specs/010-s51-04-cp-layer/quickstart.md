# Quickstart — S51-04 (after implement approval)

1. Read `spec.md` § GO criteria (C1–C17) + § Clarifications (Q1–Q15).
2. Read `plan.md` allow-list and test matrix — change **only** those paths.
3. TDD: add failing jsdom / Playwright tests from the matrix → implement `cp-layer.js` → wire `app.js` flows → update F4 E2E Dialog tests.
4. Verify with `scripts/agent/build.sh` + targeted `scripts/agent/test.sh` filters, then `scripts/agent/test.sh all` (net10.0 on Linux).
5. Do not edit `package.json` / server product C# / money forms.
)
