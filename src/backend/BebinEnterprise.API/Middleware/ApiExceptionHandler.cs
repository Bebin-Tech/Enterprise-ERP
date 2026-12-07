using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using BebinEnterprise.Application.Contracts;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace BebinEnterprise.API.Middleware;

public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger, IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is ApiFault fault)
        {
            context.Response.StatusCode = fault.Status;
            return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = new ProblemDetails { Status = fault.Status, Title = fault.Message, Extensions = { ["code"] = fault.Code, ["traceId"] = context.TraceIdentifier } } });
        }
        if (exception is ValidationException validation)
        {
            context.Response.StatusCode = 400;
            return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = new ValidationProblemDetails(validation.Errors.GroupBy(x => x.PropertyName).ToDictionary(group => group.Key, group => group.Select(x => x.ErrorMessage).ToArray())) { Status = 400, Title = "Check the supplied details." } });
        }
        if (exception is DbUpdateException)
        {
            context.Response.StatusCode = 409;
            return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = new ProblemDetails { Status = 409, Title = "The change conflicts with existing data or resource ownership.", Extensions = { ["traceId"] = context.TraceIdentifier } } });
        }
        logger.LogError("Unhandled API error {ExceptionType}; trace {TraceId}", exception.GetType().Name, context.TraceIdentifier);
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails
            {
                Status = 500, Title = "The request could not be completed.",
                Extensions = { ["traceId"] = context.TraceIdentifier }
            }
        });
    }
}
