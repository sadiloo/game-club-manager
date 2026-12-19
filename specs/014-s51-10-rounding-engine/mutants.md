# S51-10 Locked App-Code Mutants (M-01..M-29)

Source: `/workspace/briefs/s51-10/mutants.md` sha256 `ed6d1575558781448028c6c9321c9e65438f59e867391d1bdc10cc87a8e96798` (verbatim criteria in Stage-3 brief).

**Mandatory Stage-3 pipeline fixes folded into implementation:**

| Id | Fix |
| --- | --- |
| **B1** | Unified Allocate balance draws up to `RoundedPayable` (pro-rata lines then rounding delta); when `RoundedPayable < rawBill` (Down), cap draw at `RoundedPayable` |
| **B2** | Wallet-only PO-3 band + `S < RoundedPayable` → draw full `S`, `ShortRemainderToman = RoundedPayable - S` (not `min(tender,S)`); `tender < rawBill` → E24 reject, short/lift = 0 |
| **N1** | `ClassifyMode` empty/all-zero → `CounterOnly` |
| **N2** | Validate `rawBill < 0` / `WalletMinBillToman < 0` even when `Enabled=false`; `StepToman <= 0` only when `Enabled=true` |

## Mutant → killer map (empirical 29/29)

| Mutant | Killer test | Observed failure (clean kill) |
| --- | --- | --- |
| M-01 | `c2_negative_raw_bill_m01` | Assert.Throws: No exception was thrown |
| M-02 | `c2_enabled_false_exact_even_when_step_nonzero_m02_e26` | Assert.Equal Values differ |
| M-03 | `c2_step_zero_when_enabled_invalid_policy_m03` | Assert.Throws: Exception type was not an exact match |
| M-04 | `c2_wallet_min_negative_even_when_disabled_m04_n2` | Assert.Throws: No exception was thrown |
| M-05 | `c2_unknown_direction_m05` | Assert.Throws: No exception was thrown |
| M-06 | `c3_exact_multiple_delta_zero_m06` | Assert.Equal Values differ |
| M-07 | `c3_down_and_nearest_e28_m07_m08` | Assert.Equal Values differ |
| M-08 | `c3_down_and_nearest_e28_m07_m08` | Assert.Equal Values differ |
| M-09 | `c3_nearest_odd_step_m09` | Assert.Equal Values differ |
| M-10 | `c2_overflow_up_m10` | Assert.Throws: No exception was thrown |
| M-11 | `c4_counter_only_below_wallet_min_still_rounds_m11_e2` | Assert.Equal Values differ |
| M-12 | `c5_balance_only_apply_to_wallet_false_exact_m12_e13` | Assert.Equal Values differ |
| M-13 | `c5_balance_equal_wallet_min_rounds_m13_e9` | Assert.Equal Values differ |
| M-14 | `c5_dynamic_wallet_min_not_hardcoded_m14_e11_e12` | Assert.Equal Values differ |
| M-15 | `c6_mixed_under_wallet_min_exact_m15_e17_e18_q2` | Assert.Equal Values differ |
| M-16 | `c6_mixed_equal_wallet_min_rounds_m16_e20` | Assert.Equal Values differ |
| M-17 | `c6_mixed_ignores_apply_to_wallet_false_m17_e16` | Assert.Equal Values differ |
| M-18 | `classify_pc_balance_is_balance_only_m18` | Assert.Equal Values differ |
| M-19 | `classify_mode_positive_tenders_and_zeros_n1_c10_m19` | Assert.Equal Values differ |
| M-20 | `e15_e16_mixed_whole_bill_once_m20` | Failed (IsValid/Payable 150_001 path) |
| M-21 | `e4_e5_full_wallet_rounds_m21` | Assert.True Failure |
| M-22 | `m22_down_caps_wallet_draw_at_rounded_payable` | Assert.Equal Values differ |
| M-23 | `e22_e23_po3_wallet_only_lift_m23` | Failed (lift path) |
| M-24 | `e24_tender_below_raw_not_lifted_m24` | Assert.False Failure |
| M-25 | `m25_pc_balance_only_does_not_po3_lift_q6` | Assert.False Failure |
| M-26 | `e25_short_balance_draws_full_spendable_m26_b2` | Assert.Equal Values differ |
| M-27 | `m27_q8_debt_room_enables_lift` | Failed (lift vs short) |
| M-28 | `m28_rejected_carries_rounded_payable_c9` | Assert.Equal Values differ |
| M-29 | `m29_unified_collect_propagates_payable_when_invalid` | Assert.Equal Values differ |

**Result:** 29/29 KILLED. Survivors: 0.
