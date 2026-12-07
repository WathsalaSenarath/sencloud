using Microsoft.EntityFrameworkCore;
using SenCloud.Api.Data;
using SenCloud.Api.Models;

namespace SenCloud.Api.Services;

// Runs in the background for as long as the API is running.
// Takes app IDs from the queue, builds them, then deploys them.
public class BuildWorker(BuildQueue queue, IServiceScopeFactory scopes, ILogger<BuildWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var appId in queue.ReadAllAsync(stoppingToken))
        {
            // A fresh scope per job: its own DbContext, builder and deployer
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SenCloudDbContext>();
            var builder = scope.ServiceProvider.GetRequiredService<ImageBuilder>();
            var deployer = scope.ServiceProvider.GetRequiredService<KubernetesDeployer>();

            var app = await db.Apps.FirstOrDefaultAsync(a => a.Id == appId, stoppingToken);
            if (app is null || app.GitUrl is null)
                continue;

            // Give each build at most 10 minutes
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(10));

            try
            {
                app.Status = AppStatus.Building;
                await db.SaveChangesAsync(stoppingToken);

                app.Image = await builder.BuildAsync(app, timeout.Token);

                app.Status = AppStatus.Deploying;
                await db.SaveChangesAsync(stoppingToken);

                await deployer.DeployAsync(app, timeout.Token);

                app.Status = AppStatus.Running;
                await db.SaveChangesAsync(stoppingToken);
                logger.LogInformation("App {AppName} is running with {Image}", app.Name, app.Image);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Build or deploy of app {AppName} failed", app.Name);
                app.Status = AppStatus.Failed;
                await db.SaveChangesAsync(CancellationToken.None);
            }
        }
    }
}