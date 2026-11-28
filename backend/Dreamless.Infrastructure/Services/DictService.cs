namespace Dreamless.Infrastructure.Services;

public sealed class DictService(
    ISqlSugarClient db,
    ICurrentUser current,
    IFieldAccessService fields,
    ILocalizationService l10n) : IDictService
{
    private const string TypePage = "system:dict";
    private const string DataPage = "system:dict:data";

    public async Task<PageResult<DictTypeListDto>> ListTypesAsync(DictTypeQuery query)
    {
        var q = db.Queryable<SysDictType>();
        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim();
            q = q.Where(t => t.Name.Contains(keyword) || t.Code.Contains(keyword));
        }

        q = QueryFilter.Apply(q, query.FilterClauses);
        q = q.WhereIF(query.Status != null, t => t.Status == query.Status);
        var total = await q.CountAsync();
        q = query.SortClauses.Count == 0
            ? q.OrderBy(t => t.Sort).OrderBy(t => t.Id)
            : QuerySort.Apply(q, query.SortClauses);
        var rows = await q.Skip((query.NormalizedPage - 1) * query.NormalizedSize).Take(query.NormalizedSize).ToListAsync();
        var access = await fields.GetAsync(TypePage);
        return new PageResult<DictTypeListDto>
        {
            Total = total,
            Items = rows.Select(row =>
            {
                var dto = Map(row);
                fields.Mask(dto, access);
                return dto;
            }).ToList()
        };
    }

    public async Task<List<DictTypeOptionDto>> OptionsAsync()
    {
        var rows = await db.Queryable<SysDictType>()
            .Where(t => t.Status == CommonStatus.Enabled)
            .OrderBy(t => t.Sort)
            .OrderBy(t => t.Code)
            .ToListAsync();
        return rows.Select(row => new DictTypeOptionDto { Code = row.Code, Name = row.Name }).ToList();
    }

    public async Task<long> CreateTypeAsync(DictTypeSaveDto dto)
    {
        await EnsureType(dto, 0);
        var entity = new SysDictType { TenantId = current.TenantId, Status = CommonStatus.Enabled };
        await CopyType(dto, entity);
        return await db.Insertable(entity).ExecuteReturnBigIdentityAsync();
    }

    public async Task UpdateTypeAsync(long id, DictTypeSaveDto dto)
    {
        var entity = await db.Queryable<SysDictType>().FirstAsync(t => t.Id == id) ?? throw await NotFound();
        await EnsureType(dto, id);
        await CopyType(dto, entity);
        await db.Updateable(entity).ExecuteCommandAsync();
    }

    public async Task DeleteTypeAsync(long id)
    {
        var entity = await db.Queryable<SysDictType>().FirstAsync(t => t.Id == id) ?? throw await NotFound();
        var data = await db.Queryable<SysDictData>().Where(d => d.DictTypeId == id).ToListAsync();
        foreach (var item in data)
        {
            item.IsDeleted = true;
            await db.Updateable(item).UpdateColumns(d => new { d.IsDeleted, d.UpdateTime, d.UpdateUserId }).ExecuteCommandAsync();
        }

        entity.IsDeleted = true;
        await db.Updateable(entity).UpdateColumns(t => new { t.IsDeleted, t.UpdateTime, t.UpdateUserId }).ExecuteCommandAsync();
    }

    public async Task<PageResult<DictDataListDto>> ListDataAsync(DictDataQuery query)
    {
        if (query.DictTypeId <= 0)
        {
            return new PageResult<DictDataListDto>();
        }

        var q = db.Queryable<SysDictData>().Where(d => d.DictTypeId == query.DictTypeId);
        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim();
            q = q.Where(d => d.Label.Contains(keyword) || d.Value.Contains(keyword));
        }

        q = QueryFilter.Apply(q, query.FilterClauses);
        q = q.WhereIF(query.Status != null, d => d.Status == query.Status);
        var total = await q.CountAsync();
        q = query.SortClauses.Count == 0
            ? q.OrderBy(d => d.Sort).OrderBy(d => d.Id)
            : QuerySort.Apply(q, query.SortClauses);
        var rows = await q.Skip((query.NormalizedPage - 1) * query.NormalizedSize).Take(query.NormalizedSize).ToListAsync();
        var access = await fields.GetAsync(DataPage);
        return new PageResult<DictDataListDto>
        {
            Total = total,
            Items = rows.Select(row =>
            {
                var dto = Map(row);
                fields.Mask(dto, access);
                return dto;
            }).ToList()
        };
    }

    public async Task<long> CreateDataAsync(DictDataSaveDto dto)
    {
        await EnsureData(dto, 0);
        var entity = new SysDictData { TenantId = current.TenantId, DictTypeId = dto.DictTypeId, Status = CommonStatus.Enabled };
        await CopyData(dto, entity);
        return await db.Insertable(entity).ExecuteReturnBigIdentityAsync();
    }

    public async Task UpdateDataAsync(long id, DictDataSaveDto dto)
    {
        var entity = await db.Queryable<SysDictData>().FirstAsync(d => d.Id == id) ?? throw await NotFound();
        dto.DictTypeId = entity.DictTypeId;
        await EnsureData(dto, id);
        await CopyData(dto, entity);
        await db.Updateable(entity).ExecuteCommandAsync();
    }

    public async Task DeleteDataAsync(long id)
    {
        var entity = await db.Queryable<SysDictData>().FirstAsync(d => d.Id == id) ?? throw await NotFound();
        entity.IsDeleted = true;
        await db.Updateable(entity).UpdateColumns(d => new { d.IsDeleted, d.UpdateTime, d.UpdateUserId }).ExecuteCommandAsync();
    }

    private async Task CopyType(DictTypeSaveDto dto, SysDictType entity)
    {
        var access = await fields.GetAsync(TypePage);
        fields.CopyEditable(dto, entity, access);
        entity.TenantId = current.TenantId;
        entity.Name = dto.Name.Trim();
        entity.Code = dto.Code.Trim();
    }

    private async Task CopyData(DictDataSaveDto dto, SysDictData entity)
    {
        var access = await fields.GetAsync(DataPage);
        fields.CopyEditable(dto, entity, access);
        entity.TenantId = current.TenantId;
        entity.DictTypeId = dto.DictTypeId;
        entity.Label = dto.Label.Trim();
        entity.Value = dto.Value.Trim();
    }

    private async Task EnsureType(DictTypeSaveDto dto, long id)
    {
        if (string.IsNullOrWhiteSpace(dto.Code))
        {
            throw new BusinessException(await l10n.T("error.dict.code", "字典编码不能为空"));
        }

        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            throw new BusinessException(await l10n.T("error.dict.name", "字典名称不能为空"));
        }

        var code = dto.Code.Trim();
        if (await db.Queryable<SysDictType>().AnyAsync(t => t.Code == code && t.Id != id))
        {
            throw new BusinessException(await l10n.T("error.dict.exists", "字典编码已存在"));
        }
    }

    private async Task EnsureData(DictDataSaveDto dto, long id)
    {
        var type = await db.Queryable<SysDictType>().FirstAsync(t => t.Id == dto.DictTypeId) ?? throw await NotFound();
        dto.DictTypeId = type.Id;
        if (string.IsNullOrWhiteSpace(dto.Label))
        {
            throw new BusinessException(await l10n.T("error.dict.label", "显示文本不能为空"));
        }

        if (string.IsNullOrWhiteSpace(dto.Value))
        {
            throw new BusinessException(await l10n.T("error.dict.value", "字典值不能为空"));
        }

        var value = dto.Value.Trim();
        if (await db.Queryable<SysDictData>().AnyAsync(d => d.DictTypeId == type.Id && d.Value == value && d.Id != id))
        {
            throw new BusinessException(await l10n.T("error.dict.value.exists", "同一个字典里的值不能重复"));
        }
    }

    private static DictTypeListDto Map(SysDictType row) => new()
    {
        Id = row.Id,
        Name = row.Name,
        Code = row.Code,
        Sort = row.Sort,
        Status = row.Status,
        Remark = row.Remark
    };

    private static DictDataListDto Map(SysDictData row) => new()
    {
        Id = row.Id,
        DictTypeId = row.DictTypeId,
        Label = row.Label,
        Value = row.Value,
        TagType = row.TagType,
        StyleSetting = row.StyleSetting,
        ClassSetting = row.ClassSetting,
        Sort = row.Sort,
        Remark = row.Remark,
        ExtData = row.ExtData,
        Status = row.Status
    };

    private async Task<BusinessException> NotFound() => new(await l10n.T("error.notFound", "数据不存在"), 404);
}
