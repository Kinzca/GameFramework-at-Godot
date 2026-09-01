using System.Collections.ObjectModel;
using System.Xml.Linq;
using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Stable member kinds used by the Project Default FairyGUI generated binding source model.
/// </summary>
public enum FairyGuiGeneratedBindingMemberKind
{
    /// <summary>The member is a nested component.</summary>
    Component,

    /// <summary>The member is a button or button-like component.</summary>
    Button,

    /// <summary>The member is a text or rich text field.</summary>
    Text,

    /// <summary>The member is a progress bar component.</summary>
    ProgressBar
}

/// <summary>
/// One expected FairyGUI member that should be available to generated Project Default bindings.
/// </summary>
public sealed record FairyGuiGeneratedBindingMemberDefinition
{
    /// <summary>Creates a generated binding member definition.</summary>
    public FairyGuiGeneratedBindingMemberDefinition(
        string constantName,
        string sourceMemberName,
        FairyGuiGeneratedBindingMemberKind kind,
        string sourceComponentRelativePath,
        string purpose,
        bool required = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(constantName);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceMemberName);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceComponentRelativePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(purpose);

        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported FairyGUI generated binding member kind.");
        }

        ConstantName = constantName.Trim();
        SourceMemberName = sourceMemberName.Trim();
        Kind = kind;
        SourceComponentRelativePath = NormalizeRelativePath(sourceComponentRelativePath);
        Purpose = purpose.Trim();
        Required = required;
    }

    /// <summary>Gets the generated C# constant prefix, for example <c>ProgressBar</c>.</summary>
    public string ConstantName { get; }

    /// <summary>Gets the member name as authored in the FairyGUI XML source.</summary>
    public string SourceMemberName { get; }

    /// <summary>Gets the source member kind.</summary>
    public FairyGuiGeneratedBindingMemberKind Kind { get; }

    /// <summary>Gets the XML file path relative to the FairyGUI source root.</summary>
    public string SourceComponentRelativePath { get; }

    /// <summary>Gets the reason this member is part of the binding contract.</summary>
    public string Purpose { get; }

    /// <summary>Gets whether this member is required for the generated binding contract.</summary>
    public bool Required { get; }

    private static string NormalizeRelativePath(string value)
    {
        return value.Trim().Replace('\\', '/').TrimStart('/');
    }
}

/// <summary>
/// One FairyGUI package/component that participates in generated Project Default bindings.
/// </summary>
public sealed record FairyGuiGeneratedBindingPackageDefinition
{
    /// <summary>Creates a generated binding package definition.</summary>
    public FairyGuiGeneratedBindingPackageDefinition(
        string uiKey,
        string packageName,
        string componentName,
        string mainComponentRelativePath,
        string generatedClassName,
        string outputRelativePath,
        IReadOnlyList<FairyGuiGeneratedBindingMemberDefinition> members)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageName);
        ArgumentException.ThrowIfNullOrWhiteSpace(componentName);
        ArgumentException.ThrowIfNullOrWhiteSpace(mainComponentRelativePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(generatedClassName);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputRelativePath);
        ArgumentNullException.ThrowIfNull(members);

        UiKey = UiKeyHelper(uiKey);
        PackageName = packageName.Trim();
        ComponentName = componentName.Trim();
        MainComponentRelativePath = NormalizeRelativePath(mainComponentRelativePath);
        GeneratedClassName = generatedClassName.Trim();
        OutputRelativePath = NormalizeRelativePath(outputRelativePath);
        Members = Array.AsReadOnly(members.ToArray());
    }

    /// <summary>Gets the stable framework UI key.</summary>
    public string UiKey { get; }

    /// <summary>Gets the FairyGUI package name.</summary>
    public string PackageName { get; }

    /// <summary>Gets the FairyGUI root component name.</summary>
    public string ComponentName { get; }

    /// <summary>Gets the root component XML path relative to the FairyGUI source root.</summary>
    public string MainComponentRelativePath { get; }

    /// <summary>Gets the generated C# class name.</summary>
    public string GeneratedClassName { get; }

    /// <summary>Gets the generated C# file path relative to the generated binding output root.</summary>
    public string OutputRelativePath { get; }

    /// <summary>Gets expected source members for this package.</summary>
    public IReadOnlyList<FairyGuiGeneratedBindingMemberDefinition> Members { get; }

    private static string UiKeyHelper(string value)
    {
        return GameFrameworkAtGodot.Core.UiKey.Require(value);
    }

    private static string NormalizeRelativePath(string value)
    {
        return value.Trim().Replace('\\', '/').TrimStart('/');
    }
}

internal static class FairyGuiGeneratedBindingCSharpNames
{
    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
        "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
        "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
        "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
        "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed",
        "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this",
        "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
        "using", "virtual", "void", "volatile", "while"
    };

    internal static bool IsIdentifier(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var normalized = value.Trim();
        return !Keywords.Contains(normalized) &&
            IsIdentifierStart(normalized[0]) &&
            normalized.Skip(1).All(IsIdentifierPart);
    }

    internal static bool IsNamespace(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return value
            .Trim()
            .Split('.')
            .All(part => IsIdentifier(part));
    }

    private static bool IsIdentifierStart(char value)
    {
        return value == '_' || char.IsLetter(value);
    }

    private static bool IsIdentifierPart(char value)
    {
        return value == '_' || char.IsLetterOrDigit(value);
    }
}

