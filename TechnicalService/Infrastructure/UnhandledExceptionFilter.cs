using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using TechnicalService.Models;
namespace TechnicalService.Infrastructure;

public sealed class UnhandledExceptionFilter(ILogger<UnhandledExceptionFilter> logger) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is OperationCanceledException && context.HttpContext.RequestAborted.IsCancellationRequested) return;
        logger.LogError(context.Exception, "Request {TraceId} failed at {Path}", context.HttpContext.TraceIdentifier, context.HttpContext.Request.Path);
        context.Result = new ViewResult
        {
            ViewName = "~/Views/Shared/Error.cshtml",
            StatusCode = StatusCodes.Status500InternalServerError,
            ViewData = new Microsoft.AspNetCore.Mvc.ViewFeatures.ViewDataDictionary<ErrorViewModel>(
                new Microsoft.AspNetCore.Mvc.ModelBinding.EmptyModelMetadataProvider(), context.ModelState)
            { Model = new ErrorViewModel { RequestId = context.HttpContext.TraceIdentifier } }
        };
        context.ExceptionHandled = true;
    }
}
