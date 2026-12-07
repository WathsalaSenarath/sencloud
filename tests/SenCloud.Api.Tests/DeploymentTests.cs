using SenCloud.Api.Models;
using Xunit;

namespace SenCloud.Api.Tests;

public class DeploymentTests
{
    [Fact]
    public void MarkSucceeded_SetsStatusAndFinishTime()
    {
        var deployment = new Deployment { Status = DeploymentStatus.Deploying };

        deployment.MarkSucceeded();

        Assert.Equal(DeploymentStatus.Succeeded, deployment.Status);
        Assert.NotNull(deployment.FinishedAt);
        Assert.Null(deployment.Error);
    }

    [Fact]
    public void MarkFailed_RecordsTheError()
    {
        var deployment = new Deployment();

        deployment.MarkFailed("docker build failed");

        Assert.Equal(DeploymentStatus.Failed, deployment.Status);
        Assert.Equal("docker build failed", deployment.Error);
        Assert.NotNull(deployment.FinishedAt);
    }

    [Fact]
    public void MarkFailed_TruncatesErrorsToTheColumnSize()
    {
        var deployment = new Deployment();

        deployment.MarkFailed(new string('x', Deployment.MaxErrorLength + 500));

        Assert.Equal(Deployment.MaxErrorLength, deployment.Error!.Length);
    }
}