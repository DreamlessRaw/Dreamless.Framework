using Dreamless.Core.Enums;
using SqlSugar;

namespace Dreamless.Core.Entities;

/// <summary>可配置的审批流程。运行时由 Elsa 按节点顺序挂起，等待人工办理。</summary>
[SugarTable("WfFlow")]
[SugarIndex("IX_WfFlow_Tenant_Code", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc)]
[SugarIndex("IX_WfFlow_Tenant_BizType", nameof(TenantId), OrderByType.Asc, nameof(BizType), OrderByType.Asc)]
public class WfFlow : BaseTenantEntity
{
    [SugarColumn(Length = 64, IsNullable = false)]
    public string Code { get; set; } = string.Empty;

    [SugarColumn(Length = 64)]
    public string Name { get; set; } = string.Empty;

    [SugarColumn(Length = 64)]
    public string BizType { get; set; } = "General";

    public CommonStatus Status { get; set; } = CommonStatus.Enabled;

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? Remark { get; set; }
}

[SugarTable("WfFlowStep")]
[SugarIndex("IX_WfFlowStep_Flow", nameof(TenantId), OrderByType.Asc, nameof(FlowId), OrderByType.Asc, nameof(Sort), OrderByType.Asc)]
public class WfFlowStep : BaseTenantEntity
{
    public long FlowId { get; set; }

    public int Sort { get; set; }

    [SugarColumn(Length = 64)]
    public string Name { get; set; } = string.Empty;

    public ApproverKind ApproverKind { get; set; } = ApproverKind.User;

    public long ApproverId { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? ApproverIds { get; set; }

    public ApprovalSignMode SignMode { get; set; } = ApprovalSignMode.Any;

    public List<long> ResolveApproverIds()
    {
        var ids = new List<long>();
        if (!string.IsNullOrWhiteSpace(ApproverIds))
        {
            foreach (var part in ApproverIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (long.TryParse(part, out var id) && id > 0 && !ids.Contains(id))
                {
                    ids.Add(id);
                }
            }
        }

        if (ids.Count == 0 && ApproverId > 0)
        {
            ids.Add(ApproverId);
        }

        return ids;
    }
}

/// <summary>一次审批申请。InstanceId 和 BookmarkId 指向正在等待的 Elsa 实例。</summary>
[SugarTable("WfRequest")]
[SugarIndex("IX_WfRequest_Tenant_Applicant", nameof(TenantId), OrderByType.Asc, nameof(ApplicantId), OrderByType.Asc)]
[SugarIndex("IX_WfRequest_Tenant_Biz", nameof(TenantId), OrderByType.Asc, nameof(BizType), OrderByType.Asc, nameof(BizId), OrderByType.Asc)]
public class WfRequest : BaseDeptEntity
{
    public long FlowId { get; set; }

    [SugarColumn(Length = 64)]
    public string BizType { get; set; } = "General";

    [SugarColumn(IsNullable = true)]
    public long? BizId { get; set; }

    [SugarColumn(Length = 120)]
    public string Title { get; set; } = string.Empty;

    [SugarColumn(Length = 2000)]
    public string Content { get; set; } = string.Empty;

    public long ApplicantId { get; set; }

    public ApprovalStatus Status { get; set; } = ApprovalStatus.Running;

    public int CurrentSort { get; set; }

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? InstanceId { get; set; }

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? BookmarkId { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? FinishedTime { get; set; }
}

[SugarTable("WfTask")]
[SugarIndex("IX_WfTask_Assignee", nameof(TenantId), OrderByType.Asc, nameof(AssigneeId), OrderByType.Asc, nameof(Status), OrderByType.Asc)]
public class WfTask : BaseTenantEntity
{
    public long RequestId { get; set; }

    public int StepSort { get; set; }

    [SugarColumn(Length = 64)]
    public string StepName { get; set; } = string.Empty;

    public long AssigneeId { get; set; }

    public ApprovalTaskStatus Status { get; set; } = ApprovalTaskStatus.Pending;

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? Comment { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? ActedTime { get; set; }
}

[SugarTable("WfRecord")]
[SugarIndex("IX_WfRecord_Request", nameof(TenantId), OrderByType.Asc, nameof(RequestId), OrderByType.Asc)]
public class WfRecord : BaseTenantEntity
{
    public long RequestId { get; set; }

    public int StepSort { get; set; }

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? StepName { get; set; }

    public long ActorId { get; set; }

    [SugarColumn(Length = 32)]
    public string Action { get; set; } = string.Empty;

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? Comment { get; set; }
}
