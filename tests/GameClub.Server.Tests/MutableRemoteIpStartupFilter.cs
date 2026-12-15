using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace GameClub.Server.Tests;

/// <summary>Sets <see cref="Microsoft.AspNetCore.Http.ConnectionInfo.RemoteIpAddress"/> from the test factory each request.</summary>
internal sealed class MutableRemoteIpStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
        => app =>
        {
            app.Use(async (context, nextMiddleware) =>
            {
                var factory = context.RequestServices.GetService<GameClubWebApplicationFactory>();
                if (factory?.SimulatedRemoteIpAddress is not null)
                {
                    context.Connection.RemoteIpAddress = factory.SimulatedRemoteIpAddress;
                }

                await nextMiddleware();
            });
            next(app);
        };
}
