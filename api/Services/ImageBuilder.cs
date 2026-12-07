using SenCloud.Api.Models;

namespace SenCloud.Api.Services;

// Turns a Git repository into a Docker image inside the k3d cluster.
public class ImageBuilder(CommandRunner run, IConfiguration config, ILogger<ImageBuilder> logger)
{
    private string ClusterName => config["Kubernetes:ClusterName"] ?? "sencloud";

    public async Task<string> BuildAsync(App app, CancellationToken ct)
    {
        var buildsRoot = Path.Combine(Path.GetTempPath(), "sencloud-builds");
        Directory.CreateDirectory(buildsRoot);
        var workDir = Path.Combine(buildsRoot, $"{app.Name}-{Guid.NewGuid():N}");

        try
        {
            await run.RunAsync("git", ["clone", "--depth", "1", "--", app.GitUrl!, workDir], ct: ct);

            var commit = await run.RunAsync("git", ["rev-parse", "--short", "HEAD"], workDir, ct);
            var image = $"sencloud/{app.Name}:{commit}";

            await run.RunAsync("docker", ["build", "-t", image, "."], workDir, ct);

            await run.RunAsync("k3d", ["image", "import", image, "-c", ClusterName], ct: ct);

            logger.LogInformation("Built {Image} for app {AppName}", image, app.Name);
            return image;
        }
        finally
        {
            try { if (Directory.Exists(workDir)) Directory.Delete(workDir, recursive: true); }
            catch (Exception ex) { logger.LogWarning(ex, "Could not delete {WorkDir}", workDir); }
        }
    }
}