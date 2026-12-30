# Contract — shift settings show-error-code

## GET `/api/operator/shift/state`

Existing response gains one boolean field (camelCase JSON):

| Field | Type | Meaning |
| --- | --- | --- |
| `showErrorCode` | `boolean` | Current persisted preference; **false** when unset / fresh / after upgrade default |

Other existing fields (`shiftsEnabled`, `multiOperatorEnabled`, `kioskFreeUseIdleMinutes`, `openShift`, …) unchanged.

## PUT `/api/operator/shift/settings`

Request body (JSON) extends existing optional flags:

| Field | Type | Required | Notes |
| --- | --- | --- | --- |
| `shiftsEnabled` | `boolean` \| omit | no | Existing |
| `multiOperatorEnabled` | `boolean` \| omit | no | Existing |
| `showErrorCode` | `boolean` \| omit | no | **New.** When present, persists that value. |

Auth: **Manager or Owner** only; Operator → `403` with existing `forbidden` shape (unchanged codes/messages from S51-02).

Response: includes the three cafe settings booleans/ints currently returned, plus `showErrorCode` reflecting stored value after save (same shape family as today’s `{ shiftsEnabled, multiOperatorEnabled, kioskFreeUseIdleMinutes }`).

## Error responses (C4 — unchanged)

Operator error JSON remains:

```json
{"error":"<code>","code":"<code>","message":"<text>"}
```

Setting ON/OFF must not alter this body. Display formatting is panel-only (`api()`).

## Panel constants

| Constant | Exact string |
| --- | --- |
| `SHOW_CODE_LABEL` | `نمایش کد خطا` |
| `SHOW_CODE_FORMAT` | `message + " (کد: " + code + ")"` |

No helper text beside the checkbox.
