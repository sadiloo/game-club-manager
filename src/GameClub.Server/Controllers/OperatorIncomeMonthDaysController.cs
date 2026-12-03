using GameClub.Server.Operator;
using Microsoft.AspNetCore.Mvc;

namespace GameClub.Server.Controllers;

[ApiController]
[Route("api/operator/reports")]
public sealed class OperatorIncomeMonthDaysController(IncomeMonthDayTable table) : ControllerBase
{
  [HttpGet("income/monthly-days")]
  public Task<IActionResult> MonthlyDays([FromQuery] int year, [FromQuery] int month, CancellationToken ct)
      => OkTask(table.BuildAsync(year, month, ct));

  private static async Task<IActionResult> OkTask(Task<object> task)
      => new OkObjectResult(await task.ConfigureAwait(false));
}