using System.Globalization;
using System.Text;

namespace Xianix.Workflows;

/// <summary>What failed in a plugin run, for the email to the tenant's contacts.</summary>
public sealed record PluginFailure
{
    public string? AgentName { get; init; }
    public List<string> Plugins { get; init; } = [];
    public string? Repository { get; init; }
    /// <summary>What started the run, e.g. "PR #42 (webhook 'pull requests')".</summary>
    public string? Trigger { get; init; }
    public string? ExecutionId { get; init; }
    public string? Error { get; init; }
    public DateTime OccurredAt { get; init; }
}

/// <summary>
/// Turns a <see cref="PluginFailure"/> into the plain-text email the tenant's contacts receive
/// (sent with <c>XiansAgent.Contacts.SendEmailAsync</c>).
/// </summary>
public static class PluginFailureEmail
{
    private const int MaxFieldLength = 500;
    private const int MaxSubjectLength = 200;

    public static string Subject(PluginFailure failure)
    {
        var plugins = PluginList(failure);
        var subject = plugins.Length == 0 ? "[Xians] A plugin run failed" : $"[Xians] Plugin failed: {plugins}";
        if (!string.IsNullOrWhiteSpace(failure.Repository))
            subject += $" ({Clean(failure.Repository)})";

        return subject.Length > MaxSubjectLength ? subject[..MaxSubjectLength] + "…" : subject;
    }

    public static string Body(string tenantId, PluginFailure failure)
    {
        var body = new StringBuilder();
        body.AppendLine("A plugin run failed and did not complete.");
        body.AppendLine();

        AppendField(body, "Tenant", tenantId);
        AppendField(body, "Agent", failure.AgentName);
        AppendField(body, "Plugin(s)", PluginList(failure));
        AppendField(body, "Repository", failure.Repository);
        AppendField(body, "Trigger", failure.Trigger);
        AppendField(body, "Execution ID", failure.ExecutionId);
        AppendField(body, "Time (UTC)", failure.OccurredAt.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));

        // Already cut to the first line of the executor error (ProcessingWorkflow.FirstLine).
        var error = string.IsNullOrWhiteSpace(failure.Error)
            ? "No error details were reported."
            : failure.Error.Trim();

        body.AppendLine();
        body.AppendLine("Error:");
        body.AppendLine(error);
        body.AppendLine();
        body.AppendLine("You are receiving this because you are listed as a notification contact for this tenant.");
        return body.ToString();
    }

    private static string PluginList(PluginFailure failure) =>
        Clean(string.Join(", ", failure.Plugins
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.Trim())));

    private static void AppendField(StringBuilder body, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            body.AppendLine($"{label}: {Clean(value)}");
    }

    private static string Clean(string value)
    {
        value = value.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return value.Length > MaxFieldLength ? value[..MaxFieldLength] + "…" : value;
    }
}
