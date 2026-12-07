using Microsoft.EntityFrameworkCore;
using SenCloud.Api.Data;
using SenCloud.Api.Models;

namespace SenCloud.Api.Endpoints;

public record DeploymentSummary(
    Guid Id, DeploymentStatus Status, string? Image, string? CommitSha,
    string? Error, DateTime CreatedAt, DateTime? FinishedAt);

public static class DeploymentEndpoints
{
    public static void MapDeploymentEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/apps/{name}/deployments");

        // Logs are left out of the list to keep the response small
        group.MapGet("/", async (string name, SenCloudDbContext db) =>
        {
            var app = await db.Apps.FirstOrDefaultAsync(a => a.Name == name);
            if (app is null)
                return Results.NotFound();

            var deployments = await db.Deployments
                .Where(d => d.AppId == app.Id)
                .OrderByDescending(d => d.CreatedAt)
                .Take(50)
                .Select(d => new DeploymentSummary(
                    d.Id, d.Status, d.Image, d.CommitSha, d.Error, d.CreatedAt, d.FinishedAt))
                .ToListAsync();

            return Results.Ok(deployments);
        });

        group.MapGet("/{id:guid}", async (string name, Guid id, SenCloudDbContext db) =>
            await FindAsync(name, id, db) is { } deployment
                ? Results.Ok(deployment)
                : Results.NotFound());

        // Plain text reads naturally in a terminal or browser
        group.MapGet("/{id:guid}/log", async (string name, Guid id, SenCloudDbContext db) =>
            await FindAsync(name, id, db) is { } deployment
                ? Results.Text(deployment.Log, "text/plain; charset=utf-8")
                : Results.NotFound());
    }

    // Matching on app name as well as ID keeps each app's URLs scoped to its own deployments
    private static Task<Deployment?> FindAsync(string name, Guid id, SenCloudDbContext db) =>
        (from d in db.Deployments
         join a in db.Apps on d.AppId equals a.Id
         where d.Id == id && a.Name == name
         select d).FirstOrDefaultAsync();
}