/// <summary>
/// Options for validating and emitting Project Default FairyGUI generated binding metadata.
/// </summary>
public sealed record FairyGuiGeneratedBindingSourceModelOptions
{
    /// <summary>Default FairyGUI source root relative to the repository root.</summary>
    public const string DefaultSourceRootRelativePath = "addons/game_framework_project_default/fairygui/source/FrameworkGuideUI/assets";

    /// <summary>Default generated binding output root relative to the repository root.</summary>
    public const string DefaultOutputRootRelativePath = "addons/game_framework_project_default/src/GameFramework.ProjectDefault/Generated/FairyGui";

    /// <summary>FairyGUI source root used when validating the repository package source itself.</summary>
    public const string SourcePackageSourceRootRelativePath = "packages/project_default/payload/fairygui/source/FrameworkGuideUI/assets";

    /// <summary>Generated output root used when validating the repository package source itself.</summary>
    public const string SourcePackageOutputRootRelativePath = "packages/project_default/payload/src/GameFramework.ProjectDefault/Generated/FairyGui";

    /// <summary>Default generated binding namespace.</summary>
    public const string DefaultGeneratedNamespace = "GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui";

    /// <summary>Default deterministic generator id.</summary>
    public const string DefaultGeneratorId = "GameFramework.ProjectDefault.FairyGuiGeneratedBindingGenerator/v1";

    /// <summary>Creates generated binding source model options.</summary>
    public FairyGuiGeneratedBindingSourceModelOptions(
        string sourceRootRelativePath = DefaultSourceRootRelativePath,
        string outputRootRelativePath = DefaultOutputRootRelativePath,
        string generatedNamespace = DefaultGeneratedNamespace,
        string generatorId = DefaultGeneratorId,
        bool generatorAvailable = true,
        bool validateExistingOutputFiles = true)
    {
        SourceRootRelativePath = RequireSafeRelativePath(sourceRootRelativePath, nameof(sourceRootRelativePath));
        OutputRootRelativePath = RequireSafeRelativePath(outputRootRelativePath, nameof(outputRootRelativePath));
        GeneratedNamespace = RequireGeneratedNamespace(generatedNamespace);
        GeneratorId = string.IsNullOrWhiteSpace(generatorId) ? string.Empty : generatorId.Trim();
        GeneratorAvailable = generatorAvailable;
        ValidateExistingOutputFiles = validateExistingOutputFiles;
    }

    /// <summary>Gets the FairyGUI XML source root relative to the repository root.</summary>
    public string SourceRootRelativePath { get; }

    /// <summary>Gets the generated binding output root relative to the repository root.</summary>
    public string OutputRootRelativePath { get; }

    /// <summary>Gets the generated C# namespace.</summary>
    public string GeneratedNamespace { get; }

    /// <summary>Gets the deterministic generator id.</summary>
    public string GeneratorId { get; }

    /// <summary>Gets whether the generator is available for regeneration.</summary>
    public bool GeneratorAvailable { get; }

    /// <summary>Gets whether existing generated files should be compared with deterministic output.</summary>
    public bool ValidateExistingOutputFiles { get; }

    /// <summary>Creates explicit options for repository tests and package maintenance tools.</summary>
    public static FairyGuiGeneratedBindingSourceModelOptions CreateSourcePackageOptions(
        bool generatorAvailable = true,
        bool validateExistingOutputFiles = true)
    {
        return new FairyGuiGeneratedBindingSourceModelOptions(
            SourcePackageSourceRootRelativePath,
            SourcePackageOutputRootRelativePath,
            generatorAvailable: generatorAvailable,
            validateExistingOutputFiles: validateExistingOutputFiles);
    }

    private static string RequireSafeRelativePath(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        var normalized = value.Trim().Replace('\\', '/').Trim('/');
        if (string.IsNullOrWhiteSpace(normalized) ||
            Path.IsPathRooted(normalized) ||
            normalized.Split('/').Any(segment => segment == ".."))
        {
            throw new ArgumentException("Generated binding paths must be repository-relative and cannot traverse outside the repository.", parameterName);
        }

        return normalized;
    }

    private static string RequireGeneratedNamespace(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        var normalized = value.Trim();
        if (!FairyGuiGeneratedBindingCSharpNames.IsNamespace(normalized))
        {
            throw new ArgumentException("Generated binding namespace must be a valid C# namespace.", nameof(value));
        }

        return normalized;
    }
}

/// <summary>
/// Plain diagnostic emitted while validating FairyGUI generated binding sources and outputs.
/// </summary>
public sealed record FairyGuiGeneratedBindingDiagnostic
{
    /// <summary>Creates a generated binding diagnostic.</summary>
    public FairyGuiGeneratedBindingDiagnostic(
        string code,
        string message,
        FrameworkDiagnosticSeverity severity,
        string action,
        IReadOnlyDictionary<string, string>? context = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentException.ThrowIfNullOrWhiteSpace(action);

        Code = code.Trim();
        SystemId = "GF-UI";
        Message = message.Trim();
        Severity = severity;
        Audience = FrameworkDiagnosticAudience.Developer;
        BlocksCoreBoot = false;
        SuggestedAction = new FrameworkDiagnosticAction(
            "Repair FairyGUI generated binding source",
            action.Trim(),
            command: null,
            documentPath: "ccgs-data/production/epics/fairygui-uiform-lifecycle-generated-binding/story-003-generated-binding-source-model-and-output-boundary.md");
        Context = CopyContext(context);
        RelatedAdrIds = Array.AsReadOnly(["ADR-0009", "ADR-0010", "ADR-0016"]);
    }

