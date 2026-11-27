using System.Diagnostics;
using System.Text.Json;

const string Version = "0.1.0";
var argsList = args.ToList();
if (argsList.Count == 0 || argsList.Contains("--help") || argsList.Contains("-h"))
{
    PrintHelp();
    return argsList.Count == 0 ? 2 : 0;
}
if (argsList.Contains("--version"))
{
    Console.WriteLine($"RepoSentry {Version}");
    return 0;
}

var command = argsList[0];
if (command is not ("inspect" or "validate"))
{
    Console.Error.WriteLine($"Unknown command: {command}");
    PrintHelp();
    return 2;
}
var jsonOutput = argsList.Contains("--json");
var strict = argsList.Contains("--strict");
var runChecks = argsList.Contains("--run-checks");
var rootArg = argsList.Skip(1).FirstOrDefault(x => !x.StartsWith("--", StringComparison.Ordinal)) ?? ".";
var root = Path.GetFullPath(rootArg);
if (!Directory.Exists(root))
{
    Console.Error.WriteLine($"Repository directory not found: {root}");
    return 2;
}

var report = await RepositoryInspector.InspectAsync(root, runChecks);
if (jsonOutput)
    Console.WriteLine(JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
else
    PrintReport(report);

return command == "validate" && (report.Checks.Any(c => c.Status == "fail") || (strict && report.Checks.Any(c => c.Status == "warn"))) ? 1 : 0;

static void PrintHelp()
{
    Console.WriteLine("RepoSentry — repository validation for code review and LLM-generated changes");
    Console.WriteLine("Usage: reposentry <inspect|validate> [repository-path] [--json] [--strict] [--run-checks]");
    Console.WriteLine("  inspect       Show repository signals and actionable findings (exit 0 after inspection)");
    Console.WriteLine("  validate      Exit non-zero on failed checks; --strict also fails on warnings");
    Console.WriteLine("  --run-checks  Run supported native checks (dotnet test, go test, npm test)");
}

static void PrintReport(RepositoryReport report)
{
    Console.WriteLine($"RepoSentry report for {report.Repository}");
    Console.WriteLine($"Score: {report.Score}/100");
    foreach (var check in report.Checks)
    {
        var mark = check.Status switch { "pass" => "✓", "warn" => "!", "fail" => "×", _ => "-" };
        Console.WriteLine($" {mark} {check.Name}: {check.Message}");
    }
}

internal sealed record CheckResult(string Name, string Status, string Message);
internal sealed record RepositoryReport(string Repository, int Score, IReadOnlyList<CheckResult> Checks);

internal static class RepositoryInspector
{
    private static readonly HashSet<string> IgnoredDirectories = new(StringComparer.OrdinalIgnoreCase)
        { ".git", "bin", "obj", "node_modules", "vendor", "dist", "build" };
    private const int MaxFiles = 10000;

    public static async Task<RepositoryReport> InspectAsync(string root, bool runChecks)
    {
        var files = EnumerateFiles(root).ToArray();
        var names = files.Select(path => Path.GetRelativePath(root, path).Replace('\\', '/')).ToArray();
        var checks = new List<CheckResult>();
        AddFileCheck(checks, names, "README", p => Path.GetFileName(p).StartsWith("README", StringComparison.OrdinalIgnoreCase), "A README explains the project to reviewers.");
        AddFileCheck(checks, names, "License", p => Path.GetFileName(p).StartsWith("LICENSE", StringComparison.OrdinalIgnoreCase), "A license makes reuse terms explicit.");
        AddFileCheck(checks, names, ".gitignore", p => Path.GetFileName(p).Equals(".gitignore", StringComparison.OrdinalIgnoreCase), "Ignore generated files and local secrets.");
        AddFileCheck(checks, names, "CI workflow", p => p.StartsWith(".github/workflows/", StringComparison.OrdinalIgnoreCase), "Automated checks give reviewers a repeatable signal.");
        AddFileCheck(checks, names, "Project manifest", p => IsManifest(p), "A recognized manifest makes the project stack discoverable.");
        AddFileCheck(checks, names, "Tests", p => IsTestFile(p), "Add focused tests for behavior that can regress.");
        AddFileCheck(checks, names, "Contribution notes", p => Path.GetFileName(p).Equals("CONTRIBUTING.md", StringComparison.OrdinalIgnoreCase), "Contribution notes describe how to run and review changes.");

        if (files.Length >= MaxFiles)
            checks.Add(new CheckResult("Scan limit", "warn", $"Inspection stopped at {MaxFiles} files; generated folders may need to be excluded."));
        if (runChecks)
            await RunNativeChecks(root, names, checks);

        var score = Math.Clamp(checks.Sum(c => c.Status switch { "pass" => 14, "warn" => 5, "fail" => 0, _ => 0 }), 0, 100);
        return new RepositoryReport(Path.GetFullPath(root), score, checks);
    }

    private static IEnumerable<string> EnumerateFiles(string root)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        var seen = 0;
        while (pending.Count > 0 && seen < MaxFiles)
        {
            var dir = pending.Pop();
            IEnumerable<string> entries;
            try { entries = Directory.EnumerateFileSystemEntries(dir); }
            catch (UnauthorizedAccessException) { continue; }
            catch (IOException) { continue; }
            foreach (var entry in entries)
            {
                FileAttributes attributes;
                try { attributes = File.GetAttributes(entry); }
                catch (IOException) { continue; }
                if ((attributes & FileAttributes.Directory) != 0)
                {
                    if (!IgnoredDirectories.Contains(Path.GetFileName(entry))) pending.Push(entry);
                    continue;
                }
                yield return entry;
                if (++seen >= MaxFiles) yield break;
            }
        }
    }

    private static bool IsManifest(string path) =>
        path.EndsWith(".sln", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith("go.mod", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith("package.json", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith("pyproject.toml", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith("Cargo.toml", StringComparison.OrdinalIgnoreCase);

    private static bool IsTestFile(string path) =>
        path.Contains("/test", StringComparison.OrdinalIgnoreCase) ||
        Path.GetFileName(path).Contains("test", StringComparison.OrdinalIgnoreCase) ||
        Path.GetFileName(path).EndsWith("_test.go", StringComparison.OrdinalIgnoreCase);

    private static void AddFileCheck(List<CheckResult> checks, string[] paths, string label, Func<string, bool> predicate, string advice)
    {
        checks.Add(paths.Any(predicate)
            ? new CheckResult(label, "pass", "Found.")
            : new CheckResult(label, "warn", advice));
    }

    private static async Task RunNativeChecks(string root, string[] paths, List<CheckResult> checks)
    {
        var groups = new List<(string Name, string File, string Executable, string[] Args)>();
        if (paths.Any(p => p.EndsWith(".sln", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)))
            groups.Add((".NET tests", "csharp", "dotnet", new[] { "test", "--nologo" }));
        if (paths.Any(p => p.EndsWith("go.mod", StringComparison.OrdinalIgnoreCase)))
            groups.Add(("Go tests", "go.mod", "go", new[] { "test", "./..." }));
        if (paths.Any(p => p.EndsWith("package.json", StringComparison.OrdinalIgnoreCase)))
            groups.Add(("npm tests", "package.json", "npm", new[] { "test" }));

        foreach (var group in groups)
        {
            var workingDirectory = FindNearestManifestDirectory(root, paths, group.File);
            if (workingDirectory is null) continue;
            try
            {
                using var process = new Process { StartInfo = new ProcessStartInfo(group.Executable) { WorkingDirectory = workingDirectory, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true } };
                foreach (var arg in group.Args) process.StartInfo.ArgumentList.Add(arg);
                process.Start();
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
                try { await process.WaitForExitAsync(timeout.Token); }
                catch (OperationCanceledException) { process.Kill(true); checks.Add(new CheckResult(group.Name, "fail", "Timed out after 3 minutes.")); continue; }
                var detail = (await stdout + await stderr).Trim();
                var shortDetail = detail.Length > 240 ? detail[..240] + "…" : detail;
                checks.Add(process.ExitCode == 0
                    ? new CheckResult(group.Name, "pass", "Command completed successfully.")
                    : new CheckResult(group.Name, "fail", $"Exit code {process.ExitCode}. {shortDetail}"));
            }
            catch (System.ComponentModel.Win32Exception)
            {
                checks.Add(new CheckResult(group.Name, "warn", $"{group.Executable} is not installed; check was skipped."));
            }
        }
    }

    private static string? FindNearestManifestDirectory(string root, string[] paths, string manifestPattern)
    {
        var candidate = paths.FirstOrDefault(p => manifestPattern == "*.sln" ? p.EndsWith(".sln", StringComparison.OrdinalIgnoreCase) : Path.GetFileName(p).Equals(manifestPattern, StringComparison.OrdinalIgnoreCase));
        return candidate is null ? null : Path.GetDirectoryName(Path.Combine(root, candidate.Replace('/', Path.DirectorySeparatorChar)));
    }
}

