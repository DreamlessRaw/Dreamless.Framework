namespace Dreamless.Core.Enums;

public enum CommonStatus
{
    Disabled = 0,
    Enabled = 1
}

/// <summary>
/// 部门数据范围。租户隔离始终生效，部门范围按角色可选叠加。
/// 多角色取并集；任一角色为 All 时不再按部门收窄。
/// </summary>
public enum DataScope
{
    All = 1,
    DeptAndChild = 2,
    Dept = 3,
    Self = 4,
    Custom = 5
}

public enum MenuType
{
    Directory = 1,
    Menu = 2,
    Button = 3
}

/// <summary>消息接收范围。租户和部门都取发送人当前所在的范围。</summary>
public enum MessageScope
{
    Tenant = 1,
    Dept = 2,
    Users = 3
}

/// <summary>审批单状态。由 Elsa 审批活动在通过、驳回或撤回时写入。</summary>
public enum ApprovalStatus
{
    Running = 1,
    Approved = 2,
    Rejected = 3,
    Cancelled = 4
}

/// <summary>同一节点上的审批人。用户是指定账号，角色是该角色下的全部启用用户。</summary>
public enum ApproverKind
{
    User = 1,
    Role = 2
}

/// <summary>节点通过规则。或签一人通过即可，会签必须全部通过。</summary>
public enum ApprovalSignMode
{
    Any = 1,
    All = 2
}

public enum ApprovalTaskStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
    Skipped = 3
}
