using Dreamless.Infrastructure.Realtime;
using Microsoft.AspNetCore.SignalR;

namespace Dreamless.Infrastructure.Services;

public sealed class ApprovalEngine(ISqlSugarClient db, ICurrentUser current, ILocalizationService l10n, IHubContext<NotifyHub> hub, IEnumerable<IApprovalCallback> callbacks) : IApprovalEngine
{
    public async Task OpenFirstAsync(long requestId)
    {
        var request = await Running(requestId);
        var steps = await Steps(request.FlowId);
        var first = steps[0];
        if (request.CurrentSort == first.Sort
            && await db.Queryable<WfTask>().AnyAsync(t => t.RequestId == request.Id && t.StepSort == first.Sort && t.Status == ApprovalTaskStatus.Pending))
        {
            return;
        }

        request.CurrentSort = first.Sort;
        await db.Updateable(request).UpdateColumns(r => new { r.CurrentSort, r.UpdateTime, r.UpdateUserId }).ExecuteCommandAsync();
        await CreateTasks(request, first);
    }

    public async Task<bool> OpenNextAsync(long requestId)
    {
        var request = await Running(requestId);
        var steps = await Steps(request.FlowId);
        var index = steps.FindIndex(step => step.Sort == request.CurrentSort);
        if (index < 0 || index + 1 >= steps.Count)
        {
            return false;
        }

        var next = steps[index + 1];
        request.CurrentSort = next.Sort;
        await db.Updateable(request).UpdateColumns(r => new { r.CurrentSort, r.UpdateTime, r.UpdateUserId }).ExecuteCommandAsync();
        await CreateTasks(request, next);
        return true;
    }

    public async Task FinishAsync(long requestId, string decision)
    {
        var request = await db.Queryable<WfRequest>().FirstAsync(r => r.Id == requestId);
        if (request == null || request.Status != ApprovalStatus.Running)
        {
            return;
        }

        request.Status = decision switch
        {
            "Approved" => ApprovalStatus.Approved,
            "Cancelled" => ApprovalStatus.Cancelled,
            _ => ApprovalStatus.Rejected
        };
        request.FinishedTime = DateTime.Now;
        request.BookmarkId = null;
        await db.Updateable(request).UpdateColumns(r => new { r.Status, r.FinishedTime, r.BookmarkId, r.UpdateTime, r.UpdateUserId }).ExecuteCommandAsync();
        var pending = await db.Queryable<WfTask>().Where(t => t.RequestId == request.Id && t.Status == ApprovalTaskStatus.Pending).ToListAsync();
        foreach (var task in pending)
        {
            task.Status = ApprovalTaskStatus.Skipped;
            await db.Updateable(task).UpdateColumns(t => new { t.Status, t.UpdateTime, t.UpdateUserId }).ExecuteCommandAsync();
        }

        var finished = new ApprovalFinishedEvent(request.TenantId, request.Id, request.BizType, request.BizId, request.Status);
        foreach (var callback in callbacks.Where(item => item.BizType.Equals(request.BizType, StringComparison.OrdinalIgnoreCase)))
        {
            await callback.OnFinishedAsync(finished);
        }

        var applicant = await db.Queryable<SysUser>().FirstAsync(u => u.Id == request.ApplicantId);
        if (applicant == null || applicant.Id == current.UserId)
        {
            return;
        }

        var title = request.Status switch
        {
            ApprovalStatus.Approved => await l10n.T("approval.notice.approved", "审批已通过") + "：" + request.Title,
            ApprovalStatus.Cancelled => await l10n.T("approval.notice.cancelled", "审批已撤回") + "：" + request.Title,
            _ => await l10n.T("approval.notice.rejected", "审批已驳回") + "：" + request.Title
        };
        await Notify(request.TenantId, current.UserId, await NameOf(current.UserId), [applicant.Id], title, request.Content);
    }

    private async Task<WfRequest> Running(long requestId)
    {
        var request = await db.Queryable<WfRequest>().FirstAsync(r => r.Id == requestId)
            ?? throw new BusinessException(await l10n.T("error.approval.request.missing", "审批单不存在"), 404);
        if (request.Status != ApprovalStatus.Running)
        {
            throw new BusinessException(await l10n.T("error.approval.request.closed", "审批单已结束"));
        }

        return request;
    }