    /// <summary>Gets the stable lowercase diagnostic code.</summary>
    public string Code { get; }

    /// <summary>Gets the owning framework system id.</summary>
    public string SystemId { get; }

    /// <summary>Gets the diagnostic message.</summary>
    public string Message { get; }

    /// <summary>Gets the diagnostic severity.</summary>
    public FrameworkDiagnosticSeverity Severity { get; }

    /// <summary>Gets the intended audience for this diagnostic.</summary>
    public FrameworkDiagnosticAudience Audience { get; }

    /// <summary>Gets whether this diagnostic blocks reusable Core boot.</summary>
    public bool BlocksCoreBoot { get; }

    /// <summary>Gets the suggested repair action.</summary>
    public FrameworkDiagnosticAction SuggestedAction { get; }

    /// <summary>Gets sanitized string context.</summary>
    public IReadOnlyDictionary<string, string> Context { get; }

    /// <summary>Gets related ADR ids.</summary>
    public IReadOnlyList<string> RelatedAdrIds { get; }

    private static IReadOnlyDictionary<string, string> CopyContext(IReadOnlyDictionary<string, string>? context)
    {
        if (context is null || context.Count == 0)
        {
            return ReadOnlyDictionary<string, string>.Empty;
        }

        return new ReadOnlyDictionary<string, string>(
            context.ToDictionary(
                pair => RequireContextKey(pair.Key),
                pair => SanitizeContextValue(pair.Value),
                StringComparer.Ordinal));
    }

    private static string RequireContextKey(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return key.Trim();
    }

    private static string SanitizeContextValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Trim().Replace('\\', '/');
        return normalized.Contains("://", StringComparison.Ordinal) ||
            normalized.StartsWith("/", StringComparison.Ordinal) ||
            normalized.StartsWith("~/", StringComparison.Ordinal) ||
            IsWindowsAbsolutePath(normalized)
            ? "[redacted]"
            : normalized;
    }

    private static bool IsWindowsAbsolutePath(string value)
    {
        return value.Length >= 3 && char.IsLetter(value[0]) && value[1] == ':' && value[2] == '/';
    }
}

/// <summary>
/// Deterministic output produced by the FairyGUI generated binding generator.
/// </summary>
public sealed record FairyGuiGeneratedBindingOutput(string RelativePath, string SourceText);

/// <summary>
/// Source model for the FairyGUI generated binding boundary used by Project Default UIForm code.
/// </summary>
public sealed class FairyGuiGeneratedBindingSourceModel
{
    private FairyGuiGeneratedBindingSourceModel(
        string repositoryRoot,
        FairyGuiGeneratedBindingSourceModelOptions options,
        IReadOnlyList<FairyGuiGeneratedBindingPackageDefinition> packages,
        IReadOnlyList<FairyGuiGeneratedBindingDiagnostic> diagnostics)
    {
        RepositoryRoot = repositoryRoot;
        Options = options;
        Packages = Array.AsReadOnly(packages.ToArray());
        Diagnostics = Array.AsReadOnly(diagnostics.ToArray());
    }

    /// <summary>Gets the normalized repository root used for validation.</summary>
    public string RepositoryRoot { get; }

    /// <summary>Gets source and output options for this model.</summary>
    public FairyGuiGeneratedBindingSourceModelOptions Options { get; }

    /// <summary>Gets package definitions in deterministic order.</summary>
    public IReadOnlyList<FairyGuiGeneratedBindingPackageDefinition> Packages { get; }

    /// <summary>Gets validation diagnostics in deterministic order.</summary>
    public IReadOnlyList<FairyGuiGeneratedBindingDiagnostic> Diagnostics { get; }

    /// <summary>Gets whether the source model has no error diagnostics.</summary>
    public bool Succeeded => Diagnostics.All(diagnostic => diagnostic.Severity != FrameworkDiagnosticSeverity.Error);

    /// <summary>Creates the default Project Default FairyGUI generated binding source model.</summary>
    public static FairyGuiGeneratedBindingSourceModel CreateDefault(
        string repositoryRoot,
        FairyGuiGeneratedBindingSourceModelOptions? options = null)
    {
        return Create(repositoryRoot, options, CreateDefaultPackages());
    }

