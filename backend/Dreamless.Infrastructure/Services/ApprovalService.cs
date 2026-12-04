using Elsa.Workflows;
using Elsa.Workflows.Models;
using Elsa.Workflows.Runtime;
using Elsa.Workflows.Runtime.Messages;
using Dreamless.Infrastructure.Workflows;

namespace Dreamless.Infrastructure.Services;

public sealed class ApprovalService(
    ISqlSugarClient db,
    ICurrentUser current,
    IFieldAccessService fields,
    ILocalizationService l10n,
    IDataScopeService scopes,
    IPermissionService permissions,
    IWorkflowRuntime runtime) : IApprovalService
{
    private const string FlowPage = "workflow:flow";
    private const string RequestPage = "workflow:request";
    private const string TaskPage = "workflow:task";
    private const string MonitorPage = "workflow:monitor";

    public async Task<PageResult<ApprovalFlowListDto>> ListFlowsAsync(ApprovalFlowQuery query)
    {
        var q = db.Queryable<WfFlow>();
        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim();
            q = q.Where(flow => flow.Name.Contains(keyword) || flow.Code.Contains(keyword));
        }

        q = QueryFilter.Apply(q, query.FilterClauses);
        q = q.WhereIF(query.Status != null, flow => flow.Status == query.Status);
        q = q.WhereIF(!string.IsNullOrWhiteSpace(query.BizType), flow => flow.BizType == query.BizType!.Trim());
        var total = await q.CountAsync();
        q = query.SortClauses.Count == 0
            ? q.OrderBy(flow => flow.Id, OrderByType.Desc)
            : QuerySort.Apply(q, query.SortClauses);
        var rows = await q.Skip((query.NormalizedPage - 1) * query.NormalizedSize).Take(query.NormalizedSize).ToListAsync();
        var ids = rows.Select(flow => flow.Id).ToList();
        var stepIds = ids.Count == 0
            ? []
            : await db.Queryable<WfFlowStep>().Where(step => ids.Contains(step.FlowId)).Select(step => step.FlowId).ToListAsync();
        var counts = stepIds.GroupBy(id => id).ToDictionary(group => group.Key, group => group.Count());
        var access = await fields.GetAsync(FlowPage);
        return new PageResult<ApprovalFlowListDto>
        {
            Total = total,
            Items = rows.Select(flow =>
            {
                var dto = new ApprovalFlowListDto
                {
                    Id = flow.Id,
                    Code = flow.Code,
                    Name = flow.Name,
                    BizType = flow.BizType,
                    Status = flow.Status,
                    StepCount = counts.GetValueOrDefault(flow.Id),
                    Remark = flow.Remark,
                    CreateTime = flow.CreateTime
                };
                fields.Mask(dto, access);
                return dto;
            }).ToList()
        };
    }

    public async Task<ApprovalFlowDetailDto> GetFlowAsync(long id)
    {
        var flow = await db.Queryable<WfFlow>().FirstAsync(item => item.Id == id) ?? throw await MissingFlow();
        var steps = await db.Queryable<WfFlowStep>().Where(step => step.FlowId == id).OrderBy(step => step.Sort).ToListAsync();
        return new ApprovalFlowDetailDto
        {
            Id = flow.Id,
            Code = flow.Code,
            Name = flow.Name,
            BizType = flow.BizType,
            Status = flow.Status,
            StepCount = steps.Count,
            Remark = flow.Remark,
            CreateTime = flow.CreateTime,
            Steps = steps.Select(step =>
            {
                var ids = step.ResolveApproverIds();
                return new ApprovalFlowStepDto
                {
                    Name = step.Name,
                    ApproverKind = step.ApproverKind,
                    ApproverId = ids.FirstOrDefault(),
                    ApproverIds = ids,
                    SignMode = step.SignMode
                };
            }).ToList()
        };
    }

    public async Task<long> CreateFlowAsync(ApprovalFlowSaveDto dto)
    {
        var steps = await NormalizeSteps(dto.Steps);
        var bizType = await NormalizeBizType(dto.BizType);
        await EnsureCode(dto.Code, 0);
        await EnsureSingleEnabledBizType(bizType, dto.Status, 0);
        var entity = new WfFlow { TenantId = current.TenantId, Status = CommonStatus.Enabled, BizType = bizType };
        await CopyFlow(dto, entity);
        entity.BizType = bizType;
        var id = await db.Insertable(entity).ExecuteReturnBigIdentityAsync();
        await InsertSteps(id, entity.TenantId == 0 ? current.TenantId : entity.TenantId, steps);
        return id;
    }

    public async Task UpdateFlowAsync(long id, ApprovalFlowSaveDto dto)
    {
        var entity = await db.Queryable<WfFlow>().FirstAsync(item => item.Id == id) ?? throw await MissingFlow();
        var steps = await NormalizeSteps(dto.Steps);
        var bizType = await NormalizeBizType(dto.BizType);
        await EnsureCode(dto.Code, id);
        var running = await db.Queryable<WfRequest>().AnyAsync(item => item.FlowId == id && item.Status == ApprovalStatus.Running);
        if (running && (!string.Equals(entity.Code, dto.Code.Trim(), StringComparison.Ordinal) || !string.Equals(entity.BizType, bizType, StringComparison.OrdinalIgnoreCase) || !SameSteps(await ExistingSteps(id), steps)))
        {
            throw new BusinessException(await l10n.T("error.approval.flow.running", "还有未结束的审批，不能修改节点"));
        }

        await EnsureSingleEnabledBizType(bizType, dto.Status, id);
        await CopyFlow(dto, entity);
        entity.BizType = bizType;
        await db.Updateable(entity).ExecuteCommandAsync();
        if (!running)
        {
            var old = await db.Queryable<WfFlowStep>().Where(step => step.FlowId == id).ToListAsync();
            foreach (var step in old)
            {
                step.IsDeleted = true;
                await db.Updateable(step).UpdateColumns(item => new { item.IsDeleted, item.UpdateTime, item.UpdateUserId }).ExecuteCommandAsync();
            }

            await InsertSteps(id, entity.TenantId, steps);
        }
    }

    public async Task DeleteFlowAsync(long id)
    {
        var entity = await db.Queryable<WfFlow>().FirstAsync(item => item.Id == id) ?? throw await MissingFlow();
        if (await db.Queryable<WfRequest>().AnyAsync(item => item.FlowId == id && item.Status == ApprovalStatus.Running))
        {
            throw new BusinessException(await l10n.T("error.approval.flow.inUse", "还有未结束的审批，不能删除"));
        }

        entity.IsDeleted = true;
        await db.Updateable(entity).UpdateColumns(item => new { item.IsDeleted, item.UpdateTime, item.UpdateUserId }).ExecuteCommandAsync();
        var steps = await db.Queryable<WfFlowStep>().Where(step => step.FlowId == id).ToListAsync();
        foreach (var step in steps)
        {
            step.IsDeleted = true;
            await db.Updateable(step).UpdateColumns(item => new { item.IsDeleted, item.UpdateTime, item.UpdateUserId }).ExecuteCommandAsync();
        }
    }

    public async Task SetFlowStatusAsync(long id, CommonStatus status)
    {
        var entity = await db.Queryable<WfFlow>().FirstAsync(item => item.Id == id) ?? throw await MissingFlow();
        if (status == CommonStatus.Enabled)
        {
            await EnsureSingleEnabledBizType(entity.BizType, status, id);
        }

        entity.Status = status;
        await db.Updateable(entity).UpdateColumns(item => new { item.Status, item.UpdateTime, item.UpdateUserId }).ExecuteCommandAsync();
    }

    public async Task<List<ApprovalFlowOptionDto>> FlowOptionsAsync() =>
        await db.Queryable<WfFlow>()
            .Where(flow => flow.Status == CommonStatus.Enabled)
            .OrderBy(flow => flow.Id)
            .Select(flow => new ApprovalFlowOptionDto { Id = flow.Id, Name = flow.Name, Code = flow.Code, BizType = flow.BizType })
            .ToListAsync();

    public async Task<ApprovalLookupsDto> LookupsAsync()
    {
        await Require(Permissions.FlowAdd, Permissions.FlowEdit);
        var users = await db.Queryable<SysUser>()
            .Where(user => user.Status == CommonStatus.Enabled)
            .OrderBy(user => user.Id)
            .Select(user => new ApprovalUserOptionDto { Id = user.Id, UserName = user.UserName, NickName = user.NickName })
            .ToListAsync();
        var roles = await db.Queryable<SysRole>()
            .Where(role => role.Status == CommonStatus.Enabled)
            .OrderBy(role => role.Sort)
            .Select(role => new ApprovalRoleOptionDto { Id = role.Id, Name = role.Name, Code = role.Code })
            .ToListAsync();
        return new ApprovalLookupsDto { Users = users, Roles = roles };
    }

    public Task<PageResult<ApprovalRequestListDto>> ListMineAsync(ApprovalRequestQuery query) =>
        ListRequestsAsync(query, RequestPage, mine: true, scoped: false);

    public Task<PageResult<ApprovalRequestListDto>> MonitorAsync(ApprovalRequestQuery query) =>
        ListRequestsAsync(query, MonitorPage, mine: false, scoped: true);

    public async Task<ApprovalDetailDto> DetailAsync(long id)
    {
        var request = await db.Queryable<WfRequest>().FirstAsync(item => item.Id == id) ?? throw await MissingRequest();
        var involved = request.ApplicantId == current.UserId
            || await db.Queryable<WfTask>().AnyAsync(task => task.RequestId == id && task.AssigneeId == current.UserId);
        if (!involved && !current.IsHostAdmin && !await permissions.HasAsync(current.UserId, Permissions.MonitorList))
        {
            throw new BusinessException(await l10n.T("error.forbidden", "无权限访问"), 403);
        }

        var flow = await db.Queryable<WfFlow>().ClearFilter().Where(item => item.TenantId == request.TenantId && item.Id == request.FlowId).FirstAsync();
        var applicant = await db.Queryable<SysUser>().FirstAsync(user => user.Id == request.ApplicantId);
        var steps = await db.Queryable<WfFlowStep>().ClearFilter().Where(step => step.TenantId == request.TenantId && step.FlowId == request.FlowId && step.IsDeleted == false).OrderBy(step => step.Sort).ToListAsync();
        var tasks = await db.Queryable<WfTask>().Where(task => task.RequestId == id).OrderBy(task => task.Id).ToListAsync();
        var records = await db.Queryable<WfRecord>().Where(record => record.RequestId == id).OrderBy(record => record.Id).ToListAsync();
        var userIds = tasks.Select(task => task.AssigneeId)
            .Concat(records.Select(record => record.ActorId))
            .Concat(steps.Where(step => step.ApproverKind == ApproverKind.User).SelectMany(step => step.ResolveApproverIds()))
            .Distinct()
            .ToList();
        var names = await Names(userIds);
        var roleIds = steps.Where(step => step.ApproverKind == ApproverKind.Role).SelectMany(step => step.ResolveApproverIds()).Distinct().ToList();
        var roles = roleIds.Count == 0
            ? []
            : await db.Queryable<SysRole>().Where(role => roleIds.Contains(role.Id)).ToListAsync();
        return new ApprovalDetailDto
        {
            Id = request.Id,
            Title = request.Title,
            Content = request.Content,
            FlowName = flow?.Name ?? string.Empty,
            BizType = request.BizType,
            BizId = request.BizId,
            ApplicantName = Display(applicant),
            Status = request.Status,
            CurrentSort = request.CurrentSort,
            CreateTime = request.CreateTime,
            FinishedTime = request.FinishedTime,
            Steps = steps.Select(step =>
            {
                var ids = step.ResolveApproverIds();
                return new ApprovalStepViewDto
                {
                    Sort = step.Sort,
                    Name = step.Name,
                    SignMode = step.SignMode,
                    ApproverText = step.ApproverKind == ApproverKind.User
                        ? string.Join("、", ids.Select(uid => names.GetValueOrDefault(uid) ?? uid.ToString()))
                        : string.Join("、", ids.Select(rid => roles.FirstOrDefault(role => role.Id == rid)?.Name ?? rid.ToString())),
                    Tasks = tasks.Where(task => task.StepSort == step.Sort).Select(task => new ApprovalTaskViewDto
                    {
                        Id = task.Id,
                        AssigneeName = names.GetValueOrDefault(task.AssigneeId) ?? task.AssigneeId.ToString(),
                        Status = task.Status,
                        Comment = task.Comment,
                        ActedTime = task.ActedTime
                    }).ToList()
                };
            }).ToList(),
            Records = records.Select(record => new ApprovalRecordDto
            {
                Id = record.Id,
                StepName = record.StepName,
                ActorName = names.GetValueOrDefault(record.ActorId) ?? record.ActorId.ToString(),
                Action = record.Action,
                Comment = record.Comment,
                CreateTime = record.CreateTime
            }).ToList()
        };
    }

    public async Task<long> SubmitAsync(ApprovalRequestSaveDto dto)
    {
        var title = dto.Title.Trim();
        var content = dto.Content.Trim();
        if (title.Length is < 1 or > 120)
        {
            throw new BusinessException(await l10n.T("error.approval.request.title", "请填写 120 字以内的标题"));
        }

        if (content.Length is < 1 or > 2000)
        {
            throw new BusinessException(await l10n.T("error.approval.request.content", "请填写 2000 字以内的内容"));
        }

        WfFlow flow;
        if (dto.FlowId is > 0)
        {
            flow = await db.Queryable<WfFlow>().FirstAsync(item => item.Id == dto.FlowId.Value) ?? throw await MissingFlow();
            if (flow.Status != CommonStatus.Enabled)
            {
                throw new BusinessException(await l10n.T("error.approval.flow.disabled", "审批流程已停用"));
            }

            if (!string.IsNullOrWhiteSpace(dto.BizType) && !string.Equals(flow.BizType, dto.BizType.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                throw new BusinessException(await l10n.T("error.approval.flow.bizType", "请选择业务类型"));
            }
        }
        else if (!string.IsNullOrWhiteSpace(dto.BizType))
        {
            var bizType = dto.BizType.Trim();
            flow = await db.Queryable<WfFlow>().FirstAsync(item => item.BizType == bizType && item.Status == CommonStatus.Enabled)
                ?? throw new BusinessException(await l10n.T("error.approval.flow.bizTypeMissing", "当前业务类型未启用审批流程"));
        }
        else
        {
            throw await MissingFlow();
        }

        if (!await db.Queryable<WfFlowStep>().AnyAsync(step => step.FlowId == flow.Id))
        {
            throw new BusinessException(await l10n.T("error.approval.flow.steps", "请至少配置一个审批节点"));
        }

        if (dto.BizId is > 0 && await db.Queryable<WfRequest>().AnyAsync(item => item.BizType == flow.BizType && item.BizId == dto.BizId && item.Status == ApprovalStatus.Running))
        {
            throw new BusinessException(await l10n.T("error.approval.request.duplicateBiz", "该业务单据已有进行中的审批，请勿重复提交"));
        }

        var access = await fields.GetAsync(RequestPage);
        var entity = new WfRequest
        {
            TenantId = current.TenantId,
            DeptId = current.DeptId,
            FlowId = flow.Id,
            BizType = flow.BizType,
            BizId = dto.BizId,
            ApplicantId = current.UserId,
            Status = ApprovalStatus.Running
        };
        fields.CopyEditable(dto, entity, access);
        entity.FlowId = flow.Id;
        entity.BizType = flow.BizType;
        entity.BizId = dto.BizId;
        entity.Title = title;
        entity.Content = content;
        entity.ApplicantId = current.UserId;
        entity.Status = ApprovalStatus.Running;
        entity.DeptId = current.DeptId;
        var id = await db.Insertable(entity).ExecuteReturnBigIdentityAsync();
        await Record(id, entity.TenantId, 0, null, "Submit", null);
        try
        {
            var client = await runtime.CreateClientAsync();
            var result = await client.CreateAndRunInstanceAsync(new CreateAndRunWorkflowInstanceRequest
            {
                WorkflowDefinitionHandle = WorkflowDefinitionHandle.ByDefinitionId(ApprovalWorkflow.DefinitionId),
                Input = new Dictionary<string, object> { ["RequestId"] = id }
            });
            await EnsureRunning(result);
            await SaveCursor(id, result);
            return id;
        }
        catch (BusinessException)
        {
            await Abandon(id);
            throw;
        }
        catch (Exception)
        {
            await Abandon(id);
            throw new BusinessException(await l10n.T("error.approval.engine", "审批流程没有启动"));
        }
    }

    public async Task CancelAsync(long id)
    {
        var request = await db.Queryable<WfRequest>().FirstAsync(item => item.Id == id) ?? throw await MissingRequest();
        if (request.ApplicantId != current.UserId && !current.IsHostAdmin)
        {
            throw new BusinessException(await l10n.T("error.approval.request.owner", "只能撤回自己发起的审批"), 403);
        }

        if (request.Status != ApprovalStatus.Running)
        {
            throw new BusinessException(await l10n.T("error.approval.request.closed", "审批单已结束"));
        }

        await Resume(request, "Cancelled");
        await Record(id, request.TenantId, request.CurrentSort, await StepName(request), "Cancelled", null);
    }

    public async Task<PageResult<ApprovalTaskListDto>> TasksAsync(ApprovalTaskQuery query)
    {
        var q = db.Queryable<WfTask>().Where(task => task.AssigneeId == current.UserId);
        if (query.Done == true)
        {
            q = q.Where(task => task.Status != ApprovalTaskStatus.Pending);
        }
        else if (query.Status != null)
        {
            q = q.Where(task => task.Status == query.Status);
        }

        q = QueryFilter.Apply(q, query.FilterClauses, (queryable, filter) =>
            filter.Field.Equals("stepName", StringComparison.OrdinalIgnoreCase)
                ? queryable.Where(task => task.StepName.Contains(filter.Value!))
                : null);
        var total = await q.CountAsync();
        q = query.SortClauses.Count == 0
            ? q.OrderBy(task => task.Id, OrderByType.Desc)
            : QuerySort.Apply(q, query.SortClauses);
        var rows = await q.Skip((query.NormalizedPage - 1) * query.NormalizedSize).Take(query.NormalizedSize).ToListAsync();
        var requests = await RequestsOf(rows.Select(task => task.RequestId));
        var access = await fields.GetAsync(TaskPage);
        return new PageResult<ApprovalTaskListDto>
        {
            Total = total,
            Items = rows.Select(task =>
            {
                requests.TryGetValue(task.RequestId, out var request);
                var dto = new ApprovalTaskListDto
                {
                    Id = task.Id,
                    RequestId = task.RequestId,
                    Title = request?.Title ?? string.Empty,
                    FlowName = request?.FlowName ?? string.Empty,
                    BizType = request?.BizType ?? ApprovalBizTypes.General,
                    ApplicantName = request?.ApplicantName ?? string.Empty,
                    StepName = task.StepName,
                    Status = task.Status,
                    Comment = task.Comment,
                    CreateTime = task.CreateTime,
                    ActedTime = task.ActedTime
                };
                fields.Mask(dto, access);
                return dto;
            }).ToList()
        };
    }

    public async Task ActAsync(long taskId, bool approve, ApprovalActDto dto)
    {
        var comment = string.IsNullOrWhiteSpace(dto.Comment) ? null : dto.Comment.Trim();
        if (comment?.Length > 500)
        {
            throw new BusinessException(await l10n.T("error.approval.comment", "意见请控制在 500 字以内"));
        }

        var task = await db.Queryable<WfTask>().FirstAsync(item => item.Id == taskId) ?? throw await MissingTask();
        if (task.AssigneeId != current.UserId)
        {
            throw new BusinessException(await l10n.T("error.approval.task.owner", "这不是你的待办"), 403);
        }

        if (task.Status != ApprovalTaskStatus.Pending)
        {
            throw new BusinessException(await l10n.T("error.approval.task.closed", "这条待办已经办理过"));
        }

        var request = await db.Queryable<WfRequest>().FirstAsync(item => item.Id == task.RequestId) ?? throw await MissingRequest();
        if (request.Status != ApprovalStatus.Running || request.CurrentSort != task.StepSort)
        {
            throw new BusinessException(await l10n.T("error.approval.request.closed", "审批单已结束"));
        }

        var step = await db.Queryable<WfFlowStep>().FirstAsync(item => item.FlowId == request.FlowId && item.Sort == task.StepSort)
            ?? throw new BusinessException(await l10n.T("error.approval.flow.steps", "请至少配置一个审批节点"));
        var changed = await db.Updateable<WfTask>()
            .SetColumns(item => new WfTask
            {
                Status = approve ? ApprovalTaskStatus.Approved : ApprovalTaskStatus.Rejected,
                Comment = comment,
                ActedTime = DateTime.Now
            })
            .Where(item => item.Id == task.Id && item.Status == ApprovalTaskStatus.Pending)
            .ExecuteCommandAsync();
        if (changed == 0)
        {
            throw new BusinessException(await l10n.T("error.approval.task.closed", "这条待办已经办理过"));
        }

        var siblings = await db.Queryable<WfTask>()
            .Where(item => item.RequestId == request.Id && item.StepSort == task.StepSort && item.Id != task.Id && item.Status == ApprovalTaskStatus.Pending)
            .ToListAsync();
        var complete = !approve || step.SignMode == ApprovalSignMode.Any || siblings.Count == 0;
        if (complete)
        {
            foreach (var sibling in siblings)
            {
                sibling.Status = ApprovalTaskStatus.Skipped;
                await db.Updateable(sibling).UpdateColumns(item => new { item.Status, item.UpdateTime, item.UpdateUserId }).ExecuteCommandAsync();
            }
        }

        if (!complete)
        {
            await Record(request.Id, request.TenantId, task.StepSort, task.StepName, "Approved", comment);
            return;
        }

        try
        {
            await Resume(request, approve ? "Approved" : "Rejected");
        }
        catch
        {
            await db.Updateable<WfTask>()
                .SetColumns(item => new WfTask { Status = ApprovalTaskStatus.Pending, Comment = null, ActedTime = null })
                .Where(item => item.Id == task.Id)
                .ExecuteCommandAsync();
            foreach (var sibling in siblings)
            {
                sibling.Status = ApprovalTaskStatus.Pending;
                await db.Updateable(sibling).UpdateColumns(item => new { item.Status, item.UpdateTime, item.UpdateUserId }).ExecuteCommandAsync();
            }

            throw;
        }

        await Record(request.Id, request.TenantId, task.StepSort, task.StepName, approve ? "Approved" : "Rejected", comment);
    }

    private async Task<PageResult<ApprovalRequestListDto>> ListRequestsAsync(ApprovalRequestQuery query, string page, bool mine, bool scoped)
    {
        var q = db.Queryable<WfRequest>();
        if (mine)
        {
            q = q.Where(item => item.ApplicantId == current.UserId);
        }
        else if (scoped)
        {
            q = await ApplyScope(q);
        }

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim();
            q = q.Where(item => item.Title.Contains(keyword) || item.Content.Contains(keyword));
        }

        q = QueryFilter.Apply(q, query.FilterClauses);
        q = q.WhereIF(query.Status != null, item => item.Status == query.Status);
        q = q.WhereIF(!string.IsNullOrWhiteSpace(query.BizType), item => item.BizType == query.BizType!.Trim());
        var total = await q.CountAsync();
        q = query.SortClauses.Count == 0
            ? q.OrderBy(item => item.Id, OrderByType.Desc)
            : QuerySort.Apply(q, query.SortClauses);
        var rows = await q.Skip((query.NormalizedPage - 1) * query.NormalizedSize).Take(query.NormalizedSize).ToListAsync();
        var views = await RequestViews(rows);
        var access = await fields.GetAsync(page);
        return new PageResult<ApprovalRequestListDto>
        {
            Total = total,
            Items = rows.Select(row =>
            {
                views.TryGetValue(row.Id, out var view);
                var dto = view ?? new ApprovalRequestListDto { Id = row.Id, Title = row.Title, Content = row.Content, BizType = row.BizType, BizId = row.BizId, Status = row.Status, CreateTime = row.CreateTime, FinishedTime = row.FinishedTime };
                fields.Mask(dto, access);
                return dto;
            }).ToList()
        };
    }

    private async Task<ISugarQueryable<WfRequest>> ApplyScope(ISugarQueryable<WfRequest> query)
    {
        var scope = await scopes.GetAsync();
        if (scope.All)
        {
            return query;
        }

        var ids = scope.DeptIds;
        var self = current.UserId;
        if (ids.Count > 0 && scope.IncludeSelf)
        {
            return query.Where(item => (item.DeptId != null && ids.Contains(item.DeptId.Value)) || item.ApplicantId == self);
        }

        if (ids.Count > 0)
        {
            return query.Where(item => item.DeptId != null && ids.Contains(item.DeptId.Value));
        }

        return query.Where(item => item.ApplicantId == self);
    }

    private async Task<Dictionary<long, ApprovalRequestListDto>> RequestViews(List<WfRequest> rows)
    {
        var flowIds = rows.Select(row => row.FlowId).Distinct().ToList();
        var userIds = rows.Select(row => row.ApplicantId).Distinct().ToList();
        var flows = flowIds.Count == 0
            ? []
            : await db.Queryable<WfFlow>().ClearFilter().Where(flow => flow.TenantId == current.TenantId && flowIds.Contains(flow.Id)).ToListAsync();
        var users = await Names(userIds);
        var steps = flowIds.Count == 0
            ? []
            : await db.Queryable<WfFlowStep>().ClearFilter().Where(step => step.TenantId == current.TenantId && flowIds.Contains(step.FlowId) && step.IsDeleted == false).ToListAsync();
        return rows.ToDictionary(row => row.Id, row => new ApprovalRequestListDto
        {
            Id = row.Id,
            Title = row.Title,
            Content = row.Content,
            FlowName = flows.FirstOrDefault(flow => flow.Id == row.FlowId)?.Name ?? string.Empty,
            BizType = row.BizType,
            BizId = row.BizId,
            ApplicantName = users.GetValueOrDefault(row.ApplicantId) ?? string.Empty,
            Status = row.Status,
            CurrentStep = steps.FirstOrDefault(step => step.FlowId == row.FlowId && step.Sort == row.CurrentSort)?.Name ?? string.Empty,
            CreateTime = row.CreateTime,
            FinishedTime = row.FinishedTime
        });
    }

    private async Task<Dictionary<long, ApprovalRequestListDto>> RequestsOf(IEnumerable<long> requestIds)
    {
        var ids = requestIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        var rows = await db.Queryable<WfRequest>().Where(item => ids.Contains(item.Id)).ToListAsync();
        return await RequestViews(rows);
    }

    private async Task Resume(WfRequest request, string decision)
    {
        if (string.IsNullOrWhiteSpace(request.InstanceId) || string.IsNullOrWhiteSpace(request.BookmarkId))
        {
            throw new BusinessException(await l10n.T("error.approval.engine", "审批流程没有启动"));
        }

        var client = await runtime.CreateClientAsync(request.InstanceId);
        RunWorkflowInstanceResponse result;
        try
        {
            result = await client.RunInstanceAsync(new RunWorkflowInstanceRequest
            {
                BookmarkId = request.BookmarkId,
                Input = new Dictionary<string, object>
                {
                    ["RequestId"] = request.Id,
                    ["Decision"] = decision
                }
            });
        }
        catch (Exception)
        {
            throw new BusinessException(await l10n.T("error.approval.engine", "审批流程没有启动"));
        }

        await EnsureRunning(result);
        await SaveCursor(request.Id, result);
    }

    private async Task EnsureRunning(RunWorkflowInstanceResponse result)
    {
        if (result.CannotStart || result.SubStatus == WorkflowSubStatus.Faulted || string.IsNullOrWhiteSpace(result.WorkflowInstanceId))
        {
            var message = result.Incidents?.Select(item => item.Message).FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));
            throw new BusinessException(string.IsNullOrWhiteSpace(message) ? await l10n.T("error.approval.engine", "审批流程没有启动") : message);
        }
    }

    private async Task SaveCursor(long requestId, RunWorkflowInstanceResponse result)
    {
        var bookmark = result.SubStatus == WorkflowSubStatus.Suspended ? result.Bookmarks.FirstOrDefault()?.Id : null;
        await db.Updateable<WfRequest>()
            .SetColumns(item => new WfRequest { InstanceId = result.WorkflowInstanceId, BookmarkId = bookmark })
            .Where(item => item.Id == requestId)
            .ExecuteCommandAsync();
    }

    private async Task Abandon(long requestId)
    {
        var request = await db.Queryable<WfRequest>().FirstAsync(item => item.Id == requestId);
        if (request != null)
        {
            request.IsDeleted = true;
            await db.Updateable(request).UpdateColumns(item => new { item.IsDeleted, item.UpdateTime, item.UpdateUserId }).ExecuteCommandAsync();
        }

        foreach (var task in await db.Queryable<WfTask>().Where(item => item.RequestId == requestId).ToListAsync())
        {
            task.IsDeleted = true;
            await db.Updateable(task).UpdateColumns(item => new { item.IsDeleted, item.UpdateTime, item.UpdateUserId }).ExecuteCommandAsync();
        }

        foreach (var record in await db.Queryable<WfRecord>().Where(item => item.RequestId == requestId).ToListAsync())
        {
            record.IsDeleted = true;
            await db.Updateable(record).UpdateColumns(item => new { item.IsDeleted, item.UpdateTime, item.UpdateUserId }).ExecuteCommandAsync();
        }
    }

    private async Task Record(long requestId, long tenantId, int sort, string? stepName, string action, string? comment)
    {
        await db.Insertable(new WfRecord
        {
            TenantId = tenantId,
            RequestId = requestId,
            StepSort = sort,
            StepName = stepName,
            ActorId = current.UserId,
            Action = action,
            Comment = comment
        }).ExecuteCommandAsync();
    }

    private async Task<string?> StepName(WfRequest request)
    {
        var step = await db.Queryable<WfFlowStep>().FirstAsync(item => item.FlowId == request.FlowId && item.Sort == request.CurrentSort);
        return step?.Name;
    }

    private async Task CopyFlow(ApprovalFlowSaveDto dto, WfFlow entity)
    {
        var access = await fields.GetAsync(FlowPage);
        fields.CopyEditable(dto, entity, access);
        entity.Code = dto.Code.Trim();
        entity.Name = dto.Name.Trim();
        if (entity.Name.Length is < 1 or > 64)
        {
            throw new BusinessException(await l10n.T("error.approval.flow.name", "流程名称不能为空"));
        }
        if (entity.TenantId == 0)
        {
            entity.TenantId = current.TenantId;
        }
    }

    private async Task EnsureCode(string code, long id)
    {
        var value = code.Trim();
        if (value.Length is < 1 or > 64)
        {
            throw new BusinessException(await l10n.T("error.approval.flow.code", "流程编码不能为空"));
        }

        if (await db.Queryable<WfFlow>().AnyAsync(flow => flow.Code == value && flow.Id != id))
        {
            throw new BusinessException(await l10n.T("error.approval.flow.exists", "流程编码已存在"));
        }
    }

    private async Task<string> NormalizeBizType(string? raw)
    {
        var value = raw?.Trim() ?? string.Empty;
        if (value.Length is < 1 or > 64)
        {
            throw new BusinessException(await l10n.T("error.approval.flow.bizType", "请选择业务类型"));
        }

        return value;
    }

    private async Task EnsureSingleEnabledBizType(string bizType, CommonStatus status, long excludeFlowId)
    {
        if (status != CommonStatus.Enabled)
        {
            return;
        }

        if (await db.Queryable<WfFlow>().AnyAsync(flow => flow.BizType == bizType && flow.Status == CommonStatus.Enabled && flow.Id != excludeFlowId))
        {
            throw new BusinessException(await l10n.T("error.approval.flow.bizTypeEnabled", "该业务类型下已存在启用的审批流程，请先停用后再启用"));
        }
    }

    private async Task<List<ApprovalFlowStepDto>> NormalizeSteps(List<ApprovalFlowStepDto> steps)
    {
        if (steps.Count is < 1 or > 20)
        {
            throw new BusinessException(await l10n.T("error.approval.flow.steps", "请至少配置一个审批节点"));
        }

        var list = new List<ApprovalFlowStepDto>();
        foreach (var step in steps)
        {
            var name = step.Name.Trim();
            var ids = (step.ApproverIds is { Count: > 0 } ? step.ApproverIds : (step.ApproverId > 0 ? [step.ApproverId] : []))
                .Where(id => id > 0)
                .Distinct()
                .ToList();
            if (name.Length is < 1 or > 64 || ids.Count is < 1 or > 50 || step.ApproverKind is not (ApproverKind.User or ApproverKind.Role))
            {
                throw new BusinessException(await l10n.T("error.approval.flow.steps", "请至少配置一个审批节点"));
            }

            if (step.SignMode is not (ApprovalSignMode.Any or ApprovalSignMode.All))
            {
                throw new BusinessException(await l10n.T("error.approval.flow.steps", "请至少配置一个审批节点"));
            }

            var foundCount = step.ApproverKind == ApproverKind.User
                ? await db.Queryable<SysUser>().CountAsync(user => ids.Contains(user.Id) && user.Status == CommonStatus.Enabled)
                : await db.Queryable<SysRole>().CountAsync(role => ids.Contains(role.Id) && role.Status == CommonStatus.Enabled);
            if (foundCount != ids.Count)
            {
                throw new BusinessException(await l10n.T("error.approval.approver", "当前节点没有可办理的审批人"));
            }

            var signMode = step.ApproverKind == ApproverKind.User && ids.Count == 1
                ? ApprovalSignMode.Any
                : step.SignMode;
            list.Add(new ApprovalFlowStepDto
            {
                Name = name,
                ApproverKind = step.ApproverKind,
                ApproverId = ids[0],
                ApproverIds = ids,
                SignMode = signMode
            });
        }

        return list;
    }

    private async Task InsertSteps(long flowId, long tenantId, List<ApprovalFlowStepDto> steps)
    {
        var rows = steps.Select((step, index) => new WfFlowStep
        {
            TenantId = tenantId,
            FlowId = flowId,
            Sort = index + 1,
            Name = step.Name,
            ApproverKind = step.ApproverKind,
            ApproverId = step.ApproverIds[0],
            ApproverIds = string.Join(',', step.ApproverIds),
            SignMode = step.SignMode
        }).ToList();
        await db.Insertable(rows).ExecuteCommandAsync();
    }

    private async Task<List<WfFlowStep>> ExistingSteps(long flowId) =>
        await db.Queryable<WfFlowStep>().Where(step => step.FlowId == flowId).OrderBy(step => step.Sort).ToListAsync();

    private static bool SameSteps(List<WfFlowStep> currentSteps, List<ApprovalFlowStepDto> next)
    {
        if (currentSteps.Count != next.Count)
        {
            return false;
        }

        for (var i = 0; i < next.Count; i++)
        {
            var left = currentSteps[i];
            var right = next[i];
            if (left.Sort != i + 1
                || left.Name != right.Name
                || left.ApproverKind != right.ApproverKind
                || !left.ResolveApproverIds().SequenceEqual(right.ApproverIds)
                || left.SignMode != right.SignMode)
            {
                return false;
            }
        }

        return true;
    }

    private async Task<Dictionary<long, string>> Names(IReadOnlyCollection<long> userIds)
    {
        if (userIds.Count == 0)
        {
            return [];
        }

        var users = await db.Queryable<SysUser>().Where(user => userIds.Contains(user.Id)).ToListAsync();
        return users.ToDictionary(user => user.Id, Display);
    }

    private static string Display(SysUser? user) => user == null ? string.Empty : string.IsNullOrWhiteSpace(user.NickName) ? user.UserName : user.NickName;

    private async Task Require(params string[] codes)
    {
        if (current.IsHostAdmin)
        {
            return;
        }

        foreach (var code in codes)
        {
            if (await permissions.HasAsync(current.UserId, code))
            {
                return;
            }
        }

        throw new BusinessException(await l10n.T("error.forbidden", "无权限访问"), 403);
    }

    private async Task<BusinessException> MissingFlow() => new(await l10n.T("error.approval.flow.missing", "审批流程不存在"), 404);

    private async Task<BusinessException> MissingRequest() => new(await l10n.T("error.approval.request.missing", "审批单不存在"), 404);

    private async Task<BusinessException> MissingTask() => new(await l10n.T("error.approval.task.missing", "待办不存在"), 404);
}