    private async Task<List<WfFlowStep>> Steps(long flowId)
    {
        var steps = await db.Queryable<WfFlowStep>().Where(s => s.FlowId == flowId).OrderBy(s => s.Sort).ToListAsync();
        if (steps.Count == 0)
        {
            throw new BusinessException(await l10n.T("error.approval.flow.steps", "请至少配置一个审批节点"));
        }

        return steps;
    }

    private async Task CreateTasks(WfRequest request, WfFlowStep step)
    {
        var assignees = await Assignees(step, request.ApplicantId);
        if (assignees.Count == 0)
        {
            throw new BusinessException(await l10n.T("error.approval.approver", "当前节点没有可办理的审批人"));
        }

        await db.Insertable(assignees.Select(id => new WfTask
        {
            TenantId = request.TenantId,
            RequestId = request.Id,
            StepSort = step.Sort,
            StepName = step.Name,
            AssigneeId = id,
            Status = ApprovalTaskStatus.Pending
        }).ToList()).ExecuteCommandAsync();
        var title = await l10n.T("approval.notice.pending", "待你审批") + "：" + request.Title;
        await Notify(request.TenantId, request.ApplicantId, await NameOf(request.ApplicantId), assignees, title, request.Content);
    }

    private async Task<List<long>> Assignees(WfFlowStep step, long applicantId)
    {
        var approverIds = step.ResolveApproverIds();
        if (approverIds.Count == 0)
        {
            return [];
        }

        if (step.ApproverKind == ApproverKind.User)
        {
            var userIds = await db.Queryable<SysUser>()
                .Where(u => approverIds.Contains(u.Id) && u.Status == CommonStatus.Enabled)
                .Select(u => u.Id)
                .ToListAsync();
            return userIds.Distinct().ToList();
        }

        var ids = await db.Queryable<SysUserRole>()
            .InnerJoin<SysUser>((link, user) => link.UserId == user.Id)
            .InnerJoin<SysRole>((link, user, role) => link.RoleId == role.Id)
            .Where((link, user, role) => approverIds.Contains(link.RoleId) && user.Status == CommonStatus.Enabled && role.Status == CommonStatus.Enabled)
            .Select((link, user, role) => user.Id)
            .ToListAsync();
        return ids.Where(id => id != applicantId).Distinct().ToList();
    }

    private async Task<string> NameOf(long userId)
    {
        var user = await db.Queryable<SysUser>().FirstAsync(u => u.Id == userId);
        if (user == null)
        {
            return current.UserName;
        }

        return string.IsNullOrWhiteSpace(user.NickName) ? user.UserName : user.NickName;
    }

    private async Task Notify(long tenantId, long senderId, string senderName, IReadOnlyCollection<long> userIds, string title, string content)
    {
        var targets = userIds.Where(id => id > 0).Distinct().ToList();
        if (targets.Count == 0)
        {
            return;
        }

        title = title.Length <= 120 ? title : title[..120];
        content = content.Length <= 2000 ? content : content[..2000];
        var message = new SysMessage
        {
            TenantId = tenantId,
            Title = title,
            Content = content,
            Scope = MessageScope.Users,
            SenderId = senderId,
            SenderName = string.IsNullOrWhiteSpace(senderName) ? "system" : senderName
        };
        var id = await db.Insertable(message).ExecuteReturnBigIdentityAsync();
        await db.Insertable(targets.Select(userId => new SysMessageUser
        {
            TenantId = tenantId,
            MessageId = id,
            UserId = userId
        }).ToList()).ExecuteCommandAsync();
        var saved = await db.Queryable<SysMessage>().InSingleAsync(id) ?? message;
        var notice = new MessageNoticeDto
        {
            Id = id,
            Title = saved.Title,
            Content = saved.Content,
            Scope = saved.Scope,
            SenderId = saved.SenderId,
            SenderName = saved.SenderName,
            CreateTime = saved.CreateTime == default ? DateTime.Now : saved.CreateTime
        };
        await hub.Clients.Groups(targets.Select(userId => NotifyGroups.User(tenantId, userId)).ToList()).SendAsync("Receive", notice);
    }
}
