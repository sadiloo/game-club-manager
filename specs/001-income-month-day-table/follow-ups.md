# income-11a follow-ups (not in r5 scope)

| ID | Topic | Notes |
|----|--------|--------|
| F5 | `MonthlyIncomeAsync` N+1 per working day | One panel click still walks every day in the month inside `OperatorReportingService.cs` (forbidden path); r5 serves summary from `monthly-days` once but does not batch day income. |
| PO-1 | Pending wallet C2C top-ups / back-dating on confirm | Invoice-only pending column unchanged; wallet top-ups and confirm back-dating remain product questions with صادق (see review §3). |