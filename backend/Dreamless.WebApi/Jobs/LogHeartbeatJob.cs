namespace Dreamless.WebApi.Jobs;

/// <summary>Hangfire 连通性测试，每 5 分钟打一行日志。</summary>
public sealed class LogHeartbeatJob(ILogger<LogHeartbeatJob> logger)
{
    public void Run()
    {
        logger.LogInformation("Hangfire 测试任务 {Time:yyyy-MM-dd HH:mm:ss}", DateTime.Now);
    }
}
