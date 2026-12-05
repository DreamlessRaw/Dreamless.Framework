using Dreamless.Core.Enums;
using SqlSugar;

namespace Dreamless.Core.Entities;

[SugarTable("SysTenant")]
[SugarIndex("UX_SysTenant_Code", nameof(Code), OrderByType.Asc, true)]
public class SysTenant : BaseEntity
{
    [SugarColumn(Length = 100)]
    public string Name { get; set; } = string.Empty;

    [SugarColumn(Length = 64, IsNullable = false)]
    public string Code { get; set; } = string.Empty;

    public CommonStatus Status { get; set; } = CommonStatus.Enabled;

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? Contact { get; set; }

    [SugarColumn(Length = 32, IsNullable = true)]
    public string? Phone { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? ExpireTime { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? Remark { get; set; }
}

[SugarTable("SysDept")]
[SugarIndex("IX_SysDept_Tenant_Parent", nameof(TenantId), OrderByType.Asc, nameof(ParentId), OrderByType.Asc)]
[SugarIndex("IX_SysDept_Tenant_ExternalId", nameof(TenantId), OrderByType.Asc, nameof(ExternalId), OrderByType.Asc)]
public class SysDept : BaseTenantEntity
{
    public long ParentId { get; set; }

    [SugarColumn(Length = 100)]
    public string Name { get; set; } = string.Empty;

    [SugarColumn(Length = 64, IsNullable = false)]
    public string Code { get; set; } = string.Empty;

    public int Sort { get; set; }

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? Leader { get; set; }

    [SugarColumn(Length = 32, IsNullable = true)]
    public string? Phone { get; set; }

    /// <summary>外部系统ID（对接预留）。</summary>
    [SugarColumn(Length = 128, IsNullable = true, ColumnDescription = "外部系统ID（对接预留）")]
    public string? ExternalId { get; set; }

    public CommonStatus Status { get; set; } = CommonStatus.Enabled;

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? Remark { get; set; }
}

[SugarTable("SysPosition")]
[SugarIndex("IX_SysPosition_Tenant_Code", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc)]
public class SysPosition : BaseTenantEntity
{
    [SugarColumn(Length = 64)]
    public string Name { get; set; } = string.Empty;

    [SugarColumn(Length = 64, IsNullable = false)]
    public string Code { get; set; } = string.Empty;

    public int Sort { get; set; }

    public CommonStatus Status { get; set; } = CommonStatus.Enabled;

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? Remark { get; set; }
}

[SugarTable("SysUser")]
[SugarIndex("IX_SysUser_Tenant_UserName", nameof(TenantId), OrderByType.Asc, nameof(UserName), OrderByType.Asc)]
[SugarIndex("IX_SysUser_Tenant_ExternalId", nameof(TenantId), OrderByType.Asc, nameof(ExternalId), OrderByType.Asc)]
public class SysUser : BaseDeptEntity
{
    [SugarColumn(Length = 64)]
    public string UserName { get; set; } = string.Empty;

    [SugarColumn(Length = 256)]
    public string PasswordHash { get; set; } = string.Empty;

    [SugarColumn(Length = 64)]
    public string NickName { get; set; } = string.Empty;

    [SugarColumn(IsNullable = true)]
    public long? PositionId { get; set; }

    /// <summary>头像地址，指向 /api/files/avatars 下的文件。</summary>
    [SugarColumn(Length = 500, IsNullable = true)]
    public string? Avatar { get; set; }

    [SugarColumn(Length = 32, IsNullable = true)]
    public string? EmployeeNo { get; set; }

    [SugarColumn(Length = 16, IsNullable = true)]
    public string? Gender { get; set; }

    [SugarColumn(Length = 32, IsNullable = true)]
    public string? IdCard { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? Birthday { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? HireDate { get; set; }

    [SugarColumn(Length = 200, IsNullable = true)]
    public string? Address { get; set; }

    [SugarColumn(Length = 128, IsNullable = true)]
    public string? Email { get; set; }

    [SugarColumn(Length = 32, IsNullable = true)]
    public string? Phone { get; set; }

    /// <summary>外部系统ID（对接预留）。</summary>
    [SugarColumn(Length = 128, IsNullable = true, ColumnDescription = "外部系统ID（对接预留）")]
    public string? ExternalId { get; set; }

    public CommonStatus Status { get; set; } = CommonStatus.Enabled;

    /// <summary>宿主管理员跨租户，并跳过功能权限与字段权限校验。</summary>
    public bool IsHostAdmin { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? Remark { get; set; }
}

[SugarTable("SysRole")]
[SugarIndex("IX_SysRole_Tenant_Code", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc)]
public class SysRole : BaseTenantEntity
{
    [SugarColumn(Length = 64)]
    public string Name { get; set; } = string.Empty;

    [SugarColumn(Length = 64, IsNullable = false)]
    public string Code { get; set; } = string.Empty;

    public int Sort { get; set; }

    /// <summary>等级，数字越小越高。分配用户时不能超过操作者自己的最高等级。</summary>
    public int Level { get; set; } = 10;

    public DataScope DataScope { get; set; } = DataScope.Self;

    public CommonStatus Status { get; set; } = CommonStatus.Enabled;

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? Remark { get; set; }
}

[SugarTable("SysUserRole")]
public class SysUserRole : ITenantEntity
{
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }

    public long TenantId { get; set; }

    public long UserId { get; set; }

    public long RoleId { get; set; }
}

[SugarTable("SysMenu")]
[SugarIndex("UX_SysMenu_Code", nameof(Code), OrderByType.Asc, true)]
public class SysMenu : BaseEntity
{
    public long ParentId { get; set; }

    [SugarColumn(Length = 64, IsNullable = false)]
    public string Code { get; set; } = string.Empty;

    [SugarColumn(Length = 64)]
    public string Name { get; set; } = string.Empty;

    [SugarColumn(Length = 128, IsNullable = true)]
    public string? I18nKey { get; set; }

    [SugarColumn(Length = 128, IsNullable = true)]
    public string? Permission { get; set; }

    public MenuType Type { get; set; }

    [SugarColumn(Length = 128, IsNullable = true)]
    public string? Path { get; set; }

    [SugarColumn(Length = 128, IsNullable = true)]
    public string? Component { get; set; }

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? Icon { get; set; }

    public int Sort { get; set; }

    public bool Visible { get; set; } = true;

    public CommonStatus Status { get; set; } = CommonStatus.Enabled;
}

[SugarTable("SysRoleMenu")]
public class SysRoleMenu
{
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }

    public long RoleId { get; set; }

    public long MenuId { get; set; }
}

/// <summary>页面字段注册表。字段权限和用户列配置都引用这里的 FieldName。</summary>
[SugarTable("SysField")]
[SugarIndex("UX_SysField_Page_Field", nameof(PageCode), OrderByType.Asc, nameof(FieldName), OrderByType.Asc, true)]
public class SysField : BaseEntity
{
    [SugarColumn(Length = 64)]
    public string PageCode { get; set; } = string.Empty;

    [SugarColumn(Length = 64)]
    public string FieldName { get; set; } = string.Empty;

    [SugarColumn(Length = 64)]
    public string DisplayName { get; set; } = string.Empty;

    [SugarColumn(Length = 128)]
    public string I18nKey { get; set; } = string.Empty;

    [SugarColumn(Length = 32)]
    public string ValueType { get; set; } = "text";

    public int Sort { get; set; }

    /// <summary>为 true 时用户不能把该列隐藏。</summary>
    public bool LockVisible { get; set; }

    /// <summary>没有个人列配置时是否默认显示。</summary>
    public bool DefaultVisible { get; set; } = true;

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? DictCode { get; set; }

    /// <summary>自定义枚举，JSON 数组 [{value,label}]。</summary>
    [SugarColumn(Length = 2000, IsNullable = true)]
    public string? OptionJson { get; set; }

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? RelationTable { get; set; }

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? RelationValue { get; set; }

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? RelationLabel { get; set; }
}

[SugarTable("SysRoleField")]
public class SysRoleField
{
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }

    public long RoleId { get; set; }

    public long FieldId { get; set; }

    public bool CanView { get; set; }

    public bool CanEdit { get; set; }

    public bool CanExport { get; set; }
}

[SugarTable("SysRoleDept")]
public class SysRoleDept
{
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }

    public long RoleId { get; set; }

    public long DeptId { get; set; }
}

/// <summary>用户在某个页面上的列显示偏好，不能突破字段查看权限。</summary>
[SugarTable("SysUserColumn")]
[SugarIndex("UX_SysUserColumn", nameof(UserId), OrderByType.Asc, nameof(PageCode), OrderByType.Asc, nameof(FieldName), OrderByType.Asc, true)]
public class SysUserColumn
{
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }

