using SenCloud.Api.Endpoints;
using SenCloud.Api.Validation;
using Xunit;

namespace SenCloud.Api.Tests;

public class AppValidationTests
{
    [Theory]
    [InlineData("a")]
    [InlineData("hello")]
    [InlineData("my-app")]
    [InlineData("app2")]
    [InlineData("2app")]
    public void IsValidName_AcceptsDnsLabels(string name) =>
        Assert.True(AppValidation.IsValidName(name));

    [Theory]
    [InlineData("")]
    [InlineData("My-App")]
    [InlineData("my app")]
    [InlineData("my_app")]
    [InlineData("-app")]
    [InlineData("app-")]
    [InlineData("app.example")]
    public void IsValidName_RejectsInvalidLabels(string name) =>
        Assert.False(AppValidation.IsValidName(name));

    [Fact]
    public void IsValidName_EnforcesKubernetesLengthLimit()
    {
        Assert.True(AppValidation.IsValidName(new string('a', AppValidation.MaxNameLength)));
        Assert.False(AppValidation.IsValidName(new string('a', AppValidation.MaxNameLength + 1)));
    }

    [Theory]
    [InlineData("https://github.com/user/repo")]
    [InlineData("https://gitlab.com/group/project.git")]
    public void IsValidGitUrl_AcceptsHttpsUrls(string url) =>
        Assert.True(AppValidation.IsValidGitUrl(url));

    [Theory]
    [InlineData("http://github.com/user/repo")]
    [InlineData("file:///etc/passwd")]
    [InlineData("git@github.com:user/repo.git")]
    [InlineData("ssh://github.com/user/repo")]
    [InlineData("not a url")]
    [InlineData("")]
    public void IsValidGitUrl_RejectsOtherSchemesAndJunk(string url) =>
        Assert.False(AppValidation.IsValidGitUrl(url));

    [Fact]
    public void IsValidGitUrl_RejectsOverlongUrls()
    {
        var url = "https://github.com/" + new string('a', AppValidation.MaxGitUrlLength);
        Assert.False(AppValidation.IsValidGitUrl(url));
    }

    [Fact]
    public void Validate_AcceptsImageApp() =>
        Assert.Empty(AppValidation.Validate(new CreateAppRequest("web", "nginx", null, null)));

    [Fact]
    public void Validate_AcceptsGitApp() =>
        Assert.Empty(AppValidation.Validate(
            new CreateAppRequest("web", null, "https://github.com/user/repo", 8080)));

    [Fact]
    public void Validate_RequiresExactlyOneSource()
    {
        var both = AppValidation.Validate(
            new CreateAppRequest("web", "nginx", "https://github.com/user/repo", null));
        var neither = AppValidation.Validate(new CreateAppRequest("web", null, null, null));

        Assert.Contains("source", both.Keys);
        Assert.Contains("source", neither.Keys);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(65536)]
    public void Validate_RejectsOutOfRangePorts(int port) =>
        Assert.Contains("port", AppValidation.Validate(
            new CreateAppRequest("web", "nginx", null, port)).Keys);

    [Fact]
    public void Validate_ReportsEveryInvalidField()
    {
        var errors = AppValidation.Validate(
            new CreateAppRequest("Bad Name", null, "file:///etc/passwd", 0));

        Assert.Equal(new[] { "gitUrl", "name", "port" }, errors.Keys.Order());
    }
}