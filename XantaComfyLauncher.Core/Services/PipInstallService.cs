using XantaComfyLauncher.Utils;

namespace XantaComfyLauncher.Services;

public sealed record PipInstallResult(ProcessResult Result, bool UsedOfficialFallback);

/// <summary>
/// Runs pip against requirements files. If the configured mirror does not have
/// a newly published distribution, retry with the official PyPI index as an
/// additional index while keeping the configured mirror as primary.
/// </summary>
public static class PipInstallService
{
    private const string OfficialPypi = "https://pypi.org/simple";

    public static async Task<PipInstallResult> InstallRequirementsAsync(
        string pythonExe,
        string requirementsFile,
        string workingDirectory,
        IReadOnlyDictionary<string, string>? environment,
        IProgress<string>? progress,
        CancellationToken ct)
    {
        var baseArgs = new[]
        {
            "-m", "pip", "install", "-r", requirementsFile,
            "--disable-pip-version-check"
        };

        var first = await ProcessRunner.RunAsync(
            pythonExe,
            baseArgs,
            workingDirectory,
            environment,
            line => progress?.Report("[pip] " + line),
            line => progress?.Report("[pip] " + line),
            ct).ConfigureAwait(false);
        if (first.Success || !LooksLikeMissingDistribution(first))
        {
            return new PipInstallResult(first, UsedOfficialFallback: false);
        }

        progress?.Report("[pip] 当前镜像缺少发行包，自动使用官方 PyPI 回退重试...");
        var fallbackArgs = new[]
        {
            "-m", "pip", "install", "-r", requirementsFile,
            "--disable-pip-version-check",
            "--extra-index-url", OfficialPypi
        };
        var fallback = await ProcessRunner.RunAsync(
            pythonExe,
            fallbackArgs,
            workingDirectory,
            environment,
            line => progress?.Report("[pip] " + line),
            line => progress?.Report("[pip] " + line),
            ct).ConfigureAwait(false);
        return new PipInstallResult(fallback, UsedOfficialFallback: true);
    }

    public static bool LooksLikeMissingDistribution(ProcessResult result)
    {
        var text = (result.StandardOutput ?? "") + "\n" + (result.StandardError ?? "");
        return text.Contains("No matching distribution found", StringComparison.OrdinalIgnoreCase) ||
               text.Contains("Could not find a version that satisfies the requirement", StringComparison.OrdinalIgnoreCase) ||
               text.Contains("from versions: none", StringComparison.OrdinalIgnoreCase) ||
               text.Contains("HTTP error 404", StringComparison.OrdinalIgnoreCase) ||
               text.Contains("404 Client Error", StringComparison.OrdinalIgnoreCase);
    }
}
