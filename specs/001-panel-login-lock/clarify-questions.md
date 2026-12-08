# Panel login lock r7 — clarify questions (Phase B)

Stop condition: UI spec v1.1 requires auto-refresh of GET client-ips / related GETs; the brief says Ask first when the UI spec needs polling (review F-2: every GET re-applies stored IP thresholds to in-memory policy).

## Q1 — Auto-refresh of IP lock list (ui-spec §6.10 / ف۱)

**Context:** `specs/001-panel-login-lock/ui-spec.md` §6.10 and assumption ف۱ require automatic refresh every **30 seconds**. Brief R1 / Ask-first: if the UI spec requires polling or auto-refresh of these GETs, STOP and ask (F-2: `PanelLoginIpLockSettingsService` re-applies DB thresholds on every GET/list/unlock).

**Options:**

1. **Implement 30s polling as written** in ui-spec §6.10 / ف۱; keep F-2 documented as a follow-up race (GET can re-apply stale thresholds vs concurrent PUT).
2. **Manual refresh only** (button `iplock.refresh` + load on open); defer auto-refresh until F-2 is fixed so GETs do not re-apply policy.
3. **Poll settings less often / list only** — e.g. refresh the list every 30s but do not GET ip-settings on that timer (rule line stays stale until manual refresh or tab open). Still hits F-2 for list GET.

**Recommendation for coordinator:** need بن ruling; agent will not invent.

## Q2 — Placement until page ۱۳ exists (informational, non-blocking if Q1 answered)

**Context:** ui-spec §4.1–4.2 already says: until «تنظیمات کافه» page ۱۳ / tab row exists, put the IP-lock list as a `<section>` inside `#managerPanel` and the three threshold fields inside `#cafeSettings` (same pattern as `mgrFreeIdleRow`). Agent will follow that unless overruled.

**Options:** 1) Follow §4.1–4.2 interim placement as written. 2) Other placement (specify).
