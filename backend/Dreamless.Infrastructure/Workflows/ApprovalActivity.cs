using Elsa.Extensions;
using Elsa.Workflows;
using Elsa.Workflows.Models;

namespace Dreamless.Infrastructure.Workflows;

/// <summary>挂起直到当前节点办完。通过后如果还有下一节点，会再次挂起。</summary>
public class ApprovalActivity : Activity
{
    protected override async ValueTask ExecuteAsync(ActivityExecutionContext context)
    {
        if (!context.TryGetWorkflowInput<long>("RequestId", out var requestId) || requestId <= 0)
        {
            throw new InvalidOperationException("缺少 RequestId");
        }

        var engine = context.GetRequiredService<IApprovalEngine>();
        context.TryGetWorkflowInput<string>("Decision", out var decision);
        if (string.IsNullOrEmpty(decision))
        {
            await engine.OpenFirstAsync(requestId);
        }
        else if (decision is "Rejected" or "Cancelled")
        {
            await engine.FinishAsync(requestId, decision);
            await context.CompleteActivityAsync();
            return;
        }
        else if (decision == "Approved")
        {
            if (!await engine.OpenNextAsync(requestId))
            {
                await engine.FinishAsync(requestId, "Approved");
                await context.CompleteActivityAsync();
                return;
            }
        }
        else
        {
            throw new InvalidOperationException("未知的审批决定");
        }

        context.CreateBookmark(new CreateBookmarkArgs
        {
            BookmarkName = "Approval",
            Stimulus = requestId,
            Callback = OnResumeAsync,
            AutoBurn = true
        });
    }

    private async ValueTask OnResumeAsync(ActivityExecutionContext context) => await ExecuteAsync(context);
}