    /// <summary>Creates a FairyGUI generated binding source model from explicit package definitions.</summary>
    public static FairyGuiGeneratedBindingSourceModel Create(
        string repositoryRoot,
        FairyGuiGeneratedBindingSourceModelOptions? options,
        IEnumerable<FairyGuiGeneratedBindingPackageDefinition> packages)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);
        ArgumentNullException.ThrowIfNull(packages);

        var normalizedRoot = Path.GetFullPath(repositoryRoot);
        var effectiveOptions = options ?? new FairyGuiGeneratedBindingSourceModelOptions();
        var packageList = packages.ToArray();
        var diagnostics = new List<FairyGuiGeneratedBindingDiagnostic>();

        ValidateGenerator(effectiveOptions, diagnostics);
        ValidateOutputBoundary(effectiveOptions, packageList, diagnostics);
        ValidatePackageDefinitions(packageList, diagnostics);
        ValidateSourceFiles(normalizedRoot, effectiveOptions, packageList, diagnostics);
        ValidateExistingGeneratedOutputs(normalizedRoot, effectiveOptions, packageList, diagnostics);

        return new FairyGuiGeneratedBindingSourceModel(normalizedRoot, effectiveOptions, packageList, diagnostics);
    }

    /// <summary>Returns the default Loading, Home, and Guide binding packages.</summary>
    public static IReadOnlyList<FairyGuiGeneratedBindingPackageDefinition> CreateDefaultPackages()
    {
        return Array.AsReadOnly(
        [
            new FairyGuiGeneratedBindingPackageDefinition(
                FairyGuiAdapterProofPath.LoadingUiKey,
                "FrameworkLoading",
                "framework_load_main",
                "FrameworkLoading/framework_load_main.xml",
                "FrameworkLoadingBinding",
                "FrameworkLoadingBinding.generated.cs",
                [
                    new FairyGuiGeneratedBindingMemberDefinition("TitleText", "titleText", FairyGuiGeneratedBindingMemberKind.Text, "FrameworkLoading/framework_load_main.xml", "Loading title text."),
                    new FairyGuiGeneratedBindingMemberDefinition("LoadingText", "loadingText", FairyGuiGeneratedBindingMemberKind.Text, "FrameworkLoading/framework_load_main.xml", "Loading status text."),
                    new FairyGuiGeneratedBindingMemberDefinition("ProgressBar", "progressBar", FairyGuiGeneratedBindingMemberKind.ProgressBar, "FrameworkLoading/framework_load_main.xml", "Loading progress bar value."),
                    new FairyGuiGeneratedBindingMemberDefinition("PercentText", "percentText", FairyGuiGeneratedBindingMemberKind.Text, "FrameworkLoading/framework_load_main.xml", "Loading percent text.")
                ]),
            new FairyGuiGeneratedBindingPackageDefinition(
                FairyGuiAdapterProofPath.StartUiKey,
                "FrameworkHome",
                "framework_home_main",
                "FrameworkHome/framework_home_main.xml",
                "FrameworkHomeBinding",
                "FrameworkHomeBinding.generated.cs",
                [
                    new FairyGuiGeneratedBindingMemberDefinition("TitleText", "titleText", FairyGuiGeneratedBindingMemberKind.Text, "FrameworkHome/framework_home_main.xml", "Home title text."),
                    new FairyGuiGeneratedBindingMemberDefinition("SubtitleText", "subtitleText", FairyGuiGeneratedBindingMemberKind.Text, "FrameworkHome/framework_home_main.xml", "Home subtitle text."),
                    new FairyGuiGeneratedBindingMemberDefinition("LearnButton", "learnButton", FairyGuiGeneratedBindingMemberKind.Button, "FrameworkHome/framework_home_main.xml", "Home button that opens the Guide UIForm."),
                    new FairyGuiGeneratedBindingMemberDefinition("LanguageButton", "shiftLanuge", FairyGuiGeneratedBindingMemberKind.Button, "FrameworkHome/framework_home_main.xml", "Home button that cycles the template locale.")
                ]),
            new FairyGuiGeneratedBindingPackageDefinition(
                FairyGuiAdapterProofPath.GameUiKey,
                "FrameworkGuide",
                "framework_guide_main",
                "FrameworkGuide/framework_guide_main.xml",
                "FrameworkGuideBinding",
                "FrameworkGuideBinding.generated.cs",
                [
                    new FairyGuiGeneratedBindingMemberDefinition("BackButton", "backBtn", FairyGuiGeneratedBindingMemberKind.Button, "FrameworkGuide/framework_guide_main.xml", "Guide button that returns to Home."),
                    new FairyGuiGeneratedBindingMemberDefinition("LeftNavigation", "leftNav", FairyGuiGeneratedBindingMemberKind.Component, "FrameworkGuide/framework_guide_main.xml", "Guide left navigation container."),
                    new FairyGuiGeneratedBindingMemberDefinition("MainContent", "mainContent", FairyGuiGeneratedBindingMemberKind.Component, "FrameworkGuide/framework_guide_main.xml", "Guide main readme content container."),
                    new FairyGuiGeneratedBindingMemberDefinition("RightInfo", "rightInfo", FairyGuiGeneratedBindingMemberKind.Component, "FrameworkGuide/framework_guide_main.xml", "Guide right-side readme info container."),
                    new FairyGuiGeneratedBindingMemberDefinition("NavigationButton1", "btn_1", FairyGuiGeneratedBindingMemberKind.Button, "FrameworkGuide/leftNav.xml", "Guide first navigation button."),
                    new FairyGuiGeneratedBindingMemberDefinition("NavigationButton2", "btn_2", FairyGuiGeneratedBindingMemberKind.Button, "FrameworkGuide/leftNav.xml", "Guide second navigation button."),
                    new FairyGuiGeneratedBindingMemberDefinition("NavigationButton3", "btn_3", FairyGuiGeneratedBindingMemberKind.Button, "FrameworkGuide/leftNav.xml", "Guide third navigation button."),
                    new FairyGuiGeneratedBindingMemberDefinition("NavigationButton4", "btn_4", FairyGuiGeneratedBindingMemberKind.Button, "FrameworkGuide/leftNav.xml", "Guide fourth navigation button."),
                    new FairyGuiGeneratedBindingMemberDefinition("NavigationButton5", "btn_5", FairyGuiGeneratedBindingMemberKind.Button, "FrameworkGuide/leftNav.xml", "Guide fifth navigation button."),
                    new FairyGuiGeneratedBindingMemberDefinition("MainContentTitle", "ContextTitle", FairyGuiGeneratedBindingMemberKind.Text, "FrameworkGuide/MainContent.xml", "Guide main readme title field."),
                    new FairyGuiGeneratedBindingMemberDefinition("MainContentBody", "Context", FairyGuiGeneratedBindingMemberKind.Text, "FrameworkGuide/MainContent.xml", "Guide main readme body field."),
                    new FairyGuiGeneratedBindingMemberDefinition("RightInfoTitle", "Title", FairyGuiGeneratedBindingMemberKind.Text, "FrameworkGuide/rightInfo.xml", "Guide right-side info title field."),
                    new FairyGuiGeneratedBindingMemberDefinition("RightInfoBody", "Context", FairyGuiGeneratedBindingMemberKind.Text, "FrameworkGuide/rightInfo.xml", "Guide right-side info body field.")
                ])
        ]);
    }

    private static void ValidateGenerator(
        FairyGuiGeneratedBindingSourceModelOptions options,
        List<FairyGuiGeneratedBindingDiagnostic> diagnostics)
    {
        if (!options.GeneratorAvailable || string.IsNullOrWhiteSpace(options.GeneratorId))
        {
            diagnostics.Add(CreateDiagnostic(
                "gf.ui.fairygui.binding.generator_unavailable",
                "FairyGUI generated binding generator is unavailable.",
                FrameworkDiagnosticSeverity.Error,
                "Restore the deterministic Project Default FairyGUI binding generator before regenerating UIForm bindings.",
                new Dictionary<string, string> { ["generator_id"] = string.IsNullOrWhiteSpace(options.GeneratorId) ? "missing" : options.GeneratorId }));
        }
    }

    private static void ValidateOutputBoundary(
        FairyGuiGeneratedBindingSourceModelOptions options,
        IEnumerable<FairyGuiGeneratedBindingPackageDefinition> packages,
        List<FairyGuiGeneratedBindingDiagnostic> diagnostics)
    {
        if (options.OutputRootRelativePath.StartsWith("src/GameFramework.Runtime.Core", StringComparison.Ordinal))
        {
            diagnostics.Add(CreateDiagnostic(
                "gf.ui.fairygui.binding.output_core_leak",
                "FairyGUI generated binding output is configured under Runtime Core.",
                FrameworkDiagnosticSeverity.Error,
                "Move generated FairyGUI bindings under Project Default or adapter-local generated output.",
                new Dictionary<string, string> { ["output_root"] = options.OutputRootRelativePath }));
        }

        foreach (var package in packages)
        {
            if (package.OutputRelativePath.Contains("../", StringComparison.Ordinal) ||
                Path.IsPathRooted(package.OutputRelativePath))
            {
                diagnostics.Add(CreateDiagnostic(
                    "gf.ui.fairygui.binding.output_path_invalid",
                    $"FairyGUI binding output path for `{package.PackageName}` is invalid.",
                    FrameworkDiagnosticSeverity.Error,
                    "Use a file path relative to the generated binding output root.",
                    new Dictionary<string, string>
                    {
                        ["package"] = package.PackageName,
                        ["output"] = package.OutputRelativePath
                    }));
            }
        }
    }

    private static void ValidatePackageDefinitions(
        IReadOnlyList<FairyGuiGeneratedBindingPackageDefinition> packages,
        List<FairyGuiGeneratedBindingDiagnostic> diagnostics)
    {
        foreach (var duplicateClass in packages
            .GroupBy(package => package.GeneratedClassName, StringComparer.Ordinal)
            .Where(group => group.Count() > 1))
        {
            diagnostics.Add(CreateDiagnostic(
                "gf.ui.fairygui.binding.class_duplicate",
                $"FairyGUI generated binding class `{duplicateClass.Key}` is declared more than once.",
                FrameworkDiagnosticSeverity.Error,
                "Keep one generated binding class per FairyGUI package/component.",
                new Dictionary<string, string> { ["generated_class"] = duplicateClass.Key }));
        }

        foreach (var package in packages)
        {
            ValidateGeneratedClassIdentifier(package, diagnostics);

            foreach (var duplicateMember in package.Members
                .GroupBy(member => member.ConstantName, StringComparer.Ordinal)
                .Where(group => group.Count() > 1))
            {
                diagnostics.Add(CreateDiagnostic(
                    "gf.ui.fairygui.binding.member_duplicate",
                    $"FairyGUI package `{package.PackageName}` declares duplicate generated member `{duplicateMember.Key}`.",
                    FrameworkDiagnosticSeverity.Error,
                    "Rename generated binding constants so each package exposes unique member names.",
                    new Dictionary<string, string>
                    {
                        ["package"] = package.PackageName,
                        ["member"] = duplicateMember.Key
                    }));
            }

            foreach (var member in package.Members)
            {
                ValidateGeneratedMemberIdentifiers(package, member, diagnostics);
            }
        }
    }

    private static void ValidateGeneratedClassIdentifier(
        FairyGuiGeneratedBindingPackageDefinition package,
        List<FairyGuiGeneratedBindingDiagnostic> diagnostics)
    {
        if (FairyGuiGeneratedBindingCSharpNames.IsIdentifier(package.GeneratedClassName))
        {
            return;
        }

        diagnostics.Add(CreateDiagnostic(
            "gf.ui.fairygui.binding.generated_identifier_invalid",
            $"FairyGUI package `{package.PackageName}` declares invalid generated class `{package.GeneratedClassName}`.",
            FrameworkDiagnosticSeverity.Error,
            "Use PascalCase C# identifiers for generated FairyGUI binding class names.",
            new Dictionary<string, string>
            {
                ["package"] = package.PackageName,
                ["generated_class"] = package.GeneratedClassName
            }));
    }

    private static void ValidateGeneratedMemberIdentifiers(
        FairyGuiGeneratedBindingPackageDefinition package,
        FairyGuiGeneratedBindingMemberDefinition member,
        List<FairyGuiGeneratedBindingDiagnostic> diagnostics)
    {
        var generatedNameIdentifier = member.ConstantName + "Name";
        var generatedSourcePathIdentifier = member.ConstantName + "SourcePath";
        if (FairyGuiGeneratedBindingCSharpNames.IsIdentifier(generatedNameIdentifier) &&
            FairyGuiGeneratedBindingCSharpNames.IsIdentifier(generatedSourcePathIdentifier))
        {
            return;
        }

        diagnostics.Add(CreateDiagnostic(
            "gf.ui.fairygui.binding.generated_identifier_invalid",
            $"FairyGUI package `{package.PackageName}` declares invalid generated member prefix `{member.ConstantName}`.",
            FrameworkDiagnosticSeverity.Error,
            "Use PascalCase C# identifier prefixes for generated FairyGUI binding member constants.",
            new Dictionary<string, string>
            {
                ["package"] = package.PackageName,
                ["member"] = member.ConstantName
            }));
    }

    private static void ValidateSourceFiles(
        string repositoryRoot,
        FairyGuiGeneratedBindingSourceModelOptions options,
        IEnumerable<FairyGuiGeneratedBindingPackageDefinition> packages,
        List<FairyGuiGeneratedBindingDiagnostic> diagnostics)
    {
        foreach (var package in packages)
        {
            ValidatePackageSourceFiles(repositoryRoot, options, package, diagnostics);
        }
    }

    private static void ValidatePackageSourceFiles(
        string repositoryRoot,
        FairyGuiGeneratedBindingSourceModelOptions options,
        FairyGuiGeneratedBindingPackageDefinition package,
        List<FairyGuiGeneratedBindingDiagnostic> diagnostics)
    {
        var sourcePaths = package.Members
            .Select(member => member.SourceComponentRelativePath)
            .Append(package.MainComponentRelativePath)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();
        var sourceMemberKindsByPath = LoadSourceMemberKindsByPath(repositoryRoot, options, package, sourcePaths, diagnostics);
        ValidateRequiredSourceMembers(package, sourceMemberKindsByPath, diagnostics);
    }

    private static Dictionary<string, Dictionary<string, HashSet<FairyGuiGeneratedBindingMemberKind>>> LoadSourceMemberKindsByPath(
        string repositoryRoot,
        FairyGuiGeneratedBindingSourceModelOptions options,
        FairyGuiGeneratedBindingPackageDefinition package,
        IEnumerable<string> sourcePaths,
        List<FairyGuiGeneratedBindingDiagnostic> diagnostics)
    {
        var sourceMemberKindsByPath = new Dictionary<string, Dictionary<string, HashSet<FairyGuiGeneratedBindingMemberKind>>>(StringComparer.Ordinal);
        foreach (var relativeSourcePath in sourcePaths)
        {
            var fullPath = Path.Combine(repositoryRoot, options.SourceRootRelativePath, relativeSourcePath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(fullPath))
            {
                AddSourceMissingDiagnostic(package, relativeSourcePath, diagnostics);
                continue;
            }

            sourceMemberKindsByPath[relativeSourcePath] = ReadMemberKinds(fullPath);
        }

        return sourceMemberKindsByPath;
    }

    private static void ValidateRequiredSourceMembers(
        FairyGuiGeneratedBindingPackageDefinition package,
        IReadOnlyDictionary<string, Dictionary<string, HashSet<FairyGuiGeneratedBindingMemberKind>>> sourceMemberKindsByPath,
        List<FairyGuiGeneratedBindingDiagnostic> diagnostics)
    {
        foreach (var member in package.Members.Where(member => member.Required))
        {
            if (!sourceMemberKindsByPath.TryGetValue(member.SourceComponentRelativePath, out var memberKinds))
            {
                continue;
            }

            ValidateRequiredSourceMember(package, member, memberKinds, diagnostics);
        }
    }

    private static void ValidateRequiredSourceMember(
        FairyGuiGeneratedBindingPackageDefinition package,
        FairyGuiGeneratedBindingMemberDefinition member,
        IReadOnlyDictionary<string, HashSet<FairyGuiGeneratedBindingMemberKind>> memberKinds,
        List<FairyGuiGeneratedBindingDiagnostic> diagnostics)
    {
        if (!memberKinds.TryGetValue(member.SourceMemberName, out var actualKinds))
        {
            AddMemberMissingDiagnostic(package, member, diagnostics);
            return;
        }

        if (!actualKinds.Contains(member.Kind))
        {
            AddMemberKindMismatchDiagnostic(package, member, actualKinds, diagnostics);
        }
    }

    private static void AddSourceMissingDiagnostic(
        FairyGuiGeneratedBindingPackageDefinition package,
        string relativeSourcePath,
        List<FairyGuiGeneratedBindingDiagnostic> diagnostics)
    {
        diagnostics.Add(CreateDiagnostic(
            "gf.ui.fairygui.binding.source_missing",
            $"FairyGUI source XML `{relativeSourcePath}` is missing for `{package.PackageName}`.",
            FrameworkDiagnosticSeverity.Error,
            "Restore the migrated FairyGUI source project or update the binding source model path.",
            new Dictionary<string, string>
            {
                ["package"] = package.PackageName,
                ["source"] = relativeSourcePath
            }));
    }

    private static void AddMemberMissingDiagnostic(
        FairyGuiGeneratedBindingPackageDefinition package,
        FairyGuiGeneratedBindingMemberDefinition member,
        List<FairyGuiGeneratedBindingDiagnostic> diagnostics)
    {
        diagnostics.Add(CreateDiagnostic(
            "gf.ui.fairygui.binding.member_missing",
            $"FairyGUI package `{package.PackageName}` is missing expected member `{member.SourceMemberName}`.",
            FrameworkDiagnosticSeverity.Error,
            "Regenerate the FairyGUI package from the source project or update the generated binding member map.",
            new Dictionary<string, string>
            {
                ["package"] = package.PackageName,
                ["source"] = member.SourceComponentRelativePath,
                ["member"] = member.SourceMemberName
            }));
    }

    private static void AddMemberKindMismatchDiagnostic(
        FairyGuiGeneratedBindingPackageDefinition package,
        FairyGuiGeneratedBindingMemberDefinition member,
        IEnumerable<FairyGuiGeneratedBindingMemberKind> actualKinds,
        List<FairyGuiGeneratedBindingDiagnostic> diagnostics)
    {
        diagnostics.Add(CreateDiagnostic(
            "gf.ui.fairygui.binding.member_kind_mismatch",
            $"FairyGUI package `{package.PackageName}` member `{member.SourceMemberName}` has an unexpected source kind.",
            FrameworkDiagnosticSeverity.Error,
            "Update the generated binding member kind or repair the FairyGUI source component type.",
            new Dictionary<string, string>
            {
                ["package"] = package.PackageName,
                ["source"] = member.SourceComponentRelativePath,
                ["member"] = member.SourceMemberName,
                ["expected_kind"] = member.Kind.ToString(),
                ["actual_kind"] = string.Join(",", actualKinds.OrderBy(kind => kind.ToString()).Select(kind => kind.ToString()))
            }));
    }

    private static Dictionary<string, HashSet<FairyGuiGeneratedBindingMemberKind>> ReadMemberKinds(string fullPath)
    {
        var document = XDocument.Load(fullPath, LoadOptions.PreserveWhitespace);
        var members = new Dictionary<string, HashSet<FairyGuiGeneratedBindingMemberKind>>(StringComparer.Ordinal);
        foreach (var element in document.Descendants())
        {
            var memberName = (string?)element.Attribute("name");
            if (string.IsNullOrWhiteSpace(memberName))
            {
                continue;
            }

            var normalizedName = memberName.Trim();
            if (!members.TryGetValue(normalizedName, out var kinds))
            {
                kinds = new HashSet<FairyGuiGeneratedBindingMemberKind>();
                members[normalizedName] = kinds;
            }

            kinds.Add(DetermineMemberKind(fullPath, element));
        }

        return members;
    }

    private static FairyGuiGeneratedBindingMemberKind DetermineMemberKind(string fullPath, XElement element)
    {
        var localName = element.Name.LocalName;
        if (IsXmlElement(localName, "text") || IsXmlElement(localName, "richtext"))
        {
            return FairyGuiGeneratedBindingMemberKind.Text;
        }

        if (IsXmlElement(localName, "Button"))
        {
            return FairyGuiGeneratedBindingMemberKind.Button;
        }

        if (IsXmlElement(localName, "ProgressBar"))
        {
            return FairyGuiGeneratedBindingMemberKind.ProgressBar;
        }

        if (IsXmlElement(localName, "component"))
        {
            return DetermineComponentMemberKind(fullPath, element);
        }

        return FairyGuiGeneratedBindingMemberKind.Component;
    }

    private static FairyGuiGeneratedBindingMemberKind DetermineComponentMemberKind(string fullPath, XElement element)
    {
        if (HasDirectChild(element, "Button"))
        {
            return FairyGuiGeneratedBindingMemberKind.Button;
        }

        if (HasDirectChild(element, "ProgressBar"))
        {
            return FairyGuiGeneratedBindingMemberKind.ProgressBar;
        }

        return TryReadReferencedComponentKind(fullPath, element) ?? FairyGuiGeneratedBindingMemberKind.Component;
    }

    private static FairyGuiGeneratedBindingMemberKind? TryReadReferencedComponentKind(string fullPath, XElement element)
    {
        var fileName = (string?)element.Attribute("fileName");
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Contains("..", StringComparison.Ordinal))
        {
            return null;
        }

        var currentDirectory = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrWhiteSpace(currentDirectory))
        {
            return null;
        }

        var normalizedFileName = fileName.Trim().Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        if (Path.IsPathRooted(normalizedFileName))
        {
            return null;
        }

        var currentDirectoryRoot = Path.GetFullPath(currentDirectory);
        var referencedPath = Path.GetFullPath(Path.Combine(currentDirectoryRoot, normalizedFileName));
        if (!referencedPath.StartsWith(currentDirectoryRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            return null;
        }

        if (!File.Exists(referencedPath))
        {
            return null;
        }

        var document = XDocument.Load(referencedPath, LoadOptions.PreserveWhitespace);
        return DetermineComponentRootKind(document.Root);
    }

    private static FairyGuiGeneratedBindingMemberKind DetermineComponentRootKind(XElement? root)
    {
        if (root is null)
        {
            return FairyGuiGeneratedBindingMemberKind.Component;
        }

        var extension = (string?)root.Attribute("extention") ?? (string?)root.Attribute("extension");
        if (IsXmlElement(extension, "Button") || HasDirectChild(root, "Button"))
        {
            return FairyGuiGeneratedBindingMemberKind.Button;
        }

        if (IsXmlElement(extension, "ProgressBar") || HasDirectChild(root, "ProgressBar"))
        {
            return FairyGuiGeneratedBindingMemberKind.ProgressBar;
        }

        return FairyGuiGeneratedBindingMemberKind.Component;
    }

    private static bool HasDirectChild(XElement element, string localName)
    {
        return element.Elements().Any(child => IsXmlElement(child.Name.LocalName, localName));
    }

    private static bool IsXmlElement(string? actual, string expected)
    {
        return string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
    }

    private static void ValidateExistingGeneratedOutputs(
        string repositoryRoot,
        FairyGuiGeneratedBindingSourceModelOptions options,
        IReadOnlyList<FairyGuiGeneratedBindingPackageDefinition> packages,
        List<FairyGuiGeneratedBindingDiagnostic> diagnostics)
    {
        if (!options.ValidateExistingOutputFiles)
        {
            return;
        }

        foreach (var output in FairyGuiGeneratedBindingGenerator.CreateOutputs(packages, options))
        {
            var fullPath = Path.Combine(repositoryRoot, output.RelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(fullPath))
            {
                continue;
            }

            if (!string.Equals(File.ReadAllText(fullPath), output.SourceText, StringComparison.Ordinal))
            {
                diagnostics.Add(CreateDiagnostic(
                    "gf.ui.fairygui.binding.output_stale",
                    $"FairyGUI generated binding output `{output.RelativePath}` is stale.",
                    FrameworkDiagnosticSeverity.Error,
                    "Regenerate FairyGUI binding files with the deterministic Project Default generator.",
                    new Dictionary<string, string> { ["output"] = output.RelativePath }));
            }
        }
    }

    private static FairyGuiGeneratedBindingDiagnostic CreateDiagnostic(
        string code,
        string message,
        FrameworkDiagnosticSeverity severity,
        string action,
        IReadOnlyDictionary<string, string>? context = null)
    {
        return new FairyGuiGeneratedBindingDiagnostic(code, message, severity, action, context);
    }
}