    public long TenantId { get; set; }

    public long UserId { get; set; }

    [SugarColumn(Length = 64)]
    public string PageCode { get; set; } = string.Empty;

    [SugarColumn(Length = 64)]
    public string FieldName { get; set; } = string.Empty;

    public bool Visible { get; set; } = true;

    public int Sort { get; set; }

    [SugarColumn(IsNullable = true)]
    public int? Width { get; set; }

    [SugarColumn(Length = 8, IsNullable = true)]
    public string? Fixed { get; set; }

    /// <summary>默认排序方向，asc 或 desc。为空表示不参与默认排序。</summary>
    [SugarColumn(Length = 4, IsNullable = true)]
    public string? SortOrder { get; set; }

    /// <summary>默认排序优先级，从 1 开始，越小越优先。</summary>
    [SugarColumn(IsNullable = true)]
    public int? SortRank { get; set; }
}

[SugarTable("SysI18n")]
[SugarIndex("UX_SysI18n_Culture_Key", nameof(Culture), OrderByType.Asc, nameof(Key), OrderByType.Asc, true)]
public class SysI18n : BaseEntity
{
    [SugarColumn(Length = 16)]
    public string Culture { get; set; } = "zh-CN";

    [SugarColumn(Length = 160)]
    public string Key { get; set; } = string.Empty;

