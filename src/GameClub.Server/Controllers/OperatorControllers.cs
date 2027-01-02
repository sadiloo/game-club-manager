using GameClub.Billing;
using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using GameClub.Server.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Controllers;

[ApiController]
[Route("api/operator/auth")]
public sealed class OperatorAuthController(
    OperatorAuthService auth,
    OperatorChangePasswordService changePassword) : ControllerBase
{
    public sealed record LoginRequest(string Username, string Pin);

    public sealed record ChangePasswordRequest(string CurrentPin, string NewPin);

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest body, CancellationToken ct)
    {
        var user = await auth.LoginAsync(body.Username, body.Pin, HttpContext.Connection.RemoteIpAddress, ct);
        var issued = auth.IssueSession(user.Id, user.AuthEpoch);
        Response.Cookies.Append(
            OperatorSessionMiddleware.CookieName,
            issued.Token,
            new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Path = "/",
                MaxAge = issued.Lifetime,
            });
        return Ok(new { user.Id, user.Username, role = user.Role.ToString() });
    }

    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest body, CancellationToken ct)
    {
        var issued = await changePassword.ChangeOwnPinAsync(body.CurrentPin, body.NewPin, ct);
        Response.Headers.CacheControl = "no-store";

        Response.Cookies.Append(
            OperatorSessionMiddleware.CookieName,
            issued.Token,
            new CookieOptions
            {
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Path = "/",
                MaxAge = issued.Lifetime,
            });
        return NoContent();
    }

    [HttpPost("logout")]
    public IActionResult Logout()
    {
        Request.Cookies.TryGetValue(OperatorSessionMiddleware.CookieName, out var token);
        auth.RevokePresentedToken(token);
        Response.Cookies.Delete(
            OperatorSessionMiddleware.CookieName,
            new CookieOptions { Path = "/", HttpOnly = true, SameSite = SameSiteMode.Lax });
        return NoContent();
    }
}

