namespace SenCloud.Api.Models;

public enum DeploymentStatus
{
    Queued,
    Building,
    Deploying,
    Succeeded,
    Failed
}

/// <summary>
/// A single attempt to deploy an app. Kept as history; App.Status reflects what is live now.
/// </summary>
public class Deployment
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid AppId { get; set; }

    public DeploymentStatus Status { get; set; } = DeploymentStatus.Queued;

    // Null until the build finishes for Git deployments
    public string? Image { get; set; }

    // Git deployments only
    public string? CommitSha { get; set; }

    public string Log { get; set; } = "";

    // Short failure reason for lists; the full detail is in Log
    public string? Error { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? FinishedAt { get; set; }

    public const int MaxErrorLength = 2000;

    public void MarkSucceeded()
    {
        Status = DeploymentStatus.Succeeded;
        FinishedAt = DateTime.UtcNow;
    }

    public void MarkFailed(string error)
    {
        Status = DeploymentStatus.Failed;
        Error = error.Length <= MaxErrorLength ? error : error[..MaxErrorLength];
        FinishedAt = DateTime.UtcNow;
    }
}