    [SugarColumn(Length = 1000)]
    public string Value { get; set; } = string.Empty;
}

[SugarTable("SysMessage")]
[SugarIndex("IX_SysMessage_Tenant_Time", nameof(TenantId), OrderByType.Asc, nameof(CreateTime), OrderByType.Desc)]
public class SysMessage : BaseTenantEntity
{
    [SugarColumn(Length = 120)]
    public string Title { get; set; } = string.Empty;

    [SugarColumn(Length = 2000)]
    public string Content { get; set; } = string.Empty;

    public MessageScope Scope { get; set; }

    [SugarColumn(IsNullable = true)]
    public long? DeptId { get; set; }

    public long SenderId { get; set; }

    [SugarColumn(Length = 64)]
    public string SenderName { get; set; } = string.Empty;
}

[SugarTable("SysMessageUser")]
[SugarIndex("IX_SysMessageUser_User", nameof(TenantId), OrderByType.Asc, nameof(UserId), OrderByType.Asc)]
public class SysMessageUser : BaseTenantEntity
{
    public long MessageId { get; set; }

    public long UserId { get; set; }

    public bool IsRead { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? ReadTime { get; set; }
}

[SugarTable("SysRefreshToken")]
public class SysRefreshToken
{
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }

    public long UserId { get; set; }

    public long TenantId { get; set; }

    [SugarColumn(Length = 128)]
    public string TokenHash { get; set; } = string.Empty;

    public DateTime ExpireTime { get; set; }

    public DateTime CreateTime { get; set; }

    public bool Revoked { get; set; }
}

[SugarTable("SysLog")]
public class SysLog
{
    [SugarColumn(IsPrimaryKey = true, IsIdentity = true)]
    public long Id { get; set; }