[ApiController]
[Route("api/operator")]
public sealed class OperatorPanelController(
    OperatorGridService grid,
    OperatorBillService bills,
    OperatorInvoiceService invoices,
    ManualSettleQueueService manualSettleQueue,
    SessionService sessions,
    StationService stations,
    DestinationCardService destinationCards,
    OperatorUserService users,
    OperatorCatalogService catalog,
    OperatorBuffetSaleService buffetSales,
    OperatorCustomerService customers,
    OperatorPrepaidService prepaid,
    PanelLoginLockAdminService panelLoginLock,
    OperatorContext context) : ControllerBase
{
    [HttpGet("grid")]
    public async Task<IActionResult> Grid(CancellationToken ct) => Ok(await grid.GetGridAsync(ct));

    [HttpGet("customers/search")]
    public async Task<IActionResult> SearchCustomers([FromQuery] string? q, CancellationToken ct)
        => Ok(await customers.SearchAsync(q, ct));

    public sealed record CreateCustomerRequest(
        string Name,
        string Mobile,
        string? MembershipCode,
        Guid? LinkSessionId,
        Guid? LinkOpenSaleId);

    [HttpPost("customers")]
    public async Task<IActionResult> CreateCustomer(CreateCustomerRequest body, CancellationToken ct)
    {
        var created = await customers.CreateAsync(
            body.Name,
            body.Mobile,
            body.MembershipCode,
            body.LinkSessionId,
            body.LinkOpenSaleId,
            ct);
        return Created($"/api/operator/customers/{created.Id}", created);
    }

    public sealed record LinkCustomerRequest(Guid? CustomerId);

    [HttpPut("sessions/{sessionId:guid}/customer")]
    public async Task<IActionResult> LinkSessionCustomer(Guid sessionId, LinkCustomerRequest body, CancellationToken ct)
    {
        if (body.CustomerId is Guid customerId)
        {
            return Ok(await customers.LinkSessionAsync(sessionId, customerId, ct));
        }

        await customers.ClearSessionLinkAsync(sessionId, ct);
        return NoContent();
    }

    [HttpPut("buffet-only/{openSaleId:guid}/customer")]
    public async Task<IActionResult> LinkBuffetCustomer(Guid openSaleId, LinkCustomerRequest body, CancellationToken ct)
    {
        if (body.CustomerId is Guid customerId)
        {
            return Ok(await customers.LinkOpenSaleAsync(openSaleId, customerId, ct));
        }

        await customers.ClearOpenSaleLinkAsync(openSaleId, ct);
        return NoContent();
    }

    [HttpPut("customers/{customerId:guid}")]
    public IActionResult UpdateCustomer(Guid customerId)
        => StatusCode(StatusCodes.Status403Forbidden, new { code = "forbidden", message = "Customer profile edit is not available." });

    public sealed record ConsoleStartBody(int? GameTitleId, int? PlayerCount, string? Mode, bool? IsOnline);

    [HttpPost("stations/{stationId}/start")]
    public async Task<IActionResult> StartStation(string stationId, ConsoleStartBody? body, CancellationToken ct)
    {
        var station = await stations.GetAsync(stationId, ct);
        var mode = ResolveOperatorStartMode(station, body);
        var players = station.Group?.Kind == StationKind.Pc
            ? station.DefaultPlayerCount
            : body?.PlayerCount ?? station.DefaultPlayerCount;
        var session = await sessions.StartAsync(
            station.Id,
            players,
            mode,
            null,
            body?.GameTitleId,
            ct);
        return Created($"/api/sessions/{session.Id}", new
        {
            session.Id,
            session.StationId,
            session.Status,
            rowVersion = session.RowVersion,
            currentGameTitleId = session.CurrentGameTitleId,
            playerCount = session.PlayerCount,
            mode = session.Mode.ToString(),
        });
    }

    private static PlayMode ResolveOperatorStartMode(StationEntity station, ConsoleStartBody? body)
    {
        if (station.Group?.Kind == StationKind.Pc)
        {
            return PlayMode.Online;
        }

        if (body?.IsOnline is bool online)
        {
            return online ? PlayMode.Online : PlayMode.Offline;
        }

        if (!string.IsNullOrWhiteSpace(body?.Mode) && Enum.TryParse<PlayMode>(body.Mode, true, out var parsed))
        {
            return parsed;
        }

        return station.DefaultPlayMode;
    }

    public sealed record GameChangeBody(int? GameTitleId, uint ExpectedVersion, Guid CommandId);

    [HttpPost("sessions/{sessionId:guid}/game")]
    public async Task<IActionResult> ChangeGame(Guid sessionId, GameChangeBody body, CancellationToken ct)
    {
        var result = await sessions.ChangeGameAsync(sessionId, body.GameTitleId, body.ExpectedVersion, body.CommandId, ct);
        return Ok(new
        {
            sessionId = result.SessionId,
            currentGameTitleId = result.CurrentGameTitleId,
            rowVersion = result.RowVersion,
        });
    }

    public sealed record InternetChangeBody(bool On, uint? ExpectedVersion, Guid CommandId);

    [HttpPost("sessions/{sessionId:guid}/internet")]
    public async Task<IActionResult> ChangeInternet(Guid sessionId, InternetChangeBody body, CancellationToken ct)
    {
        var result = await sessions.ChangeInternetAsync(sessionId, body.On, body.ExpectedVersion, body.CommandId, ct);
        return Ok(new
        {
            sessionId = result.SessionId,
            internetOn = result.InternetOn,
            rowVersion = result.RowVersion,
            hourlyToman = result.HourlyToman,
            desiredVersion = result.DesiredVersion,
            pending = result.Pending,
            kioskConnected = result.KioskConnected,
            nextBand = result.NextBand,
        });
    }

    [HttpPatch("stations/{stationId}/defaults")]
    public async Task<IActionResult> UpdateDefaults(string stationId, UpdateDefaultsRequest body, CancellationToken ct)
    {
        var station = await stations.UpdateDefaultsAsync(stationId, body.PlayerCount, body.Mode, ct);
        return Ok(new { station.Id, station.DefaultPlayerCount, mode = station.DefaultPlayMode.ToString() });
    }

    public sealed record UpdateDefaultsRequest(int? PlayerCount, string? Mode);

    [HttpPost("sessions/{sessionId:guid}/bill/open")]
    public async Task<IActionResult> OpenBill(Guid sessionId, CancellationToken ct)
    {
        var bill = await bills.OpenConsoleBillAsync(sessionId, ct);
        return Ok(await BillResponseAsync(sessionId, bill, ct));
    }

    [HttpGet("sessions/{sessionId:guid}/bill")]
    public async Task<IActionResult> GetBill(Guid sessionId, CancellationToken ct)
        => Ok(await bills.GetBillDetailAsync(sessionId, ct));

    [HttpGet("sessions/{sessionId:guid}/close-settle-preview")]
    public async Task<IActionResult> CloseSettlePreview(Guid sessionId, CancellationToken ct)
        => Ok(await bills.PreviewCloseSettleCollectibleAsync(sessionId, ct));

    [HttpPost("sessions/{sessionId:guid}/bill/preview")]
    public async Task<IActionResult> PreviewBill(Guid sessionId, ConfirmRequest body, CancellationToken ct)
        => Ok(await bills.PreviewBillAsync(sessionId, body.Payments, ct));

    [HttpPost("sessions/{sessionId:guid}/pause")]
    public async Task<IActionResult> PauseSession(Guid sessionId, CancellationToken ct)
    {
        await sessions.PauseAsync(sessionId, ct);
        return NoContent();
    }

    [HttpPost("sessions/{sessionId:guid}/resume")]
    public async Task<IActionResult> ResumeSession(Guid sessionId, CancellationToken ct)
    {
        await sessions.ResumeAsync(sessionId, ct);
        return NoContent();
    }

    public sealed record PlayerCountBody(int PlayerCount);

    [HttpPatch("sessions/{sessionId:guid}/player-count")]
    public async Task<IActionResult> ChangePlayerCount(Guid sessionId, PlayerCountBody body, CancellationToken ct)
    {
        await sessions.ChangePlayerCountAsync(sessionId, body.PlayerCount, ct);
        return NoContent();
    }

    public sealed record TransferBody(string TargetStationId, bool MarkSourceBroken, uint? ExpectedVersion, Guid CommandId);

    [HttpPost("sessions/{sessionId:guid}/transfer")]
    public async Task<IActionResult> TransferSession(Guid sessionId, TransferBody body, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(body.TargetStationId))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "target_required", "Target station is required.");
        }

        if (body.CommandId == Guid.Empty)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, "command_required", "Command id is required.");
        }

        var result = await sessions.TransferAsync(
            sessionId,
            body.TargetStationId,
            body.MarkSourceBroken,
            body.ExpectedVersion,
            body.CommandId,
            ct);
        return Ok(new
        {
            sessionId = result.SessionId,
            stationId = result.StationId,
            status = result.Status.ToString(),
            rowVersion = result.RowVersion,
        });
    }

    [HttpPost("sessions/{sessionId:guid}/bill/cancel")]
    public async Task<IActionResult> CancelBill(Guid sessionId, CancellationToken ct)
    {
        await bills.CancelConsoleBillAsync(sessionId, ct);
        return NoContent();
    }

    public sealed record SurchargeRequest(string? Reason);

    [HttpPost("sessions/{sessionId:guid}/bill/surcharge")]
    public async Task<IActionResult> Surcharge(Guid sessionId, SurchargeRequest body, CancellationToken ct)
    {
        await bills.AddSurchargeAsync(sessionId, body.Reason, ct);
        return Ok(await bills.GetBillDetailAsync(sessionId, ct));
    }

    public sealed record ConfirmRequest(
        IReadOnlyList<OperatorBillService.PaymentWire> Payments,
        string? PreviewToken = null,
        bool SettleShortRemainderAsDebt = false);

    public sealed record PrepaidDurationBody(int Minutes);

    [HttpPost("sessions/{sessionId:guid}/prepaid/duration")]
    public async Task<IActionResult> PrepaidDuration(Guid sessionId, PrepaidDurationBody body, CancellationToken ct)
        => Ok(await prepaid.StartDurationAsync(sessionId, body.Minutes, ct));

    public sealed record PrepaidAmountBody(System.Text.Json.JsonElement AmountToman);

    [HttpPost("sessions/{sessionId:guid}/prepaid/amount")]
    public async Task<IActionResult> PrepaidAmount(Guid sessionId, PrepaidAmountBody body, CancellationToken ct)
        => Ok(await prepaid.StartAmountAsync(sessionId, body.AmountToman, ct));

    [HttpGet("sessions/{sessionId:guid}/prepaid")]
    public async Task<IActionResult> PrepaidStatus(Guid sessionId, CancellationToken ct)
        => Ok(await prepaid.GetStatusAsync(sessionId, ct));

    [HttpPost("sessions/{sessionId:guid}/prepaid/dismiss-alert")]
    public async Task<IActionResult> DismissPrepaidAlert(Guid sessionId, CancellationToken ct)
    {
        await prepaid.MarkEndAlertSentAsync(sessionId, ct);
        return NoContent();
    }

    [HttpPost("sessions/{sessionId:guid}/bill/confirm")]
    public async Task<IActionResult> ConfirmBill(Guid sessionId, ConfirmRequest body, CancellationToken ct)
    {
        var (invoice, changeToman) = await bills.ConfirmBillAsync(
            sessionId,
            body.Payments,
            body.PreviewToken,
            body.SettleShortRemainderAsDebt,
            ct);
        return Ok(new
        {
            invoice.Number,
            unroundedPayableToman = invoice.UnroundedPayableToman,
            roundingToman = invoice.RoundingToman,
            collectibleToman = invoice.CollectibleToman,
            changeToman,
            surchargeToman = invoice.SurchargeToman,
            billedToUtc = invoice.BilledToUtc,
            status = invoice.Status,
        });
    }

    [HttpGet("manual-settle-queue")]
    public async Task<IActionResult> ManualSettleQueue(CancellationToken ct)
    {
        manualSettleQueue.EnsureMayResolve();
        return Ok(await manualSettleQueue.ListAsync(ct));
    }

    [HttpPost("sessions/{sessionId:guid}/manual-settle")]
    public async Task<IActionResult> ResolveManualSettle(Guid sessionId, SessionsController.ManualSettleRequest body, CancellationToken ct)
    {
        manualSettleQueue.EnsureMayResolve();
        var pending = await sessions.ResolveManualSettleAsync(sessionId, body.EndAt, ct);
        return Ok(await bills.GetBillDetailAsync(sessionId, ct));
    }

    [HttpGet("invoices/{number:long}")]
    public async Task<IActionResult> GetInvoice(long number, CancellationToken ct)
    {
        var invoice = await invoices.GetAsync(number, ct);
        await using var scope = HttpContext.RequestServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<Data.AppDbContext>();
        var timeLines = await db.InvoiceTimeLines.AsNoTracking()
            .Where(t => t.InvoiceId == invoice.Id)
            .OrderBy(t => t.Id)
            .Select(t => new { t.Description, t.AmountToman, gameTitleName = t.GameTitleNameSnapshot })
            .ToListAsync(ct);
        var catalogItemIds = await db.InvoiceCatalogLines.AsNoTracking()
            .Where(l => l.InvoiceId == invoice.Id)
            .Select(l => l.CatalogItemId)
            .ToListAsync(ct);
        var hasStockedBuffetLines = catalogItemIds.Count > 0 && await db.CatalogItems.AsNoTracking()
            .AnyAsync(i => catalogItemIds.Contains(i.Id) && i.Kind == CatalogProductKind.Stocked, ct);
        return Ok(new
        {
            invoice.Number,
            closeRecordId = invoice.CloseRecordId,
            hasStockedBuffetLines,
            customerId = invoice.CustomerId,
            linkedCustomer = invoice.Customer is null
                ? null
                : new
                {
                    invoice.Customer.Id,
                    invoice.Customer.Name,
                    invoice.Customer.Mobile,
                    membershipCode = invoice.Customer.MembershipCode,
                },
            invoice.TimeGrossToman,
            invoice.BuffetGrossToman,
            invoice.ServicesGrossToman,
            invoice.DiscountToman,
            invoice.LevelDiscountToman,
            invoice.BirthdayDiscountToman,
            invoice.UnroundedPayableToman,
            invoice.RoundingToman,
            invoice.CollectibleToman,
            invoice.SurchargeToman,
            writeOffToman = invoice.WriteOffToman,
            invoice.Status,
            invoice.VoidReason,
            invoice.BilledToUtc,
            readOnly = context.Role == UserRole.Operator,
            payments = invoice.PaymentLines.Select(p => new
            {
                p.Id,
                method = p.Method.ToString(),
                p.AmountToman,
                p.DestinationCardId,
                p.Reference,
                status = p.ConfirmationStatus.ToString(),
            }),
            timeLines,
        });
    }

    [HttpPost("invoices/{number:long}/void")]
    public async Task<IActionResult> VoidInvoice(long number, VoidRequest body, CancellationToken ct)
    {
        await invoices.VoidAsync(number, body.Reason, body.RestockBuffet, ct);
        return NoContent();
    }

    public sealed record InvoiceNoteRequest(string? Note);

    [HttpPut("invoices/{number:long}/note")]
    public async Task<IActionResult> InvoiceNote(long number, InvoiceNoteRequest body, CancellationToken ct)
    {
        await invoices.SetOperatorNoteAsync(number, body.Note, ct);
        return NoContent();
    }

    public sealed record VoidRequest(string? Reason, bool? RestockBuffet);

    [HttpPost("payments/{paymentLineId:long}/confirm")]
    public async Task<IActionResult> ConfirmPayment(long paymentLineId, CancellationToken ct)
    {
        await invoices.ConfirmCardToCardAsync(paymentLineId, ct);
        return NoContent();
    }

    [HttpPost("payments/{paymentLineId:long}/reject")]
    public async Task<IActionResult> RejectPayment(long paymentLineId, CancellationToken ct)
    {
        await invoices.RejectCardToCardAsync(paymentLineId, ct);
        return NoContent();
    }

    [HttpGet("payments/pending-card-to-card")]
    public async Task<IActionResult> PendingCardToCardPayments(CancellationToken ct)
        => Ok(await invoices.ListPendingCardToCardAsync(ct));

    [HttpGet("catalog")]
    public async Task<IActionResult> Catalog([FromQuery] bool includeInactive, CancellationToken ct)
    {
        if (includeInactive)
        {
            catalog.EnsureMayEditCatalog();
        }

        return Ok(await catalog.ListCatalogAsync(includeInactive, ct));
    }

    [HttpGet("catalog/low-stock")]
    public async Task<IActionResult> LowStock(CancellationToken ct) => Ok(await catalog.LowStockAsync(ct));

    [HttpPut("catalog/items/{id}")]
    public async Task<IActionResult> PutCatalogItem(string id, PutCatalogItemRequest body, CancellationToken ct)
    {
        var item = await catalog.UpsertItemAsync(
            new OperatorCatalogService.CatalogItemInput(
                id,
                body.CategoryId,
                body.Name,
                body.Kind,
                OperatorCatalogService.ParseCatalogPrice(body.UnitPriceToman),
                body.StockQuantity,
                body.LowStockWarningThreshold,
                body.Reactivate),
            ct);
        return Ok(new { item.Id, item.Name, kind = item.Kind.ToString(), unitPriceToman = item.Kind == CatalogProductKind.ServiceCustom ? (long?)null : item.UnitPriceToman, item.StockQuantity, item.LowStockWarningThreshold });
    }

    public sealed record PutCatalogItemRequest(
        string CategoryId,
        string Name,
        string Kind,
        System.Text.Json.JsonElement UnitPriceToman,
        int? StockQuantity,
        int? LowStockWarningThreshold,
        bool? Reactivate = null);

    [HttpPost("catalog/items/{id}/stock-adjust")]
    public async Task<IActionResult> AdjustStock(string id, StockAdjustRequest body, CancellationToken ct)
    {
        await catalog.AdjustStockAsync(id, body.Delta, body.Reason, ct);
        return NoContent();
    }

    public sealed record StockAdjustRequest(int Delta, string? Reason);

    [HttpGet("sessions/{sessionId:guid}/sale")]
    public async Task<IActionResult> GetSessionSale(Guid sessionId, CancellationToken ct)
        => Ok(await buffetSales.GetSessionSaleAsync(sessionId, ct));

    public sealed record SaleLineRequest(string CatalogItemId, System.Text.Json.JsonElement? CustomAmountToman);

    [HttpPost("sessions/{sessionId:guid}/sale/lines")]
    public async Task<IActionResult> AddSessionSaleLine(Guid sessionId, SaleLineRequest body, CancellationToken ct)
        => Ok(await buffetSales.AddLineToSessionAsync(sessionId, body.CatalogItemId, body.CustomAmountToman, ct));

    [HttpDelete("sessions/{sessionId:guid}/sale/lines/{lineId:long}")]
    public async Task<IActionResult> RemoveSessionSaleLine(Guid sessionId, long lineId, CancellationToken ct)
        => Ok(await buffetSales.RemoveLineFromSessionAsync(sessionId, lineId, ct));

    [HttpPost("buffet-only/start")]
    public async Task<IActionResult> StartBuffetOnly(CancellationToken ct)
    {
        var sale = await buffetSales.StartBuffetOnlyAsync(ct);
        return Ok(new { openSaleId = sale.Id });
    }

    [HttpGet("buffet-only/{openSaleId:guid}")]
    public async Task<IActionResult> GetBuffetOnly(Guid openSaleId, CancellationToken ct)
        => Ok(await buffetSales.GetBuffetOnlyBillAsync(openSaleId, ct));

    [HttpPost("buffet-only/{openSaleId:guid}/lines")]
    public async Task<IActionResult> AddBuffetOnlyLine(Guid openSaleId, SaleLineRequest body, CancellationToken ct)
        => Ok(await buffetSales.AddLineToOpenSaleAsync(openSaleId, body.CatalogItemId, body.CustomAmountToman, ct));

    [HttpDelete("buffet-only/{openSaleId:guid}/lines/{lineId:long}")]
    public async Task<IActionResult> RemoveBuffetOnlyLine(Guid openSaleId, long lineId, CancellationToken ct)
        => Ok(await buffetSales.RemoveLineFromOpenSaleAsync(openSaleId, lineId, ct));

    [HttpPost("buffet-only/{openSaleId:guid}/bill/preview")]
    public async Task<IActionResult> PreviewBuffetOnlyBill(Guid openSaleId, ConfirmRequest body, CancellationToken ct)
        => Ok(await buffetSales.PreviewBuffetOnlyBillAsync(openSaleId, body.Payments, ct));

    [HttpPost("buffet-only/{openSaleId:guid}/checkout")]
    public async Task<IActionResult> CheckoutBuffetOnly(Guid openSaleId, CancellationToken ct)
    {
        var bill = await buffetSales.CheckoutBuffetOnlyAsync(openSaleId, ct);
        return Ok(new
        {
            openSaleId,
            unroundedPayableToman = bill.UnroundedPayableToman,
            roundingToman = bill.RoundingToman,
            collectibleToman = bill.CollectibleToman,
            timeGrossToman = bill.TimeGrossToman,
            buffetGrossToman = bill.BuffetGrossToman,
            servicesGrossToman = bill.ServicesGrossToman,
        });
    }

    [HttpPost("buffet-only/{openSaleId:guid}/confirm")]
    public async Task<IActionResult> ConfirmBuffetOnly(Guid openSaleId, ConfirmRequest body, CancellationToken ct)
    {
        var (invoice, changeToman) = await buffetSales.ConfirmBuffetOnlyAsync(
            openSaleId,
            body.Payments,
            body.PreviewToken,
            body.SettleShortRemainderAsDebt,
            ct);
        return Ok(new
        {
            invoice.Number,
            invoice.TimeGrossToman,
            invoice.BuffetGrossToman,
            invoice.ServicesGrossToman,
            unroundedPayableToman = invoice.UnroundedPayableToman,
            roundingToman = invoice.RoundingToman,
            collectibleToman = invoice.CollectibleToman,
            changeToman,
            status = invoice.Status,
        });
    }

    [HttpGet("destination-cards")]
    public async Task<IActionResult> DestinationCards(CancellationToken ct) => Ok(await destinationCards.ListAsync(ct));

    [HttpPut("destination-cards/{id}")]
    public async Task<IActionResult> PutDestinationCard(string id, PutCardRequest body, CancellationToken ct)
    {
        var card = await destinationCards.UpsertAsync(id, body.Label, ct);
        return Ok(new { card.Id, card.Label });
    }

    public sealed record PutCardRequest(string Label);

    [HttpGet("users")]
    public async Task<IActionResult> ListUsers(CancellationToken ct)
    {
        var entities = await users.ListAsync(ct);
        var rows = users.ListWithLockState(entities);
        var activeById = entities.ToDictionary(u => u.Id, u => u.IsActive);
        return Ok(rows.Select(u => new
        {
            u.Id,
            u.Username,
            role = u.Role.ToString(),
            isActive = activeById.GetValueOrDefault(u.Id, true),
            isLocked = u.IsLocked,
            lockedUntilUtc = u.LockedUntilUtc,
        }));
    }

    [HttpPost("users/{id:guid}/unlock")]
    public async Task<IActionResult> UnlockUser(Guid id, CancellationToken ct)
    {
        await users.UnlockAsync(id, ct);
        return NoContent();
    }

    [HttpGet("panel-login-lock/client-ips")]
    public async Task<IActionResult> ListLockedClientIps(CancellationToken ct)
    {
        var rows = await panelLoginLock.ListLockedClientIpsAsync(
            HttpContext.Connection.RemoteIpAddress,
            ct);
        return Ok(rows.Select(r => new
        {
            clientIp = r.ClientIp,
            failureCount = r.FailureCount,
            lockedUntilUtc = r.LockedUntilUtc,
            retryAfterSeconds = r.RetryAfterSeconds,
            isCurrentClient = r.IsCurrentClient,
        }));
    }

    public sealed record UnlockClientIpRequest(string ClientIp);

    [HttpPost("panel-login-lock/client-ips/unlock")]
    public async Task<IActionResult> UnlockClientIp(UnlockClientIpRequest body, CancellationToken ct)
    {
        await panelLoginLock.UnlockClientIpAsync(body.ClientIp, ct);
        return NoContent();
    }

    [HttpGet("panel-login-lock/ip-settings")]
    public async Task<IActionResult> GetPanelLoginIpLockSettings(CancellationToken ct)
        => Ok(await panelLoginLock.GetIpLockSettingsAsync(ct));

    public sealed record PutPanelLoginIpLockSettingsRequest(int WrongLimit, int FailureWindowMinutes, int LockMinutes);

    [HttpPut("panel-login-lock/ip-settings")]
    public async Task<IActionResult> PutPanelLoginIpLockSettings(
        PutPanelLoginIpLockSettingsRequest body,
        CancellationToken ct)
        => Ok(await panelLoginLock.UpdateIpLockSettingsAsync(
            new PanelLoginIpLockSettingsUpdate(body.WrongLimit, body.FailureWindowMinutes, body.LockMinutes),
            ct));

    public sealed record CreateUserRequest(string? Username, string? Pin, string? Role);

    [HttpPost("users")]
    public async Task<IActionResult> CreateUser(CreateUserRequest body, CancellationToken ct)
    {
        var user = await users.CreateAsync(body.Username, body.Pin, body.Role, ct);
        return Created($"/api/operator/users/{user.Id}", new { user.Id, user.Username, role = user.Role.ToString() });
    }

    private async Task<object> BillResponseAsync(Guid sessionId, PendingBillEntity bill, CancellationToken ct)
    {
        try
        {
            return await bills.GetBillDetailAsync(sessionId, ct);
        }
        catch (ApiException ex) when (ex.Code == "no_bill")
        {
            return BillDto(bill);
        }
    }

    private static object BillDto(PendingBillEntity bill) => new
    {
        bill.SessionId,
        unroundedPayableToman = bill.UnroundedPayableToman,
        roundingToman = bill.RoundingToman,
        collectibleToman = bill.CollectibleToman,
        surchargeToman = bill.SurchargeToman,
        frozenAtUtc = bill.FrozenAtUtc,
        source = bill.Source,
        stopReason = bill.StopReason,
    };
}
