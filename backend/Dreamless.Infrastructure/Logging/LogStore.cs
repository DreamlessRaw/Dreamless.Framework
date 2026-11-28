using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Dreamless.Infrastructure.Logging;

public sealed class LogOptions
{
    /// <summary>为 false 时不记录操作日志。页面上的开关会写回这个值。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Database 写入数据库，File 写入文件。</summary>
    public string Provider { get; set; } = "Database";

    /// <summary>为空时写入业务库。填写后写入这个连接串指向的数据库。</summary>
    public string? ConnectionString { get; set; }

    public string FilePath { get; set; } = "App_Data/logs/operation.log";
}

public sealed class LogDatabase : IDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
    private static int sequence;
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly string? filePath;
    private readonly string settingsPath;
    private bool enabled;

    public LogDatabase(IOptions<LogOptions> options, IHostEnvironment environment)
    {
        var setting = options.Value;
        settingsPath = Path.Combine(environment.ContentRootPath, "appsettings.json");
        enabled = setting.Enabled;
        if (string.Equals(setting.Provider, "File", StringComparison.OrdinalIgnoreCase))
        {
            Provider = "File";
            Target = "文件";
            var path = string.IsNullOrWhiteSpace(setting.FilePath) ? "App_Data/logs/operation.log" : setting.FilePath;
            filePath = Path.IsPathRooted(path) ? path : Path.Combine(environment.ContentRootPath, path);
            Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
            return;
        }

        Provider = "Database";
        if (string.IsNullOrWhiteSpace(setting.ConnectionString))
        {
            Target = "业务数据库";
            return;
        }

        Target = "其他数据库";
        Client = Open(setting.ConnectionString);
        Client.DbMaintenance.CreateDatabase();
        Client.CodeFirst.InitTables(typeof(SysLog));
        Client.Ado.ExecuteCommand("""
            IF COL_LENGTH(N'dbo.SysLog', N'Request') IS NULL ALTER TABLE dbo.SysLog ADD Request NVARCHAR(MAX) NULL;
            IF COL_LENGTH(N'dbo.SysLog', N'Response') IS NULL ALTER TABLE dbo.SysLog ADD Response NVARCHAR(MAX) NULL;
            """);
    }

    public string Provider { get; }

    public string Target { get; }

    public bool Enabled => enabled;

    public void SetEnabled(bool value)
    {
        var text = File.ReadAllText(settingsPath);
        const string mark = "\"Enabled\"";
        var index = text.IndexOf(mark, StringComparison.Ordinal);
        if (index < 0)
        {
            var log = text.IndexOf("\"Log\"", StringComparison.Ordinal);
            var brace = log < 0 ? -1 : text.IndexOf('{', log);
            if (brace < 0)
            {
                throw new InvalidOperationException("appsettings.json 里没有 Log 配置");
            }

            text = text.Insert(brace + 1, $"\n    \"Enabled\": {(value ? "true" : "false")},");
        }
        else
        {
            var start = index + mark.Length;
            while (start < text.Length && text[start] is ' ' or ':' or '\r' or '\n' or '\t')
            {
                start++;
            }

            var length = text.AsSpan(start).StartsWith("true", StringComparison.OrdinalIgnoreCase) ? 4 : 5;
            text = string.Concat(text.AsSpan(0, start), value ? "true" : "false", text.AsSpan(start + length));
        }

        File.WriteAllText(settingsPath, text);
        enabled = value;
    }

    public ISqlSugarClient? Client { get; }

    public async Task AppendAsync(LogWrite entry)
    {
        if (filePath == null)
        {
            return;
        }

        var line = JsonSerializer.Serialize(ToEntity(entry, NextId()), Json);
        await gate.WaitAsync();
        try
        {
            await File.AppendAllTextAsync(filePath, line + Environment.NewLine);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<List<SysLog>> ReadAsync()
    {
        if (filePath == null || !File.Exists(filePath))
        {
            return [];
        }

        await gate.WaitAsync();
        try
        {
            var lines = await File.ReadAllLinesAsync(filePath);
            return lines.TakeLast(8000).Select(Parse).Where(row => row != null).Cast<SysLog>().ToList();
        }
        finally
        {
            gate.Release();
        }
    }

    public void Dispose()
    {
        (Client as IDisposable)?.Dispose();
        gate.Dispose();
    }

    private static SysLog? Parse(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<SysLog>(line, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static SysLog ToEntity(LogWrite entry, long id = 0) => new()
    {
        Id = id,
        TenantId = entry.TenantId,
        UserId = entry.UserId,
        UserName = Clip(entry.UserName, 64),
        Category = Clip(entry.Category, 32) ?? "Operation",
        Method = Clip(entry.Method, 16) ?? string.Empty,
        Path = Clip(entry.Path, 300) ?? string.Empty,
        StatusCode = entry.StatusCode,
        Success = entry.Success,
        Message = Clip(entry.Message, 500),
        Request = Clip(entry.Request, 8000),
        Response = Clip(entry.Response, 8000),
        Ip = Clip(entry.Ip, 64),
        DurationMs = Math.Max(entry.DurationMs, 0),
        CreateTime = entry.CreateTime == default ? DateTime.Now : entry.CreateTime
    };

    private static long NextId() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000 + (uint)Interlocked.Increment(ref sequence) % 1000;

    private static string? Clip(string? value, int length)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var text = value.Trim();
        return text.Length <= length ? text : text[..length];
    }

    private static SqlSugarClient Open(string connection) => new(new ConnectionConfig
    {
        ConnectionString = connection,
        DbType = DbType.SqlServer,
        IsAutoCloseConnection = true,
        InitKeyType = InitKeyType.Attribute,
        ConfigureExternalServices = new ConfigureExternalServices
        {
            EntityService = (property, column) =>
            {
                if (property.PropertyType == typeof(string))
                {
                    column.DataType = "nvarchar";
                }
            }
        }
    });
}

public sealed class LogStore(ISqlSugarClient business, LogDatabase database) : ILogStore
{
    public string Provider => database.Provider;

    public string Target => database.Target;

    public bool Enabled => database.Enabled;

    public void SetEnabled(bool enabled) => database.SetEnabled(enabled);

    private ISqlSugarClient Db => database.Client ?? business;

    public async Task WriteAsync(LogWrite entry)
    {
        if (!database.Enabled)
        {
            return;
        }

        if (database.Provider == "File")
        {
            await database.AppendAsync(entry);
            return;
        }

        await Db.Insertable(LogDatabase.ToEntity(entry)).ExecuteCommandAsync();
    }

    public async Task<PageResult<LogListDto>> ListAsync(LogQuery query, bool allTenants, long tenantId)
    {
        if (database.Provider == "File")
        {
            return Page(Filter(await database.ReadAsync(), query, allTenants, tenantId), query);
        }

        var rows = Db.Queryable<SysLog>();
        if (!allTenants)
        {
            rows = rows.Where(x => x.TenantId == tenantId);
        }

        rows = Narrow(rows, query);
        rows = QueryFilter.Apply(rows, query.FilterClauses);
        rows = query.SortClauses.Count == 0
            ? rows.OrderBy(x => x.Id, OrderByType.Desc)
            : QuerySort.Apply(rows, query.SortClauses);
        var total = await rows.CountAsync();
        var page = await rows.Skip((query.NormalizedPage - 1) * query.NormalizedSize).Take(query.NormalizedSize).ToListAsync();
        return new PageResult<LogListDto> { Total = total, Items = page.Select(Map).ToList() };
    }

    private static ISugarQueryable<SysLog> Narrow(ISugarQueryable<SysLog> rows, LogQuery query)
    {
        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var category = query.Category.Trim();
            rows = rows.Where(x => x.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim();
            rows = rows.Where(x =>
                (x.UserName != null && x.UserName.Contains(keyword))
                || x.Path.Contains(keyword)
                || (x.Message != null && x.Message.Contains(keyword))
                || (x.Request != null && x.Request.Contains(keyword))
                || (x.Response != null && x.Response.Contains(keyword))
                || (x.Ip != null && x.Ip.Contains(keyword)));
        }

        return rows;
    }

    private static List<SysLog> Filter(List<SysLog> rows, LogQuery query, bool allTenants, long tenantId)
    {
        IEnumerable<SysLog> filtered = rows;
        if (!allTenants)
        {
            filtered = filtered.Where(x => x.TenantId == tenantId);
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            filtered = filtered.Where(x => x.Category == query.Category.Trim());
        }

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim();
            filtered = filtered.Where(x =>
                (x.UserName?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false)
                || x.Path.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || (x.Message?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false)
                || (x.Request?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false)
                || (x.Response?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false)
                || (x.Ip?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        foreach (var filter in query.FilterClauses)
        {
            filtered = filtered.Where(row => Match(row, filter));
        }

        return Sort(filtered.ToList(), query.SortClauses);
    }

    private static bool Match(SysLog row, FilterClause filter)
    {
        var property = typeof(SysLog).GetProperty(filter.Field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.IgnoreCase);
        if (property == null || string.IsNullOrWhiteSpace(filter.Value))
        {
            return true;
        }

        var value = property.GetValue(row);
        if (value is DateTime time && filter.ValueTo != null)
        {
            var after = !DateTime.TryParse(filter.Value, out var start) || time >= start;
            var before = !DateTime.TryParse(filter.ValueTo, out var end) || time < end.Date.AddDays(1);
            return after && before;
        }

        if (value is string text)
        {
            return text.Contains(filter.Value, StringComparison.OrdinalIgnoreCase);
        }

        return string.Equals(value?.ToString(), filter.Value, StringComparison.OrdinalIgnoreCase);
    }

    private static List<SysLog> Sort(List<SysLog> rows, IReadOnlyList<SortClause> sorts)
    {
        if (sorts.Count == 0)
        {
            return rows.OrderByDescending(x => x.Id).ToList();
        }

        var sort = sorts[0];
        var property = typeof(SysLog).GetProperty(sort.Field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.IgnoreCase);
        if (property == null)
        {
            return rows.OrderByDescending(x => x.Id).ToList();
        }

        return (sort.Descending
                ? rows.OrderByDescending(x => property.GetValue(x), Comparer<object?>.Default)
                : rows.OrderBy(x => property.GetValue(x), Comparer<object?>.Default))
            .ThenByDescending(x => x.Id)
            .ToList();
    }

    private static PageResult<LogListDto> Page(List<SysLog> rows, LogQuery query)
    {
        return new PageResult<LogListDto>
        {
            Total = rows.Count,
            Items = rows.Skip((query.NormalizedPage - 1) * query.NormalizedSize).Take(query.NormalizedSize).Select(Map).ToList()
        };
    }

    private static LogListDto Map(SysLog row) => new()
    {
        Id = row.Id,
        TenantId = row.TenantId,
        UserId = row.UserId,
        UserName = row.UserName,
        Category = row.Category,
        Method = row.Method,
        Path = row.Path,
        StatusCode = row.StatusCode,
        Success = row.Success,
        Message = row.Message,
        Request = row.Request,
        Response = row.Response,
        Ip = row.Ip,
        DurationMs = row.DurationMs,
        CreateTime = row.CreateTime
    };
}

public sealed class LogService(ILogStore store, ICurrentUser current) : ILogService
{
    public Task<PageResult<LogListDto>> ListAsync(LogQuery query) => store.ListAsync(query, current.IsHostAdmin, current.TenantId);

    public void SetEnabled(bool enabled) => store.SetEnabled(enabled);

    public LogTargetDto Target() => new() { Provider = store.Provider, Target = store.Target, Enabled = store.Enabled };
}
