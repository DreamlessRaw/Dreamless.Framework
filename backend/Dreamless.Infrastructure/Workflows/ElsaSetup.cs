using Elsa.Extensions;
using Elsa.Persistence.EFCore.Extensions;
using Elsa.Persistence.EFCore.Modules.Management;
using Elsa.Persistence.EFCore.Modules.Runtime;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dreamless.Infrastructure.Workflows;

public static class ElsaSetup
{
    public static IServiceCollection AddDreamlessWorkflows(this IServiceCollection services, IConfiguration configuration)
    {
        var connection = Connection(configuration);
        services.AddElsa(elsa =>
        {
            elsa.UseWorkflowManagement(management => management.UseEntityFrameworkCore(ef =>
            {
                ef.UseSqlServer(connection);
                ef.RunMigrations = true;
            }));
            elsa.UseWorkflowRuntime(runtime => runtime.UseEntityFrameworkCore(ef =>
            {
                ef.UseSqlServer(connection);
                ef.RunMigrations = true;
            }));
            elsa.AddActivity<ApprovalActivity>();
            elsa.AddWorkflow<ApprovalWorkflow>();
        });
        return services;
    }

    private static string Connection(IConfiguration configuration)
    {
        var connection = Environment.GetEnvironmentVariable("DREAMLESS_CONNECTION")
            ?? configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("缺少 ConnectionStrings:Default");
        if (!connection.Contains("MultipleActiveResultSets", StringComparison.OrdinalIgnoreCase))
        {
            connection = connection.TrimEnd(';') + ";MultipleActiveResultSets=True";
        }

        return connection;
    }
}