/// <summary>
/// Deterministic local generator for Project Default FairyGUI binding constants.
/// </summary>
public sealed class FairyGuiGeneratedBindingGenerator
{
    /// <summary>Generates C# binding source files from a validated source model.</summary>
    public IReadOnlyList<FairyGuiGeneratedBindingOutput> Generate(FairyGuiGeneratedBindingSourceModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (!model.Succeeded)
        {
            throw new InvalidOperationException("Cannot generate FairyGUI binding source while the source model has error diagnostics.");
        }

        return CreateOutputs(model.Packages, model.Options);
    }

    internal static IReadOnlyList<FairyGuiGeneratedBindingOutput> CreateOutputs(
        IReadOnlyList<FairyGuiGeneratedBindingPackageDefinition> packages,
        FairyGuiGeneratedBindingSourceModelOptions options)
    {
        ArgumentNullException.ThrowIfNull(packages);
        ArgumentNullException.ThrowIfNull(options);

        return Array.AsReadOnly(packages
            .OrderBy(package => package.GeneratedClassName, StringComparer.Ordinal)
            .Select(package => CreateOutput(package, options))
            .ToArray());
    }

    private static FairyGuiGeneratedBindingOutput CreateOutput(
        FairyGuiGeneratedBindingPackageDefinition package,
        FairyGuiGeneratedBindingSourceModelOptions options)
    {
        var lines = new List<string>
        {
            "// <auto-generated />",
            "// Generator: " + options.GeneratorId,
            string.Empty,
            "namespace " + options.GeneratedNamespace + ";",
            string.Empty,
            "/// <summary>Generated binding metadata for the migrated FairyGUI `" + package.PackageName + "` package.</summary>",
            "public static class " + package.GeneratedClassName,
            "{",
            "    /// <summary>Stable framework UI key for this UIForm.</summary>",
            "    public const string UiKey = \"" + Escape(package.UiKey) + "\";",
            string.Empty,
            "    /// <summary>FairyGUI package name.</summary>",
            "    public const string PackageName = \"" + Escape(package.PackageName) + "\";",
            string.Empty,
            "    /// <summary>FairyGUI root component name.</summary>",
            "    public const string ComponentName = \"" + Escape(package.ComponentName) + "\";",
            string.Empty,
            "    /// <summary>Root component XML source path relative to the FairyGUI source root.</summary>",
            "    public const string MainComponentSourcePath = \"" + Escape(package.MainComponentRelativePath) + "\";"
        };

        foreach (var member in package.Members)
        {
            lines.Add(string.Empty);
            lines.Add("    /// <summary>Required FairyGUI member `" + member.SourceMemberName + "` from `" + member.SourceComponentRelativePath + "`.</summary>");
            lines.Add("    public const string " + member.ConstantName + "Name = \"" + Escape(member.SourceMemberName) + "\";");
            lines.Add("    /// <summary>Source XML file for `" + member.SourceMemberName + "`.</summary>");
            lines.Add("    public const string " + member.ConstantName + "SourcePath = \"" + Escape(member.SourceComponentRelativePath) + "\";");
        }

        lines.Add("}");

        return new FairyGuiGeneratedBindingOutput(
            options.OutputRootRelativePath + "/" + package.OutputRelativePath,
            string.Join("\n", lines) + "\n");
    }

    private static string Escape(string value)
    {
        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
    }
}
