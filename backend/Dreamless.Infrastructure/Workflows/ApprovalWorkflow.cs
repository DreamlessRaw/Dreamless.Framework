using Elsa.Extensions;
using Elsa.Workflows;
using Elsa.Workflows.Activities;

namespace Dreamless.Infrastructure.Workflows;

/// <summary>
/// 一条审批实例对应一次本流程。节点循环留在 ApprovalActivity 里，按业务表里的步骤挂起和恢复。
/// </summary>
public class ApprovalWorkflow : WorkflowBase
{
    public const string DefinitionId = "Dreamless.Approval";

    protected override void Build(IWorkflowBuilder builder)
    {
        builder.DefinitionId = DefinitionId;
        builder.Id = DefinitionId;
        builder.Name = "DreamlessApproval";
        builder.Version = 1;
        builder.Root = new Sequence
        {
            Activities =
            {
                new ApprovalActivity { Id = "approval" }
            }
        };
    }
}
