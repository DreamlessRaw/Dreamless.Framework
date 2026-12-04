using Microsoft.Extensions.Hosting;
using ConfigQuery = Dreamless.Application.Dtos.ConfigQuery;

namespace Dreamless.Infrastructure.Services;

public sealed class ConfigService(
    ISqlSugarClient db,
    ICurrentUser current,
    IFieldAccessService fields,
    IExcelService excel,
    ILocalizationService l10n,
    IHostEnvironment environment) : IConfigService
{
    private const string Page = "system:config";

    private static readonly HashSet<string> AllowedValueTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "text", "textarea", "image", "password", "bool", "number"
    };

    public async Task<PageResult<ConfigListDto>> ListAsync(ConfigQuery query)
    {
        var q = db.Queryable<SysConfig>();
        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim();
            q = q.Where(c => c.ConfigName.Contains(keyword) || c.ConfigKey.Contains(keyword) || (c.ConfigValue != null && c.ConfigValue.Contains(keyword)) || (c.Remark != null && c.Remark.Contains(keyword)));
        }

        q = QueryFilter.Apply(q, query.FilterClauses);
        q = q.WhereIF(query.Status != null, c => c.Status == query.Status);
        q = q.WhereIF(!string.IsNullOrWhiteSpace(query.ValueType), c => c.ValueType == query.ValueType!.Trim());
        var total = await q.CountAsync();
        q = query.SortClauses.Count == 0
            ? q.OrderBy(c => c.Sort).OrderBy(c => c.Id)
            : QuerySort.Apply(q, query.SortClauses);
        var rows = await q
            .Skip((query.NormalizedPage - 1) * query.NormalizedSize)
            .Take(query.NormalizedSize)
            .ToListAsync();
        var access = await fields.GetAsync(Page);
        return new PageResult<ConfigListDto>
        {
            Total = total,
            Items = rows.Select(row =>
            {
                var dto = new ConfigListDto
                {
                    Id = row.Id,
                    ConfigName = row.ConfigName,
                    ConfigKey = row.ConfigKey,
                    ConfigValue = row.ConfigValue,
                    ValueType = row.ValueType,
                    IsSystem = row.IsSystem,
                    Sort = row.Sort,
                    Status = row.Status,
                    Remark = row.Remark,
                    CreateTime = row.CreateTime
                };
                fields.Mask(dto, access);
                return dto;
            }).ToList()
        };
    }

    public async Task<long> CreateAsync(ConfigSaveDto dto)
    {
        var key = await NormalizeKey(dto.ConfigKey);
        await EnsureKey(key, 0);
        var valueType = NormalizeValueType(dto.ValueType);
        await ValidateValue(key, dto.ConfigValue, dto.Status);
        var entity = new SysConfig { TenantId = current.TenantId, Status = CommonStatus.Enabled };
        await Copy(dto, entity, key, valueType);
        return await db.Insertable(entity).ExecuteReturnBigIdentityAsync();
    }

    public async Task UpdateAsync(long id, ConfigSaveDto dto)
    {
        var entity = await db.Queryable<SysConfig>().FirstAsync(c => c.Id == id) ?? throw await NotFound();
        var key = entity.IsSystem ? entity.ConfigKey : await NormalizeKey(dto.ConfigKey);
        var valueType = entity.IsSystem ? entity.ValueType : NormalizeValueType(dto.ValueType);
        await EnsureKey(key, id);
        await ValidateValue(key, dto.ConfigValue, dto.Status);
        var isSystem = entity.IsSystem;
        await Copy(dto, entity, key, valueType);
        entity.IsSystem = isSystem;
        await db.Updateable(entity).ExecuteCommandAsync();
    }

    public async Task DeleteAsync(long id)
    {
        var entity = await db.Queryable<SysConfig>().FirstAsync(c => c.Id == id) ?? throw await NotFound();
        if (entity.IsSystem)
        {
            throw new BusinessException(await l10n.T("error.config.system", "系统内置配置不能删除"));
        }

        entity.IsDeleted = true;
        await db.Updateable(entity).UpdateColumns(c => new { c.IsDeleted, c.UpdateTime, c.UpdateUserId }).ExecuteCommandAsync();
    }

    public async Task<string> SaveLogoAsync(Stream stream, string fileName, string? contentType)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        var allowed = new HashSet<string> { ".png", ".jpg", ".jpeg", ".webp", ".gif", ".svg", ".ico" };
        if (!allowed.Contains(extension) || (contentType is not null && !contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) && contentType != "application/octet-stream"))
        {
            throw new BusinessException(await l10n.T("error.avatar.type", "请上传图片文件"));
        }

        var directory = Path.Combine(environment.ContentRootPath, "App_Data", "logos");
        Directory.CreateDirectory(directory);
        var stored = $"{Guid.NewGuid():N}{extension}";
        var path = Path.Combine(directory, stored);
        await using var output = File.Create(path);
        await stream.CopyToAsync(output);
        if (output.Length > 2 * 1024 * 1024)
        {
            output.Close();
            File.Delete(path);
            throw new BusinessException(await l10n.T("error.config.logoSize", "Logo 图片不能超过 2MB"));
        }

        return $"/api/files/logos/{stored}";
    }

    public async Task<SiteConfigDto> GetPublicSiteAsync(string? tenantCode)
    {
        var code = string.IsNullOrWhiteSpace(tenantCode) ? "default" : tenantCode.Trim();
        var tenant = await db.Queryable<SysTenant>()
            .ClearFilter()
            .Where(t => t.Code == code && t.IsDeleted == false && t.Status == CommonStatus.Enabled)
            .FirstAsync();
        if (tenant == null)
        {
            return new SiteConfigDto();
        }

        var rows = await db.Queryable<SysConfig>()
            .ClearFilter()
            .Where(c => c.TenantId == tenant.Id && c.IsDeleted == false && c.Status == CommonStatus.Enabled)
            .ToListAsync();
        return ToSiteConfig(rows);
    }

    public async Task<SiteConfigDto> GetSiteAsync()
    {
        var rows = await db.Queryable<SysConfig>()
            .Where(c => c.Status == CommonStatus.Enabled)
            .ToListAsync();
        return ToSiteConfig(rows);
    }

    public async Task<string> GetDefaultPasswordAsync()
    {
        var row = await db.Queryable<SysConfig>()
            .Where(c => c.ConfigKey == SystemConfigKeys.DefaultPassword && c.Status == CommonStatus.Enabled)
            .FirstAsync();
        var value = row?.ConfigValue?.Trim();
        return string.IsNullOrWhiteSpace(value) || value.Length < 6 ? "Admin@123456" : value;
    }

    public async Task<byte[]> ExportAsync(ConfigQuery query)
    {
        query.Page = 1;
        query.PageSize = 200;
        var all = new List<ConfigListDto>();
        while (all.Count < 20000)
        {
            var page = await ListAsync(query);
            all.AddRange(page.Items);
            if (all.Count >= page.Total || page.Items.Count == 0)
            {
                break;
            }

            query.Page++;
        }

        return await excel.ExportAsync(all, Page);
    }

    public Task<byte[]> TemplateAsync() => excel.TemplateAsync<ConfigImportDto>(Page);

    public async Task<ImportResultDto> ImportAsync(Stream stream)
    {
        var read = await excel.ReadAsync<ConfigImportDto>(stream, Page);
        if (read.Errors.Count > 0)
        {
            return new ImportResultDto { Failed = read.Errors.Count, Errors = read.Errors };
        }

        var success = 0;
        foreach (var row in read.Rows)
        {
            var dto = new ConfigSaveDto
            {
                ConfigName = row.ConfigName,
                ConfigKey = row.ConfigKey,
                ConfigValue = row.ConfigValue,
                ValueType = NormalizeValueType(row.ValueType),
                Sort = row.Sort,
                Status = ValueParser.Status(row.Status),
                Remark = row.Remark
            };
            var key = row.ConfigKey.Trim();
            var existing = await db.Queryable<SysConfig>().FirstAsync(c => c.ConfigKey == key);
            if (existing == null)
            {
                await CreateAsync(dto);
            }
            else
            {
                await UpdateAsync(existing.Id, dto);
            }

            success++;
        }

        return new ImportResultDto { Success = success };
    }

    private static SiteConfigDto ToSiteConfig(List<SysConfig> rows)
    {
        var map = rows.ToDictionary(c => c.ConfigKey, c => c.ConfigValue, StringComparer.OrdinalIgnoreCase);
        var siteName = map.GetValueOrDefault(SystemConfigKeys.SiteName)?.Trim();
        var siteSubtitle = map.GetValueOrDefault(SystemConfigKeys.SiteSubtitle)?.Trim();
        var siteLogo = map.GetValueOrDefault(SystemConfigKeys.SiteLogo)?.Trim();
        var copyright = map.GetValueOrDefault(SystemConfigKeys.Copyright)?.Trim();
        return new SiteConfigDto
        {
            SiteName = string.IsNullOrWhiteSpace(siteName) ? "Dreamless" : siteName,
            SiteSubtitle = siteSubtitle ?? string.Empty,
            SiteLogo = string.IsNullOrWhiteSpace(siteLogo) ? null : siteLogo,
            Copyright = string.IsNullOrWhiteSpace(copyright) ? null : copyright
        };
    }

    private async Task Copy(ConfigSaveDto dto, SysConfig entity, string key, string valueType)
    {
        var access = await fields.GetAsync(Page);
        fields.CopyEditable(dto, entity, access);
        entity.TenantId = current.TenantId;
        var name = dto.ConfigName.Trim();
        if (name.Length is < 1 or > 100)
        {
            throw new BusinessException(await l10n.T("error.config.name", "参数名称不能为空"));
        }

        entity.ConfigName = name;
        entity.ConfigKey = key;
        entity.ValueType = valueType;
        entity.ConfigValue = string.IsNullOrWhiteSpace(dto.ConfigValue) ? null : dto.ConfigValue.Trim();
    }

    private async Task<string> NormalizeKey(string? raw)
    {
        var key = raw?.Trim() ?? string.Empty;
        if (key.Length is < 1 or > 100)
        {
            throw new BusinessException(await l10n.T("error.config.key", "参数键名不能为空"));
        }

        return key;
    }

    private static string NormalizeValueType(string? raw)
    {
        var value = raw?.Trim().ToLowerInvariant();
        return !string.IsNullOrWhiteSpace(value) && AllowedValueTypes.Contains(value) ? value : "text";
    }

    private async Task ValidateValue(string key, string? value, CommonStatus status)
    {
        if (key.Equals(SystemConfigKeys.DefaultPassword, StringComparison.OrdinalIgnoreCase)
            && status == CommonStatus.Enabled
            && (string.IsNullOrWhiteSpace(value) || value.Trim().Length < 6))
        {
            throw new BusinessException(await l10n.T("error.password.short", "密码至少 6 位"));
        }
    }

    private async Task EnsureKey(string key, long id)
    {
        if (await db.Queryable<SysConfig>().AnyAsync(c => c.ConfigKey == key && c.Id != id))
        {
            throw new BusinessException(await l10n.T("error.config.exists", "参数键名已存在"));
        }
    }

    private async Task<BusinessException> NotFound() => new(await l10n.T("error.config.missing", "系统配置不存在"), 404);
}
