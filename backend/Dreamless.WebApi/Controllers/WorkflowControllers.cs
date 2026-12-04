using Dreamless.Application.Abstractions;
using Dreamless.Application.Common;
using Dreamless.Application.Dtos;
using Dreamless.WebApi.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dreamless.WebApi.Controllers;

[ApiController]
[Authorize]
[Route("api/approvals")]
public class ApprovalsController(IApprovalService service) : ControllerBase
{
    [HttpGet("flows")]
    [HasPermission(Permissions.FlowList)]
    public Task<PageResult<ApprovalFlowListDto>> Flows([FromQuery] ApprovalFlowQuery query) => service.ListFlowsAsync(query);

    [HttpGet("flows/{id:long}")]
    [HasPermission(Permissions.FlowList)]
    public Task<ApprovalFlowDetailDto> Flow(long id) => service.GetFlowAsync(id);

    [HttpPost("flows")]
    [HasPermission(Permissions.FlowAdd)]
    public Task<long> CreateFlow([FromBody] ApprovalFlowSaveDto dto) => service.CreateFlowAsync(dto);

    [HttpPut("flows/{id:long}")]
    [HasPermission(Permissions.FlowEdit)]
    public Task UpdateFlow(long id, [FromBody] ApprovalFlowSaveDto dto) => service.UpdateFlowAsync(id, dto);

    [HttpDelete("flows/{id:long}")]
    [HasPermission(Permissions.FlowDelete)]
    public Task DeleteFlow(long id) => service.DeleteFlowAsync(id);

    [HttpPut("flows/{id:long}/status")]
    [HasPermission(Permissions.FlowEdit)]
    public Task SetFlowStatus(long id, [FromBody] ApprovalFlowStatusDto dto) => service.SetFlowStatusAsync(id, dto.Status);

    [HttpGet("flow-options")]
    [HasPermission(Permissions.RequestAdd)]
    public Task<List<ApprovalFlowOptionDto>> FlowOptions() => service.FlowOptionsAsync();

    [HttpGet("lookups")]
    public Task<ApprovalLookupsDto> Lookups() => service.LookupsAsync();

    [HttpGet("requests")]
    [HasPermission(Permissions.RequestList)]
    public Task<PageResult<ApprovalRequestListDto>> Requests([FromQuery] ApprovalRequestQuery query) => service.ListMineAsync(query);

    [HttpGet("monitor")]
    [HasPermission(Permissions.MonitorList)]
    public Task<PageResult<ApprovalRequestListDto>> Monitor([FromQuery] ApprovalRequestQuery query) => service.MonitorAsync(query);

    [HttpGet("requests/{id:long}")]
    public Task<ApprovalDetailDto> Detail(long id) => service.DetailAsync(id);

    [HttpPost("requests")]
    [HasPermission(Permissions.RequestAdd)]
    public Task<long> Submit([FromBody] ApprovalRequestSaveDto dto) => service.SubmitAsync(dto);

    [HttpPost("requests/{id:long}/cancel")]
    [HasPermission(Permissions.RequestCancel)]
    public Task Cancel(long id) => service.CancelAsync(id);

    [HttpGet("tasks")]
    [HasPermission(Permissions.TaskList)]
    public Task<PageResult<ApprovalTaskListDto>> Tasks([FromQuery] ApprovalTaskQuery query) => service.TasksAsync(query);

    [HttpPost("tasks/{id:long}/approve")]
    [HasPermission(Permissions.TaskApprove)]
    public Task Approve(long id, [FromBody] ApprovalActDto dto) => service.ActAsync(id, true, dto);

    [HttpPost("tasks/{id:long}/reject")]
    [HasPermission(Permissions.TaskApprove)]
    public Task Reject(long id, [FromBody] ApprovalActDto dto) => service.ActAsync(id, false, dto);
}