    public long TenantId { get; set; }

    [SugarColumn(IsNullable = true)]
    public long? UserId { get; set; }

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? UserName { get; set; }

    [SugarColumn(Length = 32)]
    public string Category { get; set; } = "Operation";

    [SugarColumn(Length = 16)]
    public string Method { get; set; } = string.Empty;

    [SugarColumn(Length = 300)]
    public string Path { get; set; } = string.Empty;

    public int StatusCode { get; set; }

    public bool Success { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? Message { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Request { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Response { get; set; }

    [SugarColumn(Length = 64, IsNullable = true)]
    public string? Ip { get; set; }

    public int DurationMs { get; set; }

    public DateTime CreateTime { get; set; }
}

/// <summary>字典类型。编码供字段和低代码引用，名称用于显示。</summary>
[SugarTable("SysDictType")]
[SugarIndex("IX_SysDictType_Tenant_Code", nameof(TenantId), OrderByType.Asc, nameof(Code), OrderByType.Asc)]
public class SysDictType : BaseTenantEntity
{
    [SugarColumn(Length = 64, IsNullable = false)]
    public string Name { get; set; } = string.Empty;

    [SugarColumn(Length = 64, IsNullable = false)]
    public string Code { get; set; } = string.Empty;

    public int Sort { get; set; } = 100;

    [SugarColumn(Length = 256, IsNullable = true)]
    public string? Remark { get; set; }

    public CommonStatus Status { get; set; } = CommonStatus.Enabled;
}

/// <summary>字典项。显示文本和值即可，不再单独保存编码和名称。</summary>
[SugarTable("SysDictData")]
[SugarIndex("IX_SysDictData_Type_Value", nameof(DictTypeId), OrderByType.Asc, nameof(Value), OrderByType.Asc)]
public class SysDictData : BaseTenantEntity
{
    public long DictTypeId { get; set; }

    [SugarColumn(Length = 256, IsNullable = false)]
    public string Label { get; set; } = string.Empty;

    [SugarColumn(Length = 256, IsNullable = false)]
    public string Value { get; set; } = string.Empty;

    [SugarColumn(Length = 16, IsNullable = true)]
    public string? TagType { get; set; }

    [SugarColumn(Length = 512, IsNullable = true)]
    public string? StyleSetting { get; set; }

    [SugarColumn(Length = 512, IsNullable = true)]
    public string? ClassSetting { get; set; }

    public int Sort { get; set; } = 100;

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? Remark { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? ExtData { get; set; }

    public CommonStatus Status { get; set; } = CommonStatus.Enabled;
}

/// <summary>系统参数配置，按租户隔离。</summary>
[SugarTable("SysConfig", "系统参数配置")]
[SugarIndex("IX_SysConfig_Tenant_Key", nameof(TenantId), OrderByType.Asc, nameof(ConfigKey), OrderByType.Asc)]
public class SysConfig : BaseTenantEntity
{
    [SugarColumn(Length = 100, ColumnDescription = "参数名称")]
    public string ConfigName { get; set; } = string.Empty;

    [SugarColumn(Length = 100, ColumnDescription = "参数键名")]
    public string ConfigKey { get; set; } = string.Empty;

    [SugarColumn(Length = 2000, IsNullable = true, ColumnDescription = "参数键值")]
    public string? ConfigValue { get; set; }

    [SugarColumn(Length = 32, ColumnDescription = "值类型")]
    public string ValueType { get; set; } = "text";

    [SugarColumn(ColumnDescription = "是否系统内置")]
    public bool IsSystem { get; set; }

    [SugarColumn(ColumnDescription = "排序")]
    public int Sort { get; set; } = 100;

    [SugarColumn(ColumnDescription = "状态")]
    public CommonStatus Status { get; set; } = CommonStatus.Enabled;

    [SugarColumn(Length = 500, IsNullable = true, ColumnDescription = "备注")]
    public string? Remark { get; set; }
}
