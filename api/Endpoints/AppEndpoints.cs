using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SenCloud.Api.Data;
using SenCloud.Api.Models;
using SenCloud.Api.Services;

namespace SenCloud.Api.Endpoints;

// Send either "image" (ready-made) or "gitUrl" (SenCloud builds it), not both
public record CreateAppRequest(string Name, string? Image, string? GitUrl, int? Port);

public static partial class AppEndpoints
{
    [GeneratedRegex("^[a-z0-9]([-a-z0-9]*[a-z0-9])?$")]
    private static partial Regex DnsLabel();

    public static void MapAppEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/apps");

        group.MapGet("/", async (SenCloudDbContext db) =>
            await db.Apps.OrderByDescending(a => a.CreatedAt).ToListAsync());

        group.MapGet("/{name}", async (string name, SenCloudDbContext db) =>
            await db.Apps.FirstOrDefaultAsync(a => a.Name == name) is { } found
                ? Results.Ok(found)
                : Results.NotFound());

        // POST /apps — validate, save, then deploy (image) or queue a build (gitUrl)
        group.MapPost("/", async (CreateAppRequest request, SenCloudDbContext db,
            KubernetesDeployer deployer, BuildQueue buildQueue, ILogger<KubernetesDeployer> logger) =>
        {
            var errors = new Dictionary<string, string[]>();

            if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 63 || !DnsLabel().IsMatch(request.Name))
                errors["name"] = ["Use 1-63 lowercase letters, digits or '-', starting and ending with a letter or digit."];

            var hasImage = !string.IsNullOrWhiteSpace(request.Image);
            var hasGitUrl = !string.IsNullOrWhiteSpace(request.GitUrl);

            if (hasImage == hasGitUrl)
                errors["source"] = ["Send either 'image' or 'gitUrl' (exactly one)."];

            if (hasImage && request.Image!.Length > 255)
                errors["image"] = ["Image can be at most 255 characters, e.g. 'nginx' or 'nginx:1.27'."];

            if (hasGitUrl && !IsValidGitUrl(request.GitUrl!))
                errors["gitUrl"] = ["Use a public https URL, e.g. 'https://github.com/user/repo' (max 500 characters)."];

            var port = request.Port ?? 80;
            if (port is < 1 or > 65535)
                errors["port"] = ["Port must be between 1 and 65535."];

            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            if (await db.Apps.AnyAsync(a => a.Name == request.Name))
                return Results.Conflict(new { error = $"An app named '{request.Name}' already exists." });

            var app = new App
            {
                Name = request.Name,
                Image = hasImage ? request.Image!.Trim() : "", // filled in after the build
                GitUrl = hasGitUrl ? request.GitUrl!.Trim() : null,
                Port = port,
            };
            db.Apps.Add(app);
            await db.SaveChangesAsync();

            if (hasGitUrl)
                return await QueueBuildAsync(app, db, buildQueue, deployer);

            return await DeployAndTrackAsync(app, db, deployer, logger, created: true);
        });

        // POST /apps/{name}/deploy — redeploy, or rebuild from the latest commit for Git apps
        group.MapPost("/{name}/deploy", async (string name, SenCloudDbContext db,
            KubernetesDeployer deployer, BuildQueue buildQueue, ILogger<KubernetesDeployer> logger) =>
        {
            var app = await db.Apps.FirstOrDefaultAsync(a => a.Name == name);
            if (app is null)
                return Results.NotFound();

            if (app.GitUrl is not null)
                return await QueueBuildAsync(app, db, buildQueue, deployer);

            return await DeployAndTrackAsync(app, db, deployer, logger, created: false);
        });
    }

    // Only allow absolute https URLs, so nobody can point SenCloud at local files or odd protocols
    private static bool IsValidGitUrl(string url) =>
        url.Length <= 500
        && Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps;

    // Put the app in the build queue and answer straight away: 202 Accepted
    private static async Task<IResult> QueueBuildAsync(App app, SenCloudDbContext db,
        BuildQueue buildQueue, KubernetesDeployer deployer)
    {
        app.Status = AppStatus.Building;
        await db.SaveChangesAsync();
        await buildQueue.EnqueueAsync(app.Id);

        var body = new { app, url = $"http://{deployer.HostFor(app)}" };
        return Results.Accepted($"/apps/{app.Name}", body);
    }

    // Deploy a ready-made image now and keep the status in the database up to date
    private static async Task<IResult> DeployAndTrackAsync(App app, SenCloudDbContext db,
        KubernetesDeployer deployer, ILogger logger, bool created)
    {
        app.Status = AppStatus.Deploying;
        await db.SaveChangesAsync();

        try
        {
            await deployer.DeployAsync(app);
            app.Status = AppStatus.Running;
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Deploying app {AppName} failed", app.Name);
            app.Status = AppStatus.Failed;
            await db.SaveChangesAsync();
            return Results.Problem(
                title: "Deployment failed",
                detail: ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }

        var body = new { app, url = $"http://{deployer.HostFor(app)}" };
        return created ? Results.Created($"/apps/{app.Name}", body) : Results.Ok(body);
    }
}