namespace GameClub.Server.Tests;

/// <summary>
/// Documents locked 065 mutants → killer tests (see specs/065-change-my-password/plan.md).
/// Mutants are verified by temporary source edits (apply / run killer / revert); product code has no mutation hooks.
/// </summary>
[Collection("server")]
public sealed class ChangeMyPasswordMutantKillersTests(GameClubWebApplicationFactory factory)
{
    [Fact]
    public async Task M04_self_patch_guard_killed_by_t_api_9()
        => await new ChangeMyPasswordApiTests(factory).T_API_9_manager_patch_self_forbidden_patch_other_ok();

    [Fact]
    public async Task Killer_T_API_3_documents_M01()
        => await new ChangeMyPasswordApiTests(factory).T_API_3_operator_forbidden_pin_unchanged_session_ok();

    [Fact]
    public async Task Killer_T_API_2_documents_M02()
        => await new ChangeMyPasswordApiTests(factory).T_API_2_wrong_current_returns_400_current_pin_invalid_session_stays_valid();

    [Fact]
    public async Task Killer_T_API_7_documents_M03_M06()
        => await new ChangeMyPasswordApiTests(factory).T_API_7_other_session_revoked_current_stays_valid();

    // M-05, M-10, M-GEO-* killers are Playwright (T-UI-2/3/8/10); run via temporary UI source mutants in R-2.

    [Fact]
    public async Task Killer_T_API_12_documents_M07_and_M_LEGACY()
        => await new ChangeMyPasswordApiTests(factory).T_API_12_legacy_four_part_cookie_works_until_epoch_bump();

    [Fact]
    public async Task Killer_T_API_8b_documents_M08_M_RL1()
        => await new ChangeMyPasswordApiTests(factory).T_API_8b_login_locked_after_change_password_account_lock();

    [Fact]
    public async Task Killer_T_API_8c_documents_M_RL2()
        => await new ChangeMyPasswordApiTests(factory).T_API_8c_login_lock_blocks_change_password_even_with_correct_current();

    [Fact]
    public async Task Killer_T_API_11_documents_M09()
        => await new ChangeMyPasswordApiTests(factory).T_API_11_restart_preserves_auth_epoch_and_revokes_old_sessions();

    [Fact]
    public async Task Killer_T_API_13_documents_M_CSRF()
        => await new ChangeMyPasswordApiTests(factory).T_API_13_csrf_cross_site_rejects_forbidden_pin_unchanged();

    [Fact]
    public async Task Killer_T_API_14_documents_M409()
        => await new ChangeMyPasswordApiTests(factory).T_API_14_concurrent_change_one_204_one_409_auth_epoch_plus_one();

    [Fact]
    public async Task Killer_T_API_15_documents_M_AUDIT()
        => await new ChangeMyPasswordApiTests(factory).T_API_15_audit_record_without_pin_substrings();

}
