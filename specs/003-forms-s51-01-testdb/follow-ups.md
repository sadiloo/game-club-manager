# FOLLOW-UPS — S51-01 test-DB isolation

Recorded at clarify lock (بن 2026-12-15 16:03). Not in this implement round.

| ID | Source | Item |
| --- | --- | --- |
| FU-1 | Q4 → **C** | `GameClubPrefixedTestDatabase.Dispose` drop-failure catch (log, no rethrow): leave untouched this round; revisit rethrow / fail-loud separately. |
| FU-2 | Q5 → **B** | Docs (outside allow-list) describing required `GAMECLUB_TEST_DATABASE` shape for local/agent runs. Implement round only adds the throw-site comment. |
| FU-3 | noticed | `ShellServerConfigurationTests` fallback string mentioning `gameclub_test_ci` (out of allow-list). |
| FU-4 | noticed | `LiveDatabaseReset.cs` shared-env paths (S51-C1). |
