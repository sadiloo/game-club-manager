# Stage 3 RED evidence (base `8817b74fa4b80faac0e60fec2702bef6c01aef2b`)

Console marker: `STAGE3_RED_BASE_UNIT_TESTS`

Detached worktree at base with **tests only** (no GREEN `Try*` / tray guards). Build fails until product code lands:

```
STAGE3_RED_BASE_UNIT_TESTS
/tmp/gcm-red-base/tests/GameClub.Shell.Tests/AutostartRegistryFailureTests.cs(18,31): error CS0117: 'AutostartRegistry' does not contain a definition for 'TryEnsureDefaultOn'
/tmp/gcm-red-base/tests/GameClub.Shell.Tests/AutostartRegistryFailureTests.cs(36,40): error CS0117: 'AutostartRegistry' does not contain a definition for 'TryGetEnabledState'
/tmp/gcm-red-base/tests/GameClub.Shell.Tests/AutostartRegistryFailureTests.cs(64,44): error CS0117: 'AutostartRegistry' does not contain a definition for 'TrySetEnabled'
/tmp/gcm-red-base/tests/GameClub.Shell.Tests/AutostartRegistryMatrixTests.cs(29,44): error CS0117: 'AutostartRegistry' does not contain a definition for 'TryGetEnabledState'
/tmp/gcm-red-base/tests/GameClub.Shell.Tests/AutostartRegistryMatrixTests.cs(89,31): error CS0117: 'AutostartRegistry' does not contain a definition for 'TryEnsureDefaultOn'
```

Windows integration tests `ShellAutostartFailureTests` (T1.2, T1.2b, T1.5–T1.8, T1.10) require GREEN `TrayHostForTests`, `TryEnsureDefaultOn`, and `TrySave` — **FAIL on base** with missing API / unguarded `EnsureDefaultOn` at load (`MainWindow.xaml.cs:148` per plan BL-1).
