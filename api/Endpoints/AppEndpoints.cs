using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SenCloud.Api.Data;
using SenCloud.Api.Models;
using SenCloud.Api.Services; 

namespace SenCloud.Api.Endpoints;

public record CreateAppRequest(string Name, string Image, int? Port);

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

        // POST /apps — validate, save, then deploy
        group.MapPost("/", async (CreateAppRequest request, SenCloudDbContext db,
            KubernetesDeployer deployer, ILogger<KubernetesDeployer> logger) => 
        {
            var errors = new Dictionary<string, string[]>();

            if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 63 || !DnsLabel().IsMatch(request.Name))
                errors["name"] = ["Use 1-63 lowercase letters, digits or '-', starting and ending with a letter or digit."];

            if (string.IsNullOrWhiteSpace(request.Image) || request.Image.Length > 255)
                errors["image"] = ["Image is required (max 255 characters), e.g. 'nginx' or 'nginx:1.27'."];

            var port = request.Port ?? 80;
            if (port is < 1 or > 65535)
                errors["port"] = ["Port must be between 1 and 65535."];

            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            if (await db.Apps.AnyAsync(a => a.Name == request.Name))
                return Results.Conflict(new { error = $"An app named '{request.Name}' already exists." });

            var app = new App { Name = request.Name, Image = request.Image.Trim(), Port = port };
            db.Apps.Add(app);
            await db.SaveChangesAsync();

            return await DeployAndTrackAsync(app, db, deployer, logger, created: true); 
        });

        //POST /apps/{name}/deploy — (re)deploy an app that already exists
        group.MapPost("/{name}/deploy", async (string name, SenCloudDbContext db,
            KubernetesDeployer deployer, ILogger<KubernetesDeployer> logger) =>
        {
            var app = await db.Apps.FirstOrDefaultAsync(a => a.Name == name);
            if (app is null)
                return Results.NotFound();

            return await DeployAndTrackAsync(app, db, deployer, logger, created: false);
        });
    }

    // deploy to Kubernetes and keep the status in the database up to date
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