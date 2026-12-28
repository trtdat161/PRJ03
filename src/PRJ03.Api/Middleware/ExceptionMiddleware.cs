using System.Net;
using System.Text.Json;
using PRJ03.Api.Exceptions;

namespace PRJ03.Api.Middleware;

public class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (NotFoundException exception)
        {
            await WriteError(context, HttpStatusCode.NotFound, exception.Message);
        }
        catch (UnauthorizedException exception)
        {
            await WriteError(context, HttpStatusCode.Unauthorized, exception.Message);
        }
        catch (ConflictException exception)
        {
            await WriteError(context, HttpStatusCode.Conflict, exception.Message);
        }
        catch (BusinessRuleException exception)
        {
            await WriteError(context, HttpStatusCode.BadRequest, exception.Message);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unhandled API error at {Method} {Path}",
                context.Request.Method, context.Request.Path);
            await WriteError(context, HttpStatusCode.InternalServerError,
                "An unexpected error occurred.");
        }
    }

    private static async Task WriteError(HttpContext context, HttpStatusCode status, string message)
    {
        context.Response.StatusCode = (int)status;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(JsonSerializer.Serialize(new
        {
            success = false,
            message
        }));
    }
}
