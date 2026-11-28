using Hangfire.Dashboard;

namespace Dreamless.WebApi.Jobs;

/// <summary>开发环境可以直接打开面板。其他环境需要已登录用户。</summary>
public sealed class HangfireDashboardAuthorization : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var http = context.GetHttpContext();
        var environment = http.RequestServices.GetRequiredService<IHostEnvironment>();
        return environment.IsDevelopment() || http.User.Identity?.IsAuthenticated == true;
    }
}
