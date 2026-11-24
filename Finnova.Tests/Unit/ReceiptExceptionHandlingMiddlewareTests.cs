using System.Text.Json;
using Finnova.AccountsService.Middlewares;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Finnova.Tests.Unit;

public sealed class ReceiptExceptionHandlingMiddlewareTests
{
    [Fact]
    public async Task Receipt_unexpected_failure_returns_generic_500_problem_details()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/receipts";
        await using var body = new MemoryStream();
        context.Response.Body = body;

        var middleware = new ExceptionHandlingMiddleware(_ => throw new InvalidOperationException("internal details"));
        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        body.Position = 0;
        using var json = await JsonDocument.ParseAsync(body);
        Assert.Equal("ERR-RCP-500", json.RootElement.GetProperty("code").GetString());
        Assert.Equal("ERR-RCP-500", json.RootElement.GetProperty("title").GetString());
        Assert.Equal("An unexpected error occurred.", json.RootElement.GetProperty("detail").GetString());
        Assert.DoesNotContain("internal details", await ReadBodyAsync(body));
    }

    private static async Task<string> ReadBodyAsync(Stream body)
    {
        body.Position = 0;
        using var reader = new StreamReader(body, leaveOpen: true);
        return await reader.ReadToEndAsync();
    }
}
