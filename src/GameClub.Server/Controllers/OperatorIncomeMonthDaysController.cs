using GameClub.Server.Data;
using GameClub.Server.Operator;
using Microsoft.AspNetCore.Mvc;

namespace GameClub.Server.Controllers;

[ApiController]
[Route("api/operator/reports")]
public sealed class OperatorIncomeMonthDaysController(OperatorReportingService reports, AppDbContext db) : ControllerBase
{
  private readonly IncomeMonthDayTable _table = new(reports, new IncomeMonthDayPending(db));

  [HttpGet("income/monthly-days")]
  public Task<IActionResult> MonthlyDays([FromQuery] int year, [FromQuery] int month, CancellationToken ct)
      => OkTask(_table.BuildAsync(year, month, ct));

  private static async Task<IActionResult> OkTask(Task<object> task)
      => new OkObjectResult(await task.ConfigureAwait(false));
}