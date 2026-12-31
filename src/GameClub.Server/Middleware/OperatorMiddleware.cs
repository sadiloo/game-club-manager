using GameClub.Server.Data;
using GameClub.Server.Data.Entities;
using GameClub.Server.Operator;
using Microsoft.EntityFrameworkCore;

namespace GameClub.Server;

public sealed class OperatorSessionMiddleware(RequestDelegate next)
{
    public const string CookieName = "gameclub_operator";

    public async Task InvokeAsync(HttpContext context, AppDbContext db, OperatorContext operatorContext, OperatorAuthService auth)
    {
        if (context.Request.Cookies.TryGetValue(CookieName, out var token)
            && auth.TryReadAuthenticatedTicket(token, out var ticket))
        {
            var user = await db.OperatorUsers.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == ticket.UserId && u.IsActive);
            if (user is not null && ticket.Epoch >= (uint)user.AuthEpoch)
            {
                operatorContext.UserId = user.Id;
                operatorContext.Role = user.Role;
                context.Items["OperatorAuthenticated"] = true;
            }
        }

        await next(context);
    }
}

public sealed class OperatorAuthorizationMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Path.StartsWithSegments("/api/operator"))
        {
            await next(context);
            return;
        }

        if (context.Request.Path.StartsWithSegments("/api/operator/auth/login")
            || context.Request.Path.StartsWithSegments("/api/operator/auth/logout")
            || context.Request.Path.Equals("/api/operator/setup/status", StringComparison.OrdinalIgnoreCase)
            || context.Request.Path.Equals("/api/operator/setup", StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        if (context.Items["OperatorAuthenticated"] is true)
        {
            await next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsync("Operator login required.");
    }
}
