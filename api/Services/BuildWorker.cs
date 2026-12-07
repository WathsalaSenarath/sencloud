using Microsoft.EntityFrameworkCore;
using SenCloud.Api.Data;
using SenCloud.Api.Models;

namespace SenCloud.Api.Services;

/// <summary>
/// Background service that processes queued Git deployments: build the image, then deploy it.
/// </summary>
public class BuildWorker(BuildQueue queue, IServiceScopeFactory scopes, ILogger<BuildWorker> logger)
    : BackgroundService
{
    private static readonly TimeSpan BuildTimeout = TimeSpan.FromMinutes(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var deploymentId in queue.ReadAllAsync(stoppingToken))
        {
            // The worker is a singleton but DbContext is scoped, so each job gets its own scope
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SenCloudDbContext>();
            var builder = scope.ServiceProvider.GetRequiredService<ImageBuilder>();
            var deployer = scope.ServiceProvider.GetRequiredService<KubernetesDeployer>();

            var deployment = await db.Deployments.FirstOrDefaultAsync(d => d.Id == deploymentId, stoppingToken);
            if (deployment is null)
                continue;

            var app = await db.Apps.FirstOrDefaultAsync(a => a.Id == deployment.AppId, stoppingToken);
            if (app?.GitUrl is null)
                continue;

            // Saving each chunk lets clients follow the log while the build is still running
            async Task Log(string text)
            {
                deployment.Log += text;
                await db.SaveChangesAsync(CancellationToken.None);
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            timeout.CancelAfter(BuildTimeout);

            try
            {
                app.Status = AppStatus.Building;
                deployment.Status = DeploymentStatus.Building;
                await Log($"Building {app.GitUrl}\n");

                var result = await builder.BuildAsync(app, Log, timeout.Token);
                deployment.Image = result.Image;
                deployment.CommitSha = result.CommitSha;
                app.Image = result.Image;

                app.Status = AppStatus.Deploying;
                deployment.Status = DeploymentStatus.Deploying;
                await Log($"Deploying {result.Image}\n");

                await deployer.DeployAsync(app, timeout.Token);

                app.Status = AppStatus.Running;
                deployment.MarkSucceeded();
                await Log("Deployment succeeded\n");
                logger.LogInformation("App {AppName} is running with {Image}", app.Name, app.Image);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                var reason = timeout.IsCancellationRequested
                    ? $"Timed out after {BuildTimeout.TotalMinutes} minutes"
                    : ex.Message;

                logger.LogError(ex, "Deployment {DeploymentId} of app {AppName} failed", deployment.Id, app.Name);
                deployment.MarkFailed(reason);

                // A failed redeploy leaves the previous successful version serving traffic
                app.Status = await db.Deployments.AnyAsync(
                    d => d.AppId == app.Id && d.Status == DeploymentStatus.Succeeded, CancellationToken.None)
                    ? AppStatus.Running
                    : AppStatus.Failed;

                await Log($"Deployment failed: {reason}\n");
            }
        }
    }
}