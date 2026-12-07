using SenCloud.Api.Models;

namespace SenCloud.Api.Services;

public record BuildResult(string Image, string CommitSha);

/// <summary>
/// Builds a Docker image from an app's Git repository and loads it into the k3d cluster.
/// </summary>
public class ImageBuilder(CommandRunner run, IConfiguration config, ILogger<ImageBuilder> logger)
{
    private string ClusterName => config["Kubernetes:ClusterName"] ?? "sencloud";

    public async Task<BuildResult> BuildAsync(App app, Func<string, Task> log, CancellationToken ct)
    {
        var buildsRoot = Path.Combine(Path.GetTempPath(), "sencloud-builds");
        Directory.CreateDirectory(buildsRoot);
        var workDir = Path.Combine(buildsRoot, $"{app.Name}-{Guid.NewGuid():N}");

        try
        {
            // A shallow clone is enough to build and much faster for large repositories
            await run.RunAsync("git", ["clone", "--depth", "1", "--", app.GitUrl!, workDir], log: log, ct: ct);

            var commit = await run.RunAsync("git", ["rev-parse", "--short", "HEAD"], workDir, log, ct);

            // Tagging by commit makes every running image traceable to its source
            var image = $"sencloud/{app.Name}:{commit}";

            await run.RunAsync("docker", ["build", "-t", image, "."], workDir, log, ct);
            await run.RunAsync("k3d", ["image", "import", image, "-c", ClusterName], log: log, ct: ct);

            logger.LogInformation("Built {Image} for app {AppName}", image, app.Name);
            return new BuildResult(image, commit);
        }
        finally
        {
            try { if (Directory.Exists(workDir)) Directory.Delete(workDir, recursive: true); }
            catch (Exception ex) { logger.LogWarning(ex, "Could not delete {WorkDir}", workDir); }
        }
    }
}