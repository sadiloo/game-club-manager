# Panel login lock r7 — clarify questions

## Resolved (2026-12-08)

### Q1 — Auto-refresh of IP lock list (ui-spec §6.10 / ف۱)
**Ruling:** Client-side polling of `GET /api/operator/panel-login-lock/client-ips` is allowed (open, refresh button, every 30 s, and when a row's remaining time reaches 0). No server push. Not a STOP; implement as ui-spec v1.1.

## Open
*(none)*
