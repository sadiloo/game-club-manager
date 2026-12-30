# Contract — strict money / birthday input validation (S51-03)

Base: operator JSON write APIs on `main` `661d5508`. Success bodies unchanged when input is a valid JSON integer in today’s allowed range (C3).

## Shared error body (HTTP 400)

```json
{
  "error": "<code>",
  "code": "<code>",
  "message": "<locked Persian>"
}
```

Produced via existing `ApiException` → `ApiMiddleware.WriteJsonErrorAsync`.

## C1 / C2 — money (and game-title `playerCount`)

| Condition | HTTP | `code` | `message` |
| --- | --- | --- | --- |
| JSON string (e.g. `"100"`) | 400 | `invalid_money` | `مبلغ را درست وارد کنید.` |
| JSON decimal / non-integer number (e.g. `10.5`) | 400 | `invalid_money` | `مبلغ را درست وارد کنید.` |
| Integer with more than 15 digits | 400 | `invalid_money` | `مبلغ را درست وارد کنید.` |
| Money magnitude > `999999999999999` | 400 | `invalid_money` | `مبلغ را درست وارد کنید.` |

**Side effect:** no persist of the rejected write.

**Routes:** every operator write listed in `plan.md` § Route & field matrix (wallet top-up/correction/gift/opening-balance/debt-floor/gift-cap maxToman, PC rates, game-title rates + `playerCount`, prepaid amount, bill/buffet `payments[].amountToman`, sale `customAmountToman`, catalog `unitPriceToman`, shift open/close cash).

## C4 — birthday settings `PUT /api/operator/members/settings/birthday`

| Condition | HTTP | `code` | `message` |
| --- | --- | --- | --- |
| percent ∉ [0,100] | 400 | `invalid_cap` | `سقف درصد درست نیست. عددی بین ۰ و ۱۰۰ وارد کنید.` |
| windowKind ∉ {exact_day, birth_month, day_window} | 400 | `invalid_policy` | `تنظیم تولد درست نیست. درصد و نوع بازه را بررسی کنید.` |
| windowDays < 1 | 400 | `invalid_window_days` | `تعداد روزهای بازه باید دست‌کم ۱ باشد.` |

**Side effect:** birthday settings row unchanged.

## Non-goals in this contract

- Kiosk endpoints  
- Changing success payload shapes  
- Changing settlement / billing calculation results for valid integers  
- New Persian strings beyond the four locked rows above  
