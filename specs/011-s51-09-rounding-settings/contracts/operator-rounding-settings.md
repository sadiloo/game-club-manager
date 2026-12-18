# Contract — operator rounding settings

Base path: `/api/operator/settings/rounding`  
Auth middleware: unauthenticated → **401** plain text `Operator login required.` (`OperatorMiddleware.cs:57–58`).

## GET `/api/operator/settings/rounding`

**Who:** any authenticated operator (`Owner` / `Manager` / `Operator`) (Q4 A).

**200** JSON body (all six fields):

```json
{
  "enabled": true,
  "stepToman": 5000,
  "direction": "Up",
  "applyToWallet": true,
  "walletMinBillToman": 5000,
  "allowWalletShortBalanceDebt": true
}
```

Types: booleans are JSON booleans; money fields are JSON integers; `direction` is a string. Fresh/upgrade defaults match C1/Q1.

## PUT `/api/operator/settings/rounding`

**Who:** `Manager` or `Owner` only.  
**Operator** → **403**:

```json
{
  "error": "forbidden",
  "code": "forbidden",
  "message": "شما اجازهٔ این کار را ندارید."
}
```

Nothing stored; no audit row (C4).

**Body:** full replace; **all six** properties required (Q6 A). Example:

```json
{
  "enabled": true,
  "stepToman": 5000,
  "direction": "up",
  "applyToWallet": true,
  "walletMinBillToman": 0,
  "allowWalletShortBalanceDebt": true
}
```

- `direction` input is case-insensitive `Up`/`Down`; stored and returned as canonical `"Up"` / `"Down"` (Q15 B).
- `walletMinBillToman` may be `0` (Q7 A); must be `<= MaxToman`.
- `stepToman` must be `>= 1` and `<= MaxToman`.

**200:** same six-field shape as GET, reflecting stored values.  
**No-op** (identical normalized values): **200** with current settings; **zero** audit rows (Q9 A).  
**Changing save:** **200** + exactly one `audit_log` row `action = "rounding.settings"`, `DetailsJson = { before, after }` (all six fields), `ActorUserId` set (Q14 A / C8).

## 400 rejects (shape always `{error,code,message}`)

| Situation | `code` | `message` |
| --- | --- | --- |
| Bad money/bool JSON kind, missing field, WalletMinBill &lt; 0 or &gt; MaxToman, step &gt; MaxToman via strict parse | `invalid_money` | `مبلغ را درست وارد کنید.` |
| `stepToman` ≤ 0, or direction not Up/Down | `invalid_rounding` | `گام گرد کردن باید بیشتر از صفر باشد.` |

No invented Persian (Q8 A). Malformed / wrong-typed body must not return ASP.NET problem+json.

## Out of this contract

- `PUT /api/rates` unchanged (Q11 A).
- No `Scope` field (Q5 A).
- No `stale_rounding_preview` (Q16 A).
- No panel UI (S51-14).
