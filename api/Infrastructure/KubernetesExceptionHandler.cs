using k8s.Autorest;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SenCloud.Api.Infrastructure;

namespace SenCloud.Api.Infrastructure;

/// <summary>
/// Maps failures talking to the Kubernetes API to 502 Bad Gateway: the request was valid,
/// but a system SenCloud depends on did not respond correctly.
/// </summary>
public class KubernetesExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<KubernetesExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken ct)
    {
        // The Kubernetes client is the API's only outbound HTTP dependency
        if (exception is not (HttpOperationException or HttpRequestException))
            return false;

        logger.LogError(exception, "Kubernetes request failed");
        context.Response.StatusCode = StatusCodes.Status502BadGateway;

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status502BadGateway,
                Title = "Kubernetes is unavailable",
                Detail = "SenCloud could not reach the Kubernetes API. Check that the cluster is running.",
            },
        });
    }
}