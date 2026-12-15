using FormationFootball.Api.Middleware;
using Microsoft.AspNetCore.Http;

namespace FormationFootball.Tests;

public class CorrelationIdMiddlewareTests
{
    [Fact]
    public async Task PreservesValidClientIdAndSetsItBeforeCallingNext()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = "request-123";
        string? idSeenByNext = null;
        var middleware = new CorrelationIdMiddleware(httpContext =>
        {
            idSeenByNext = httpContext.Response.Headers[CorrelationIdMiddleware.HeaderName].ToString();
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(context);

        Assert.Equal("request-123", context.Response.Headers[CorrelationIdMiddleware.HeaderName].ToString());
        Assert.Equal("request-123", context.TraceIdentifier);
        Assert.Equal("request-123", idSeenByNext);
    }

    [Fact]
    public async Task AcceptsMaximumLengthClientId()
    {
        var context = new DefaultHttpContext();
        var clientId = new string('x', 64);
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = clientId;
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);

        Assert.Equal(clientId, context.Response.Headers[CorrelationIdMiddleware.HeaderName].ToString());
    }

    [Fact]
    public async Task GeneratesUuidWhenClientIdIsMissingOrInvalid()
    {
        foreach (var clientId in new string?[] { null, "", new string('x', 65), "bad\u0001id" })
        {
            var context = new DefaultHttpContext();
            if (clientId is not null)
                context.Request.Headers[CorrelationIdMiddleware.HeaderName] = clientId;
            var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);

            await middleware.InvokeAsync(context);

            var generatedId = context.Response.Headers[CorrelationIdMiddleware.HeaderName].ToString();
            Assert.True(Guid.TryParseExact(generatedId, "D", out _));
            Assert.Equal(generatedId, context.TraceIdentifier);
        }
    }
}
