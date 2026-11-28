using System.Diagnostics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Dreamless.Application.Abstractions;
using Dreamless.Application.Dtos;
using Dreamless.Application.Security;
using Dreamless.Core.Entities;
using SqlSugar;

namespace Dreamless.WebApi.Middleware;

public sealed class AuditLogMiddleware(RequestDelegate next)
{
    public async Task Invoke(HttpContext context, ILogStore logs, ICurrentUser current, ISqlSugarClient db, ILogger<AuditLogMiddleware> logger)
    {
        if (!logs.Enabled || !ShouldLog(context.Request))
        {
            await next(context);
            return;
        }

        var started = Stopwatch.GetTimestamp();
        var requestText = await ReadRequest(context.Request);
        string? loginName = null;
        long loginTenant = 0;
        if (context.Request.Path.StartsWithSegments("/api/auth/login"))
        {
            (loginName, var tenantCode) = ReadLogin(requestText);
            if (!string.IsNullOrWhiteSpace(tenantCode))
            {
                var tenant = await db.Queryable<SysTenant>().FirstAsync(t => t.Code == tenantCode);
                loginTenant = tenant?.Id ?? 0;
            }
        }

        var originalBody = context.Response.Body;
        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        try
        {
            await next(context);
        }
        finally
        {
            var responseText = await ReadResponse(context.Response, buffer);
            buffer.Position = 0;
            await buffer.CopyToAsync(originalBody);
            context.Response.Body = originalBody;
            try
            {
                await logs.WriteAsync(Build(context, current, loginName, loginTenant, started, requestText, responseText));
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "写入操作日志失败");
            }
        }
    }

    private static bool ShouldLog(HttpRequest request)
    {
        if (!request.Path.StartsWithSegments("/api"))
        {
            return false;
        }

        if (request.Method is "GET" or "HEAD" or "OPTIONS")
        {
            return false;
        }

        return !request.Path.StartsWithSegments("/api/auth/refresh");
    }

    private static LogWrite Build(HttpContext context, ICurrentUser current, string? loginName, long loginTenant, long started, string? requestText, string? responseText)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        var status = context.Response.StatusCode;
        var login = path.Contains("/auth/login", StringComparison.OrdinalIgnoreCase);
        var logout = path.Contains("/auth/logout", StringComparison.OrdinalIgnoreCase);
        var success = status is >= 200 and < 400;
        var category = status >= 500 ? "Exception" : login ? "Login" : "Operation";
        var message = login ? (success ? "登录成功" : "登录失败") : logout ? "退出登录" : success ? "操作成功" : "请求失败";
        return new LogWrite
        {
            TenantId = current.IsAuthenticated ? current.TenantId : loginTenant,
            UserId = current.IsAuthenticated ? current.UserId : null,
            UserName = current.IsAuthenticated && !string.IsNullOrWhiteSpace(current.UserName) ? current.UserName : loginName,
            Category = category,
            Method = context.Request.Method,
            Path = path,
            StatusCode = status,
            Success = success,
            Message = message,
            Request = requestText,
            Response = responseText,
            Ip = ClientIp(context),
            DurationMs = (int)Math.Min(int.MaxValue, Stopwatch.GetElapsedTime(started).TotalMilliseconds)
        };
    }

    private static async Task<string?> ReadRequest(HttpRequest request)
    {
        var query = string.IsNullOrWhiteSpace(request.QueryString.Value) ? null : "查询: " + request.QueryString.Value;
        string? body = null;
        var type = request.ContentType ?? string.Empty;
        if (type.Contains("multipart/", StringComparison.OrdinalIgnoreCase) || IsBinary(type))
        {
            body = $"[文件 {type} {request.ContentLength ?? 0} bytes]";
        }
        else if (request.ContentLength is not 0)
        {
            try
            {
                request.EnableBuffering();
                request.Body.Position = 0;
                using var reader = new StreamReader(request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
                var raw = await reader.ReadToEndAsync();
                request.Body.Position = 0;
                body = Limit(Redact(raw));
            }
            catch (Exception)
            {
                request.Body.Position = 0;
            }
        }

        if (query == null) return body;
        if (body == null) return query;
        return Limit(query + "\n" + body);
    }

    private static async Task<string?> ReadResponse(HttpResponse response, MemoryStream buffer)
    {
        var type = response.ContentType ?? string.Empty;
        if (buffer.Length == 0)
        {
            return null;
        }

        if (IsBinary(type) || response.Headers.ContentDisposition.ToString().Contains("attachment", StringComparison.OrdinalIgnoreCase))
        {
            return $"[文件 {type} {buffer.Length} bytes]";
        }

        buffer.Position = 0;
        using var reader = new StreamReader(buffer, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        var raw = await reader.ReadToEndAsync();
        return Limit(Redact(raw));
    }

    private static (string? UserName, string? TenantCode) ReadLogin(string? requestText)
    {
        if (string.IsNullOrWhiteSpace(requestText))
        {
            return (null, null);
        }

        var jsonStart = requestText.IndexOf('{');
        if (jsonStart < 0)
        {
            return (null, null);
        }

        try
        {
            using var doc = JsonDocument.Parse(requestText[jsonStart..]);
            return (Text(doc.RootElement, "userName"), Text(doc.RootElement, "tenantCode"));
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }

    private static bool IsBinary(string contentType) =>
        contentType.Contains("octet-stream", StringComparison.OrdinalIgnoreCase)
        || contentType.Contains("spreadsheet", StringComparison.OrdinalIgnoreCase)
        || contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
        || contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)
        || contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase);

    private static string? Limit(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return text.Length <= 8000 ? text : text[..8000] + "\n…已截断";
    }

    private static readonly HashSet<string> Secrets = new(StringComparer.OrdinalIgnoreCase)
    {
        "password", "oldPassword", "newPassword", "refreshToken", "accessToken", "token", "passwordHash", "authorization"
    };

    private static string Redact(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
            {
                WriteRedacted(writer, doc.RootElement);
            }

            return Encoding.UTF8.GetString(stream.ToArray());
        }
        catch (JsonException)
        {
            return text;
        }
    }

    private static void WriteRedacted(Utf8JsonWriter writer, JsonElement element, string? name = null)
    {
        if (name != null && Secrets.Contains(name))
        {
            writer.WriteStringValue("***");
            return;
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject())
                {
                    writer.WritePropertyName(property.Name);
                    WriteRedacted(writer, property.Value, property.Name);
                }

                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                {
                    WriteRedacted(writer, item);
                }

                writer.WriteEndArray();
                break;
            default:
                element.WriteTo(writer);
                break;
        }
    }

    private static string? Text(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string? ClientIp(HttpContext context)
    {
        var forwarded = context.Request.Headers["X-Forwarded-For"].ToString();
        if (!string.IsNullOrWhiteSpace(forwarded))
        {
            return forwarded.Split(',')[0].Trim();
        }

        return context.Connection.RemoteIpAddress?.ToString();
    }
}
