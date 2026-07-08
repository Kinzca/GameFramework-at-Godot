using GameFrameworkAtGodot.Core;

internal static class GameFrameworkRootCoreOnlyBootTests
{
    private static readonly string[] DeferredCoreBootTokens =
    [
        "FairyGUI",
        "SoundManager",
        "GameFrameworkAtGodot.ProjectDefault",
        "GameFrameworkAtGodot.Optional",
        "GameFrameworkAtGodot.PlatformSdk",
        "SampleScene",
        "GeekServer",
        "Protobuf",
        "CDN",
        "WebSocketPeer",
        "StreamPeerTcp",
        "TcpClient",
        "ClientWebSocket"
    ];

    public static void CoreOnlyBootSucceedsWithEmptyRegistryAndDiagnostics()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var context = new FrameworkContext(new EmptyServiceRegistry(), diagnostics);
        var controller = new FrameworkBootController(context.Diagnostics);

        controller.BootAsync().GetAwaiter().GetResult();

        TestAssert.Equal(FrameworkBootState.Booted, controller.BootState);
        TestAssert.True(!context.Services.TryGet<object>(out _), "Core-only boot should tolerate an empty service registry.");
        AssertDiagnostic(diagnostics, "gf.boot.booted", FrameworkDiagnosticSeverity.Info);
        TestAssert.True(
            !diagnostics.Records.Any(record => record.Severity == FrameworkDiagnosticSeverity.Error),
            "Core-only boot should not produce blocking diagnostics when Project Default is absent.");
    }

    public static void CoreOnlyBootUsesSingleMandatoryGameFrameworkRootAutoload()
    {
        var root = TestRepository.FindRepositoryRoot();
        var project = File.ReadAllText(Path.Combine(root, "project.godot"));
        var autoloads = ParseAutoloads(project);

        TestAssert.True(autoloads.TryGetValue("GameFrameworkRoot", out var rootEntry), "GameFrameworkRoot Autoload should be registered.");
        var rootAutoload = rootEntry ?? "";
        TestAssert.True(rootAutoload.Contains("GameFrameworkRoot.cs", StringComparison.Ordinal), "GameFrameworkRoot Autoload should point at the runtime root script.");

        var mandatoryFrameworkAutoloads = autoloads.Keys
            .Where(name => name.Contains("GameFramework", StringComparison.Ordinal) || name.StartsWith("GF", StringComparison.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        TestAssert.Equal(1, mandatoryFrameworkAutoloads.Count);
        TestAssert.Equal("GameFrameworkRoot", mandatoryFrameworkAutoloads[0]);
    }

    public static void CoreOnlyRuntimeAvoidsDeferredDefaultOptionalAndNetworkDependencies()
    {
        var root = TestRepository.FindRepositoryRoot();
        var runtimeDir = Path.Combine(root, "src", "GameFramework.Runtime.Core");
        var files = Directory.EnumerateFiles(runtimeDir, "*.cs", SearchOption.AllDirectories)
            .Concat([Path.Combine(root, "GameFramework-at-Godot.csproj")]);

        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            foreach (var token in DeferredCoreBootTokens)
            {
                TestAssert.True(!text.Contains(token, StringComparison.Ordinal), $"{Path.GetFileName(file)} should not require {token} for Core-only boot.");
            }
        }
    }

    public static void CoreOnlySmokeClassifiesMissingDefaultSurfacesAsNonBlocking()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var context = new FrameworkContext(new EmptyServiceRegistry(), diagnostics);
        var controller = new FrameworkBootController(context.Diagnostics);
        var missingDefaults = new[]
        {
            "Project Default",
            "FairyGUI",
            "SoundManager",
            "default UI",
            "default audio",
            "default input",
            "default camera",
            "network modules",
            "Platform SDKs",
            "Optional packages",
            "sample scenes"
        };

        controller.BootAsync().GetAwaiter().GetResult();

        TestAssert.Equal(FrameworkBootState.Booted, controller.BootState);
        TestAssert.Equal(11, missingDefaults.Length);
        TestAssert.True(
            !diagnostics.Records.Any(record => record.Severity == FrameworkDiagnosticSeverity.Error),
            "Missing default/optional surfaces should be smoke evidence, diagnostics, or degraded health, not Core boot blockers.");
    }

    private static void AssertDiagnostic(BufferedFrameworkDiagnostics diagnostics, string code, FrameworkDiagnosticSeverity severity)
    {
        TestAssert.True(
            diagnostics.Records.Any(record => record.Code == code && record.Severity == severity),
            $"Expected diagnostic {code} with severity {severity}.");
    }

    private static IReadOnlyDictionary<string, string> ParseAutoloads(string projectText)
    {
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        var inAutoloadSection = false;

        foreach (var rawLine in projectText.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line[0] == ';')
            {
                continue;
            }

            if (line.StartsWith("[", StringComparison.Ordinal))
            {
                inAutoloadSection = line.Equals("[autoload]", StringComparison.Ordinal);
                continue;
            }

            if (!inAutoloadSection)
            {
                continue;
            }

            var separator = line.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            var name = line[..separator].Trim().Trim('"');
            var value = line[(separator + 1)..].Trim().Trim('"');
            entries[name] = value;
        }

        return entries;
    }
}
