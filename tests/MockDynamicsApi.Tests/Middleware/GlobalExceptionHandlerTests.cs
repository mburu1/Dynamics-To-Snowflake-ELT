using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using MockDynamicsApi.Exceptions;
using MockDynamicsApi.Middleware;
using Xunit;

namespace MockDynamicsApi.Tests.Middleware;

public class GlobalExceptionHandlerTests
{
    private static GlobalExceptionHandler CreateSut() => new(NullLogger<GlobalExceptionHandler>.Instance);

    private static DefaultHttpContext CreateHttpContext(string path = "/api/accounts/123")
    {
        var context = new DefaultHttpContext
        {
            Response = { Body = new MemoryStream() }
        };
        context.Request.Path = path;
        return context;
    }

    private static async Task<ProblemDetails> ReadProblemDetailsAsync(DefaultHttpContext context)
    {
        context.Response.Body.Position = 0;
        return (await JsonSerializer.DeserializeAsync<ProblemDetails>(context.Response.Body))!;
    }

    [Fact]
    public async Task TryHandleAsync_NotFoundException_WritesNotFoundProblemDetails()
    {
        var sut = CreateSut();
        var httpContext = CreateHttpContext();
        var exception = new NotFoundException("Account", Guid.NewGuid());

        var handled = await sut.TryHandleAsync(httpContext, exception, CancellationToken.None);

        handled.Should().BeTrue();
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status404NotFound);

        var problem = await ReadProblemDetailsAsync(httpContext);
        problem.Status.Should().Be(StatusCodes.Status404NotFound);
        problem.Title.Should().Be("Resource not found");
        problem.Detail.Should().Be(exception.Message);
        problem.Instance.Should().Be("/api/accounts/123");
    }

    [Fact]
    public async Task TryHandleAsync_UnexpectedException_WritesInternalServerErrorProblemDetails()
    {
        var sut = CreateSut();
        var httpContext = CreateHttpContext();
        var exception = new InvalidOperationException("boom");

        var handled = await sut.TryHandleAsync(httpContext, exception, CancellationToken.None);

        handled.Should().BeTrue();
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);

        var problem = await ReadProblemDetailsAsync(httpContext);
        problem.Status.Should().Be(StatusCodes.Status500InternalServerError);
        problem.Title.Should().Be("An unexpected error occurred");
        problem.Detail.Should().Be("boom");
    }

    [Fact]
    public async Task TryHandleAsync_AlwaysReportsExceptionAsHandled()
    {
        var sut = CreateSut();
        var httpContext = CreateHttpContext();

        var handled = await sut.TryHandleAsync(httpContext, new Exception("anything"), CancellationToken.None);

        handled.Should().BeTrue();
    }
}
