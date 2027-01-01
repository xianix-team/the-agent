using Xianix.Orchestrator;
using Xianix.Rules;
using Xianix.Workflows;

namespace TheAgent.Tests.Workflows;

/// <summary>
/// Guards the failure email sent to the tenant's contacts: it must name what failed and what started it,
/// keep the subject on one line, and never carry repository credentials.
/// </summary>
public class PluginFailureEmailTests
{
    private static readonly ExecutionSpec Execution = new()
    {
        Platform       = "github",
        RepositoryUrl  = "https://github.com/acme/app.git",
        RepositoryName = "acme/app",
        Plugins        = [new PluginEntry { PluginName = "pr-reviewer@xianix-plugins-official" }],
    };

    private static ProcessingRequest Request(ProcessingType type, string? inputName = null, object? inputValue = null) => new()
    {
        Name      = "pull requests",
        Type      = type,
        TenantId  = "acme",
        Inputs    = inputName is null ? new Dictionary<string, object?>() : new Dictionary<string, object?> { [inputName] = inputValue },
        Execution = Execution,
    };

    [Fact]
    public void PrRun_EmailNamesPluginRepoPrAndError()
    {
        var occurredAt = new DateTime(2026, 11, 19, 10, 0, 0, DateTimeKind.Utc);

        var failure = ProcessingWorkflow.BuildFailure(
            Request(ProcessingType.Webhook, "pr-number", 42), Execution, "boom", "abc123", occurredAt);
        var subject = PluginFailureEmail.Subject(failure);
        var body = PluginFailureEmail.Body("acme", failure);

        Assert.Equal("[Xians] Plugin failed: pr-reviewer (acme/app)", subject);
        Assert.Contains("Tenant: acme", body);
        Assert.Contains("Plugin(s): pr-reviewer", body);
        Assert.Contains("Repository: acme/app", body);
        Assert.Contains("Trigger: PR #42 (webhook 'pull requests')", body);
        Assert.Contains("Execution ID: abc123", body);
        Assert.Contains("Time (UTC): 2026-11-19 10:00:00", body);
        Assert.Contains("Error:" + Environment.NewLine + "boom", body);
    }

    [Fact]
    public void NoRepoName_UsesTheUrlWithoutCredentials()
    {
        var execution = new ExecutionSpec
        {
            Platform       = "github",
            RepositoryUrl  = "https://bot:ghp_secret@github.com/acme/app.git",
            RepositoryName = "",
            Plugins        = Execution.Plugins,
        };

        var failure = ProcessingWorkflow.BuildFailure(Request(ProcessingType.Schedule), execution, "boom", null, DateTime.UtcNow);
        var email = PluginFailureEmail.Subject(failure) + PluginFailureEmail.Body("acme", failure);

        Assert.Equal("https://github.com/acme/app.git", failure.Repository);
        Assert.DoesNotContain("ghp_secret", email);
    }

    [Fact]
    public void Subject_StaysOnOneLine_AndIsCapped()
    {
        var failure = new PluginFailure
        {
            Plugins    = ["evil\r\nBcc: x@example.com", new string('p', 300)],
            OccurredAt = DateTime.UtcNow,
        };

        var subject = PluginFailureEmail.Subject(failure);

        Assert.DoesNotContain('\r', subject);
        Assert.DoesNotContain('\n', subject);
        Assert.True(subject.Length <= 201);
    }

    [Fact]
    public void NoPluginsOrError_UsesGenericText()
    {
        var failure = new PluginFailure { OccurredAt = DateTime.UtcNow };

        Assert.Equal("[Xians] A plugin run failed", PluginFailureEmail.Subject(failure));
        Assert.Contains("No error details were reported.", PluginFailureEmail.Body("acme", failure));
    }

    [Theory]
    [InlineData(ProcessingType.Schedule, null, null, "schedule 'pull requests'")]
    [InlineData(ProcessingType.Webhook, "issue-number", "7", "issue #7 (webhook 'pull requests')")]
    [InlineData(ProcessingType.Webhook, "work-item-id", "9", "work item #9 (webhook 'pull requests')")]
    public void DescribeTrigger_NamesWhatStartedTheRun(ProcessingType type, string? inputName, string? inputValue, string expected)
    {
        Assert.Equal(expected, ProcessingWorkflow.DescribeTrigger(Request(type, inputName, inputValue)));
    }
}
