using Microsoft.EntityFrameworkCore;
using SenCloud.Api.Data;
using SenCloud.Api.Models;
using SenCloud.Api.Services;
using SenCloud.Api.Validation;

namespace SenCloud.Api.Endpoints;

/// <summary>Create an app from either a ready-made image or a Git repository (exactly one).</summary>
public record CreateAppRequest(string Name, string? Image, string? GitUrl, int? Port);

public static class AppEndpoints
{
    private static readonly DeploymentStatus[] InProgress =
        [DeploymentStatus.Queued, DeploymentStatus.Building, DeploymentStatus.Deploying];

    public static void MapAppEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/apps");

        group.MapGet("/", async (SenCloudDbContext db) =>
            await db.Apps.OrderByDescending(a => a.CreatedAt).ToListAsync());

        group.MapGet("/{name}", async (string name, SenCloudDbContext db) =>
            await db.Apps.FirstOrDefaultAsync(a => a.Name == name) is { } found
                ? Results.Ok(found)
                : Results.NotFound());

        // Runtime output of the app's current pod, as plain text
        group.MapGet("/{name}/logs", async (string name, int? tail, SenCloudDbContext db,
            KubernetesDeployer deployer, CancellationToken ct) =>
        {
            var app = await db.Apps.FirstOrDefaultAsync(a => a.Name == name, ct);
            if (app is null)
                return Results.NotFound();

            var logs = await deployer.GetLogsAsync(app, Math.Clamp(tail ?? 200, 1, 2000), ct);
            return Results.Text(logs, "text/plain; charset=utf-8");
        });

        group.MapDelete("/{name}", async (string name, SenCloudDbContext db,
            KubernetesDeployer deployer, CancellationToken ct) =>
        {
            var app = await db.Apps.FirstOrDefaultAsync(a => a.Name == name, ct);
            if (app is null)
                return Results.NotFound();

            // A build still running would write to rows that no longer exist
            if (await db.Deployments.AnyAsync(d => d.AppId == app.Id && InProgress.Contains(d.Status), ct))
                return Results.Conflict(new { error = $"'{name}' has a deployment in progress. Try again when it finishes." });

            // Kubernetes first: if it fails, the app stays in the database and the delete can be retried
            await deployer.DeleteAsync(app, ct);

            db.Apps.Remove(app);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        group.MapPost("/", async (CreateAppRequest request, SenCloudDbContext db,
            KubernetesDeployer deployer, BuildQueue buildQueue, ILogger<KubernetesDeployer> logger) =>
        {
            var errors = AppValidation.Validate(request);
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            if (await db.Apps.AnyAsync(a => a.Name == request.Name))
                return Results.Conflict(new { error = $"An app named '{request.Name}' already exists." });

            var hasGitUrl = !string.IsNullOrWhiteSpace(request.GitUrl);
            var app = new App
            {
                Name = request.Name,
                Image = hasGitUrl ? "" : request.Image!.Trim(), // set by the build for Git apps
                GitUrl = hasGitUrl ? request.GitUrl!.Trim() : null,
                Port = request.Port ?? 80,
            };
            db.Apps.Add(app);
            await db.SaveChangesAsync();

            return hasGitUrl
                ? await QueueBuildAsync(app, db, buildQueue, deployer)
                : await DeployImageAsync(app, db, deployer, logger, created: true);
        });

        // Git apps are rebuilt from the latest commit; image apps are re-applied
        group.MapPost("/{name}/deploy", async (string name, SenCloudDbContext db,
            KubernetesDeployer deployer, BuildQueue buildQueue, ILogger<KubernetesDeployer> logger) =>
        {
            var app = await db.Apps.FirstOrDefaultAsync(a => a.Name == name);
            if (app is null)
                return Results.NotFound();

            // One deployment at a time per app, so builds can't race each other
            if (await db.Deployments.AnyAsync(d => d.AppId == app.Id && InProgress.Contains(d.Status)))
                return Results.Conflict(new { error = $"A deployment of '{name}' is already in progress." });

            return app.GitUrl is not null
                ? await QueueBuildAsync(app, db, buildQueue, deployer)
                : await DeployImageAsync(app, db, deployer, logger, created: false);
        });
    }

    private static async Task<IResult> QueueBuildAsync(App app, SenCloudDbContext db,
        BuildQueue buildQueue, KubernetesDeployer deployer)
    {
        var deployment = new Deployment { AppId = app.Id };
        db.Deployments.Add(deployment);
        app.Status = AppStatus.Building;
        await db.SaveChangesAsync();

        await buildQueue.EnqueueAsync(deployment.Id);

        var body = new { app, deploymentId = deployment.Id, url = $"http://{deployer.HostFor(app)}" };
        return Results.Accepted($"/apps/{app.Name}/deployments/{deployment.Id}", body);
    }

    private static async Task<IResult> DeployImageAsync(App app, SenCloudDbContext db,
        KubernetesDeployer deployer, ILogger logger, bool created)
    {
        var deployment = new Deployment
        {
            AppId = app.Id,
            Image = app.Image,
            Status = DeploymentStatus.Deploying,
            Log = $"Deploying {app.Image}\n",
        };
        db.Deployments.Add(deployment);
        app.Status = AppStatus.Deploying;
        await db.SaveChangesAsync();

        try
        {
            await deployer.DeployAsync(app);
            app.Status = AppStatus.Running;
            deployment.MarkSucceeded();
            deployment.Log += "Deployment succeeded\n";
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Deploying app {AppName} failed", app.Name);
            deployment.MarkFailed(ex.Message);
            deployment.Log += $"Deployment failed: {ex.Message}\n";
            app.Status = AppStatus.Failed;
            await db.SaveChangesAsync();
            return Results.Problem(
                title: "Deployment failed",
                detail: ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }

        var body = new { app, deploymentId = deployment.Id, url = $"http://{deployer.HostFor(app)}" };
        return created ? Results.Created($"/apps/{app.Name}", body) : Results.Ok(body);
    }
}