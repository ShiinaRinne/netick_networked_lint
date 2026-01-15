using System.Collections.Concurrent;
using System.Reflection;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

// ReSharper disable once CheckNamespace
internal static class Program
{
    private static readonly HashSet<string> BaseNetworkableTypes = new(StringComparer.Ordinal)
    {
        // primitives
        "bool",
        "byte",
        "sbyte",
        "short",
        "ushort",
        "int",
        "uint",
        "long",
        "ulong",
        "float",
        "double",

        // Unity common structs
        "Vector2",
        "Vector3",
        "Vector2Int",
        "Vector3Int",
        "Quaternion",
        "Color",
        "Color32",

        // Netick wrappers (common)
        "NetworkBool",
        "NetworkString16",
        "NetworkString32",
        "NetworkString64",
        "NetworkString128",
        "Angle",
    };

    private static readonly HashSet<string> StrictAdditionalNetworkableTypes = new(StringComparer.Ordinal)
    {
        // Keep this list intentionally small; add project-specific types here when needed.
        // Example: FixedString128Bytes, Netick.FixedPoint, custom structs, etc.
    };

    // Rollback/resimulation repeats NetworkFixedUpdate on predicted objects.
    // NetworkUpdate is commonly used for input gathering and is NOT the typical resimulation hook.
    private static readonly string[] DefaultEntrypoints =
    {
        "NetworkFixedUpdate",
    };

    private sealed record MemberKey(string ClassId, string MemberName);

    private sealed record WriteSite(string FilePath, int Line, string[] CallChain, int ContextRadius);

    private enum MethodKind
    {
        Unknown = 0,
        SimTick = 1,
        SimResim = 2,
        Render = 3,
        Other = 4,
    }

    private enum Verdict
    {
        MustNetworked,
        Review,
        IgnoreOk,
        KeepNetworked,
        MaybeUnneeded,
    }

    private sealed class MemberInfo
    {
        public required ISymbol Symbol { get; init; }
        public required MemberKey Key { get; init; }
        public required string DeclFilePath { get; init; }
        public required string DeclClassName { get; init; }
        public required string TypeName { get; init; }
        public required bool IsNetworked { get; set; }
        public required bool IsIgnored { get; set; }
        public bool DeclaringTypeIsNetworkBehaviour { get; set; }
        public List<WriteSite> Writes { get; } = new();

        // Usage signals (within scanned files only).
        public bool ReadInResim { get; set; }
        public bool ReadInSimTick { get; set; }
        public bool ReadInRender { get; set; }
        public bool ReadInOther { get; set; }

        // Reads that appear inside simulation methods but are *not executed during resimulation*.
        // Example: reads under `if (!IsResimulating) { ... }`.
        public bool ReadInSimButNotResimulating { get; set; }
        public Site? FirstReadSimButNotResimulating { get; set; }

        // Reads in simulation methods that are likely safe temporaries (written earlier in the same method).
        // Example:
        //   _shootDir = ...;
        //   _shootPos = ... + _shootDir;
        public bool ReadInResimSafeTemp { get; set; }
        public Site? FirstReadResimSafeTemp { get; set; }
        public string[]? FirstReadResimSafeTempStack { get; set; }
        public bool ReadExternal { get; set; }
        public bool ReadExternalResim { get; set; }
        public bool ReadExternalTick { get; set; }
        public bool ReadExternalRender { get; set; }
        public bool ReadExternalOther { get; set; }

        public bool ReadExternalSimButNotResimulating { get; set; }
        public Site? FirstReadExternalSimButNotResimulating { get; set; }

        public bool WrittenExternal { get; set; }

        public Site? FirstWriteExternal { get; set; }
        public string? FirstWriteExternalKind { get; set; }

        public Site? FirstReadResim { get; set; }
        public Site? FirstReadSimTick { get; set; }
        public Site? FirstReadRender { get; set; }
        public Site? FirstReadOther { get; set; }
        public Site? FirstReadExternal { get; set; }
        public Site? FirstReadExternalResim { get; set; }
        public Site? FirstReadExternalTick { get; set; }
        public Site? FirstReadExternalRender { get; set; }
        public Site? FirstReadExternalOther { get; set; }

        public string[]? FirstReadResimStack { get; set; }
        public string[]? FirstReadSimTickStack { get; set; }
        public string[]? FirstReadExternalResimStack { get; set; }
        public string[]? FirstReadExternalTickStack { get; set; }
        public string[]? FirstReadExternalRenderStack { get; set; }

        public bool HasOnChangedCallback { get; set; }
        public List<Site> OnChangedSites { get; } = new();

        public RelevancyHint RelevancyHint { get; set; } = RelevancyHint.Unknown;
    }

    private sealed record Site(string FilePath, int Line);

    private enum RelevancyHint
    {
        Unknown = 0,
        OwnerOnly = 1,
        ServerOnly = 2,
        InputSource = 3,
    }

    private sealed record ClassPart(SyntaxTree Tree, ClassDeclarationSyntax Decl);

    private sealed class ClassGroup
    {
        public required INamedTypeSymbol TypeSymbol { get; init; }
        public required string ClassId { get; init; }
        public List<ClassPart> Parts { get; } = new();

        public Dictionary<IMethodSymbol, MethodDeclarationSyntax> Methods { get; } =
            new(SymbolEqualityComparer.Default);

        public HashSet<IMethodSymbol> SimReachable { get; } = new(SymbolEqualityComparer.Default);

        public Dictionary<IMethodSymbol, MethodKind> MethodKinds { get; } =
            new(SymbolEqualityComparer.Default);

        public Dictionary<IMethodSymbol, string[]> SimChainByMethod { get; } =
            new(SymbolEqualityComparer.Default);

        public Dictionary<ISymbol, MemberInfo> MembersBySymbol { get; } =
            new(SymbolEqualityComparer.Default);
    }

    public static int Main(string[] args)
    {
        var options = ParseArgs(args);
        if (options is null)
            return 2;

        return Run(
            rootPath: options.RootPath,
            relPaths: SplitPaths(options.Paths),
            explain: options.Explain,
            traceCalls: options.TraceCalls,
            maxDepth: Math.Max(0, options.MaxDepth),
            strict: options.Strict,
            failOnWarn: options.FailOnWarn,
            contextRadius: Math.Max(0, options.ContextRadius),
            force: options.Force,
            color: options.Color,
            markdown: options.Markdown,
            entrypoints: options.Entrypoints,
            dumpNetworked: options.DumpNetworked
        );
    }

    private sealed record Options(
        string RootPath,
        string Paths,
        bool Explain,
        bool TraceCalls,
        int MaxDepth,
        bool Strict,
        bool FailOnWarn,
        int ContextRadius,
        bool Force,
        string Color,
        string Markdown,
        string Entrypoints,
        bool DumpNetworked
    );

    private static Options? ParseArgs(string[] args)
    {
        var root = Directory.GetCurrentDirectory();
        var paths = "";
        // Default to verbose output (call chain + context) so reports are self-contained.
        var explain = true;
        var traceCalls = true;
        var maxDepth = 3;
        var strict = true;
        var failOnWarn = false;
        var contextRadius = 2;
        var force = false;
        var color = "auto";
        var markdown = "";
        var entrypoints = "";
        var dumpNetworked = false;

        string? ReadValue(ref int i)
        {
            if (i + 1 >= args.Length)
                return null;
            i++;
            return args[i];
        }

        for (var i = 0; i < args.Length; i++)
        {
            var a = args[i];
            switch (a)
            {
                case "-h":
                case "--help":
                    PrintHelp();
                    return null;
                case "--root":
                {
                    var v = ReadValue(ref i);
                    if (v is null)
                    {
                        Console.Error.WriteLine("Missing value for --root");
                        return null;
                    }
                    root = v;
                    break;
                }
                case "--paths":
                {
                    var v = ReadValue(ref i);
                    if (v is null)
                    {
                        Console.Error.WriteLine("Missing value for --paths");
                        return null;
                    }
                    paths = v;
                    break;
                }
                case "--explain":
                    explain = true;
                    break;
                case "--brief":
                case "--no-explain":
                    explain = false;
                    break;
                case "--trace-calls":
                    traceCalls = true;
                    break;
                case "--max-depth":
                {
                    var v = ReadValue(ref i);
                    if (v is null || !int.TryParse(v, out maxDepth) || maxDepth < 0)
                    {
                        Console.Error.WriteLine("Invalid value for --max-depth");
                        return null;
                    }
                    break;
                }
                case "--strict":
                    strict = true;
                    break;
                case "--fail-on-warn":
                    failOnWarn = true;
                    break;
                case "--context-radius":
                {
                    var v = ReadValue(ref i);
                    if (v is null || !int.TryParse(v, out contextRadius) || contextRadius < 0)
                    {
                        Console.Error.WriteLine("Invalid value for --context-radius");
                        return null;
                    }
                    break;
                }
                case "--force":
                case "--ignore-lint-ignore":
                    force = true;
                    break;
                case "--color":
                {
                    var v = ReadValue(ref i);
                    if (v is null)
                    {
                        Console.Error.WriteLine("Missing value for --color");
                        return null;
                    }
                    color = v.Trim();
                    break;
                }
                case "--markdown":
                {
                    var v = ReadValue(ref i);
                    if (v is null)
                    {
                        Console.Error.WriteLine("Missing value for --markdown");
                        return null;
                    }
                    markdown = v.Trim();
                    break;
                }
                case "--entrypoints":
                case "--entry-points":
                {
                    var v = ReadValue(ref i);
                    if (v is null)
                    {
                        Console.Error.WriteLine("Missing value for --entrypoints");
                        return null;
                    }
                    entrypoints = v;
                    break;
                }
                case "--dump-networked":
                    dumpNetworked = true;
                    break;
                default:
                    Console.Error.WriteLine($"Unknown argument: {a}");
                    PrintHelp();
                    return null;
            }
        }

        return new Options(
            RootPath: root,
            Paths: paths,
            Explain: explain,
            TraceCalls: traceCalls,
            MaxDepth: maxDepth,
            Strict: strict,
            FailOnWarn: failOnWarn,
            ContextRadius: contextRadius,
            Force: force,
            Color: color,
            Markdown: markdown,
            Entrypoints: entrypoints,
            DumpNetworked: dumpNetworked
        );
    }

    private static void PrintHelp()
    {
        Console.WriteLine("Netick simulation-state lint (Roslyn)\n");
        Console.WriteLine("Usage:");
        Console.WriteLine("  dotnet run --project .\\Tools\\netick_networked_lint_roslyn\\NetickNetworkedLintRoslyn.csproj -- [options]\n");
        Console.WriteLine("Options:");
        Console.WriteLine("  --root <dir>            Root directory to scan (default: current working directory)");
        Console.WriteLine("  --paths <p1;p2>         Semicolon-separated relative paths under root to scan");
        Console.WriteLine("  --explain               Include call chains and code context (default: on)");
        Console.WriteLine("  --brief                 Do not print call chains/context");
        Console.WriteLine("  --trace-calls           Trace cross-class call chains from simulation entrypoints (best-effort; default: on)");
        Console.WriteLine("  --max-depth <n>         Max depth for call tracing (default: 3)");
        Console.WriteLine("  --context-radius <n>    Lines of context to show around each write (default: 2)");
        Console.WriteLine("  --strict                Include primitives and additional common networkable types (default: on)");
        Console.WriteLine("  --fail-on-warn          Exit with code 2 if warnings are found");
        Console.WriteLine("  --force                 Ignore // netick-lint:ignore suppressions");
        Console.WriteLine("  --color <auto|always|never>  Colorize key output fields (default: auto)");
        Console.WriteLine("  --markdown <path>       Export report as Markdown to the given file");
        Console.WriteLine("  --dump-networked        Include a dump of all [Networked] members in the Markdown report");
        Console.WriteLine("  --entrypoints <a;b;c>   Override simulation entrypoints (e.g., NetworkFixedUpdate;NetworkUpdate;IFoo.OnTick)");
        Console.WriteLine("  --help                  Show help");
    }

    private static int Run(
        string rootPath,
        IReadOnlyList<string> relPaths,
        bool explain,
        bool traceCalls,
        int maxDepth,
        bool strict,
        bool failOnWarn,
        int contextRadius,
        bool force,
        string color,
        string markdown,
        string entrypoints,
        bool dumpNetworked)
    {
        var entrypointSet = BuildEntrypointSet(entrypoints);
        // User request: remove --audit-networked; audit is enabled when --force is set.
        var auditNetworked = force;
        var colorMode = NormalizeColorMode(color);
        var useColor = ShouldUseColor(colorMode);

        var networkable = new HashSet<string>(BaseNetworkableTypes, StringComparer.Ordinal);
        if (strict)
        {
            foreach (var t in StrictAdditionalNetworkableTypes)
                networkable.Add(t);
        }

        var files = EnumerateCsFiles(rootPath, relPaths).ToArray();
        if (files.Length == 0)
        {
            Console.WriteLine("[netick_networked_lint_roslyn] no files to scan");
            return 0;
        }

        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Latest);
        var treeArr = new SyntaxTree[files.Length];
        var fileTextCache = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Speed-up: parallel read/parse (Roslyn syntax trees are immutable).
        System.Threading.Tasks.Parallel.For(0, files.Length, i =>
        {
            var file = files[i];
            var text = File.ReadAllText(file);
            fileTextCache[file] = text;
            treeArr[i] = CSharpSyntaxTree.ParseText(text, parseOptions, path: file);
        });

        var trees = treeArr.ToList();

        var refs = BuildPlatformReferences();
        var compilation = CSharpCompilation.Create(
            assemblyName: "NetickNetworkedLintRoslyn",
            syntaxTrees: trees,
            references: refs,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );

        var modelCache = new Dictionary<SyntaxTree, SemanticModel>();
        SemanticModel GetModel(SyntaxTree t)
        {
            if (modelCache.TryGetValue(t, out var m))
                return m;
            m = compilation.GetSemanticModel(t, ignoreAccessibility: true);
            modelCache[t] = m;
            return m;
        }

        // 1) Index NetworkBehaviour partial class parts.
        var groupsById = new Dictionary<string, ClassGroup>(StringComparer.Ordinal);
        var groupsByType = new Dictionary<INamedTypeSymbol, ClassGroup>(SymbolEqualityComparer.Default);

        foreach (var tree in trees)
        {
            var model = GetModel(tree);
            var root = tree.GetRoot();
            foreach (var classDecl in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                if (model.GetDeclaredSymbol(classDecl) is not INamedTypeSymbol classSymbol)
                    continue;

                // IMPORTANT: Use semantic base-type checks here.
                // Partial class declarations often omit the base list in some parts, and relying on syntax
                // causes us to miss NetworkBehaviour members declared in those files.
                if (!IsNetworkBehaviourType(classSymbol))
                    continue;

                var classId = classSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                if (!groupsById.TryGetValue(classId, out var group))
                {
                    group = new ClassGroup
                    {
                        TypeSymbol = classSymbol,
                        ClassId = classId,
                    };
                    groupsById[classId] = group;
                    groupsByType[classSymbol] = group;
                }
                group.Parts.Add(new ClassPart(tree, classDecl));
            }
        }

        // 2) Collect members/methods per group and gather entrypoints.
        // We build a global call graph (cross-class) below so we can provide full call chains.
        var simRoots = new List<(IMethodSymbol Symbol, string Label, MethodKind Kind)>();
        foreach (var group in groupsById.Values)
        {
            CollectMembers(group, GetModel, force);
            CollectMethods(group, GetModel);
            CollectOnChangedCallbacks(group, GetModel);

            var roots = FindSimEntrypoints(group, GetModel, entrypointSet);
            if (roots.Count == 0)
                continue;

            foreach (var entry in roots)
            {
                var rootKind = IsResimEntrypointLabel(entry.Label) ? MethodKind.SimResim : MethodKind.SimTick;
                simRoots.Add((NormalizeMethodSymbol(entry.Symbol), entry.Label, rootKind));
            }
        }

        // 3) Scan symbol usages once (reads/writes) across all scanned files.
        var membersGlobal = new Dictionary<ISymbol, MemberInfo>(SymbolEqualityComparer.Default);
        foreach (var g in groupsById.Values)
        {
            foreach (var kv in g.MembersBySymbol)
                membersGlobal.TryAdd(kv.Key, kv.Value);
        }

        // Build cross-class call graph + reachability so reads/writes can be attributed to FixedUpdate chains.
        // If call tracing is disabled, we still treat the entrypoints themselves as reachable.
        var allMethods = CollectAllMethods(trees, GetModel);
        var allTypes = traceCalls ? CollectAllNamedTypes(trees, GetModel) : new List<INamedTypeSymbol>();
        var interfaceImpls = traceCalls ? BuildInterfaceImplementationMap(allTypes, allMethods) : new Dictionary<IMethodSymbol, List<IMethodSymbol>>(SymbolEqualityComparer.Default);
        var virtualOverrides = traceCalls ? BuildVirtualOverrideMap(allMethods) : new Dictionary<IMethodSymbol, List<IMethodSymbol>>(SymbolEqualityComparer.Default);
        var callGraph = traceCalls
            ? BuildCallGraph(allMethods, interfaceImpls, virtualOverrides, GetModel)
            : new Dictionary<IMethodSymbol, HashSet<IMethodSymbol>>(SymbolEqualityComparer.Default);
        var (simMethodKinds, simChainByMethod) = ComputeSimReachability(callGraph, simRoots, maxDepth);

        // Collect write sites for NetworkBehaviour members across ALL reachable methods (including other classes).
        CollectSimWritesAcrossTrees(trees, GetModel, membersGlobal, simMethodKinds, simChainByMethod, contextRadius, force);

        // Scan symbol usages (reads/writes) across all scanned files, using global method kind classification.
        ScanUsagesAcrossTrees(trees, GetModel, membersGlobal, simMethodKinds, simChainByMethod);

        // 4) Build unified report items.
        var items = new List<ReportItem>();
        foreach (var m in membersGlobal.Values)
        {
            if (!IsTypeNetworkable(m.TypeName, networkable))
                continue;

            if (m.Writes.Count > 0 && !m.IsNetworked)
            {
                if (!force && m.IsIgnored)
                    continue;

                if (m.DeclaringTypeIsNetworkBehaviour)
                {
                    var (verdict, confidence, reason) = ClassifyWithReason(m);
                    items.Add(new ReportItem(
                        Kind: ReportKind.MissingNetworked,
                        Member: m,
                        Verdict: verdict,
                        Confidence: confidence,
                        Reason: reason));
                }
                else
                {
                    var (verdict, confidence, reason) = ClassifyNonNetworkBehaviourStateWithReason(m);
                    items.Add(new ReportItem(
                        Kind: ReportKind.NonNetworkBehaviourState,
                        Member: m,
                        Verdict: verdict,
                        Confidence: confidence,
                        Reason: reason));
                }
            }

            if (auditNetworked && m.IsNetworked)
            {
                var (verdict, confidence, reason) = ClassifyNetworkedWithReason(m);
                items.Add(new ReportItem(
                    Kind: ReportKind.NetworkedAudit,
                    Member: m,
                    Verdict: verdict,
                    Confidence: confidence,
                    Reason: reason));
            }
        }

        items = items
            .OrderBy(i => i.Member.DeclFilePath, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.Member.DeclClassName, StringComparer.Ordinal)
            .ThenBy(i => i.Member.Key.MemberName, StringComparer.Ordinal)
            .ThenBy(i => i.Kind)
            .ToList();

        if (!string.IsNullOrWhiteSpace(markdown))
        {
            try
            {
                var md = BuildMarkdownReport(items, fileTextCache, explain, contextRadius, dumpNetworked, membersGlobal.Values);
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(markdown))!);
                File.WriteAllText(markdown, md, Encoding.UTF8);
                Console.WriteLine($"[netick_networked_lint_roslyn] markdown_written={markdown}");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[netick_networked_lint_roslyn] markdown export failed: {ex.Message}");
            }
        }

        if (items.Count == 0)
        {
            Console.WriteLine(Colorize("[netick_networked_lint_roslyn] OK (no warnings)", AnsiColor.Green, useColor));
            return 0;
        }

        var hasMissing = items.Any(i => i.Kind == ReportKind.MissingNetworked || i.Kind == ReportKind.NonNetworkBehaviourState);
        var header = hasMissing ? "[netick_networked_lint_roslyn] REPORT:" : "[netick_networked_lint_roslyn] AUDIT:";
        Console.WriteLine(Colorize(header, AnsiColor.Yellow, useColor));
        Console.WriteLine(Colorize("  Note: This is a heuristic tool. Always validate with rollback/resim behavior.", AnsiColor.Cyan, useColor));
        Console.WriteLine();

        var missingCount = 0;
        var auditCount = 0;
        var keep = 0;
        var maybe = 0;
        var must = 0;
        var review = 0;
        var ignoreOk = 0;

        foreach (var item in items)
        {
            var member = item.Member;

            Console.WriteLine(Colorize(member.DeclFilePath.Replace('\\', '/'), AnsiColor.Cyan, useColor));
            Console.WriteLine($"  {Colorize(member.DeclClassName + "." + member.Key.MemberName, AnsiColor.BrightYellow, useColor)} : {member.TypeName}");

            if (item.Kind == ReportKind.MissingNetworked || item.Kind == ReportKind.NonNetworkBehaviourState)
            {
                missingCount++;
                var verdictColor = item.Verdict switch
                {
                    Verdict.MustNetworked => AnsiColor.BrightRed,
                    Verdict.Review => AnsiColor.BrightYellow,
                    Verdict.IgnoreOk => AnsiColor.Green,
                    _ => AnsiColor.BrightYellow,
                };
                var issueLabel = item.Kind == ReportKind.MissingNetworked
                    ? "MISSING_[Networked]"
                    : "NON_NETWORKBEHAVIOUR_STATE";
                Console.WriteLine($"  issue: {Colorize(issueLabel, AnsiColor.BrightRed, useColor)}");
                Console.WriteLine($"  verdict: {Colorize(FormatVerdict(item.Verdict), verdictColor, useColor)} (confidence: {item.Confidence})");
                Console.WriteLine($"  reason: {item.Reason}");
                var hint = FormatRelevancyHint(member.RelevancyHint);
                if (hint is not null)
                    Console.WriteLine($"  relevancy_hint: {Colorize(hint, AnsiColor.BrightCyan, useColor)}");

                switch (item.Verdict)
                {
                    case Verdict.MustNetworked: must++; break;
                    case Verdict.Review: review++; break;
                    case Verdict.IgnoreOk: ignoreOk++; break;
                }

                Console.WriteLine();
                PrintReadSites(member, fileTextCache, explain, contextRadius, useColor);

                var orderedWrites = member.Writes
                    .OrderBy(w => w.FilePath, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(w => w.Line)
                    .ToList();

                for (var i = 0; i < orderedWrites.Count; i++)
                {
                    var w = orderedWrites[i];
                    Console.WriteLine($"  [write {i + 1}] at L{Colorize(w.Line.ToString(), AnsiColor.BrightCyan, useColor)}");
                    if (explain)
                    {
                        Console.WriteLine($"      stack: {string.Join(" -> ", w.CallChain)}");
                        Console.WriteLine("      context:");
                        Console.WriteLine(Indent(FormatContext(fileTextCache[w.FilePath], w.Line, w.ContextRadius), "          "));
                    }
                    Console.WriteLine();
                }
            }
            else
            {
                auditCount++;
                var verdictColor = item.Verdict switch
                {
                    Verdict.KeepNetworked => AnsiColor.Green,
                    Verdict.MaybeUnneeded => AnsiColor.BrightYellow,
                    Verdict.IgnoreOk => AnsiColor.Green,
                    Verdict.Review => AnsiColor.BrightYellow,
                    _ => AnsiColor.BrightYellow,
                };

                var issueLabel = item.Verdict switch
                {
                    Verdict.KeepNetworked => "NETWORKED_OK",
                    Verdict.MaybeUnneeded => "[Networked]_MAYBE_UNNEEDED",
                    _ => "NETWORKED_REVIEW",
                };

                if (item.Verdict == Verdict.KeepNetworked) keep++;
                else if (item.Verdict == Verdict.MaybeUnneeded) maybe++;

                Console.WriteLine($"  issue: {Colorize("NETWORKED_AUDIT", AnsiColor.BrightCyan, useColor)} ({Colorize(issueLabel, verdictColor, useColor)})");
                Console.WriteLine($"  verdict: {Colorize(FormatVerdict(item.Verdict), verdictColor, useColor)} (confidence: {item.Confidence})");
                Console.WriteLine($"  reason: {item.Reason}");
                Console.WriteLine();
                PrintReadSites(member, fileTextCache, explain, contextRadius, useColor);
                PrintWriteSites(member, fileTextCache, explain, useColor);
            }

            Console.WriteLine(new string('-', 88));
        }

        Console.WriteLine($"[netick_networked_lint_roslyn] missing={missingCount} (must={must}, review={review}, ignore_ok={ignoreOk}), audit={auditCount} (keep={keep}, maybe_unneeded={maybe})");

        return failOnWarn && missingCount > 0 ? 2 : 0;
    }

    private enum ReportKind
    {
        MissingNetworked = 0,
        NonNetworkBehaviourState = 1,
        NetworkedAudit = 2,
    }

    private sealed record ReportItem(
        ReportKind Kind,
        MemberInfo Member,
        Verdict Verdict,
        string Confidence,
        string Reason
    );

    private static (Verdict Verdict, string Confidence, string Reason) ClassifyNetworkedWithReason(MemberInfo m)
    {
        // [OnChanged] makes a member useful even without explicit reads.
        if (m.HasOnChangedCallback)
        {
            var oc = m.OnChangedSites
                .OrderBy(s => s.FilePath, StringComparer.OrdinalIgnoreCase)
                .ThenBy(s => s.Line)
                .FirstOrDefault();

            var reason = oc is null
                ? "[Networked] is referenced by [OnChanged] callbacks; change/event-driven state"
                : $"[Networked] is referenced by [OnChanged] callbacks (e.g. {ShortPath(oc.FilePath)}:L{oc.Line}); change/event-driven state";

            return (Verdict.KeepNetworked, "medium", reason);
        }

        // If it is read in resim/tick paths, it is strongly justified.
        if (m.ReadInResim || m.ReadExternalResim)
            return (Verdict.KeepNetworked, "high", "[Networked] is read in resim code (rollback-critical)" );
        if (m.ReadInSimTick || m.ReadExternalTick)
            return (Verdict.KeepNetworked, "medium", "[Networked] is read in non-resim tick code" );

        // Common case: written during sim and read only by render/view code (proxy visual state).
        if (m.Writes.Count > 0 && m.ReadInRender && !m.ReadInOther && !m.ReadExternalResim && !m.ReadExternalTick)
            return (Verdict.KeepNetworked, "medium", "[Networked] is written during sim and read in render/view code (proxy visual state)" );

        // Read only in render/other can still be valid; keep as review rather than unneeded.
        if (m.ReadInRender && !m.ReadInOther && !m.ReadExternal)
            return (Verdict.Review, "low", "[Networked] is read only in render/editor-like methods; verify it is needed for proxies" );
        if (m.ReadInOther || m.ReadExternalOther)
            return (Verdict.Review, "low", "[Networked] is referenced outside tick simulation; verify intent" );

        // No reads found anywhere.
        return (Verdict.MaybeUnneeded, "low", "[Networked] has no reads found in scanned files" );
    }

    private static (Verdict Verdict, string Confidence, string Reason) ClassifyNonNetworkBehaviourStateWithReason(MemberInfo m)
    {
        // If a member is only read under `if (!IsResimulating)` it cannot poison rollback/resimulation state.
        if ((m.ReadInSimButNotResimulating || m.ReadExternalSimButNotResimulating)
            && !(m.ReadInResim || m.ReadExternalResim)
            && !(m.ReadInSimTick || m.ReadExternalTick)
            && !(m.ReadInOther || m.ReadExternalOther))
        {
            return (Verdict.IgnoreOk, "high", "Written during tick but only read under !IsResimulating; safe for rollback (non-NetworkBehaviour state)" );
        }

        if (m.ReadInResim || m.ReadExternalResim)
            return (Verdict.MustNetworked, "high", "Rollback-critical state is read during resim, but the declaring type is not a NetworkBehaviour. Netick cannot rollback this member via [Networked]; move this state into a NetworkBehaviour [Networked] property or refactor to be deterministic without stored state." );

        if (m.ReadInSimTick || m.ReadExternalTick)
            return (Verdict.Review, "medium", "State is used during tick simulation, but the declaring type is not a NetworkBehaviour. Consider moving it into NetworkBehaviour [Networked] state if it must survive rollback/resim." );

        return (Verdict.Review, "low", "State is written during tick paths, but the declaring type is not a NetworkBehaviour. Review whether this should be rollback-safe." );
    }

    private static void CollectMembers(ClassGroup group, Func<SyntaxTree, SemanticModel> getModel, bool force)
    {
        foreach (var part in group.Parts)
        {
            var model = getModel(part.Tree);

            foreach (var field in part.Decl.Members.OfType<FieldDeclarationSyntax>())
            {
                foreach (var variable in field.Declaration.Variables)
                {
                    if (model.GetDeclaredSymbol(variable) is not IFieldSymbol fieldSymbol)
                        continue;
                    if (fieldSymbol.IsStatic)
                        continue;
                    if (!SymbolDeclaredInType(fieldSymbol, group.TypeSymbol))
                        continue;

                    var isNetworked = HasNetworkedAttribute(field.AttributeLists);
                    var isIgnored = !force && (HasLintIgnore(field.GetLeadingTrivia()) || HasLintIgnore(field.GetTrailingTrivia()));
                    var typeName = GetTypeName(field.Declaration.Type);

                    if (!group.MembersBySymbol.TryGetValue(fieldSymbol, out var info))
                    {
                        info = new MemberInfo
                        {
                            Symbol = fieldSymbol,
                            Key = new MemberKey(group.ClassId, fieldSymbol.Name),
                            DeclFilePath = part.Tree.FilePath,
                            DeclClassName = group.TypeSymbol.Name,
                            TypeName = typeName,
                            IsNetworked = isNetworked,
                            IsIgnored = isIgnored,
                            DeclaringTypeIsNetworkBehaviour = true,
                        };
                        group.MembersBySymbol[fieldSymbol] = info;
                    }
                    else
                    {
                        info.IsNetworked |= isNetworked;
                        info.IsIgnored |= isIgnored;
                    }
                }
            }

            foreach (var prop in part.Decl.Members.OfType<PropertyDeclarationSyntax>())
            {
                if (model.GetDeclaredSymbol(prop) is not IPropertySymbol propSymbol)
                    continue;
                if (propSymbol.IsStatic)
                    continue;
                if (!SymbolDeclaredInType(propSymbol, group.TypeSymbol))
                    continue;

                var isNetworked = HasNetworkedAttribute(prop.AttributeLists);
                var isIgnored = !force && (HasLintIgnore(prop.GetLeadingTrivia()) || HasLintIgnore(prop.GetTrailingTrivia()));
                var typeName = GetTypeName(prop.Type);

                if (!group.MembersBySymbol.TryGetValue(propSymbol, out var info))
                {
                    info = new MemberInfo
                    {
                        Symbol = propSymbol,
                        Key = new MemberKey(group.ClassId, propSymbol.Name),
                        DeclFilePath = part.Tree.FilePath,
                        DeclClassName = group.TypeSymbol.Name,
                        TypeName = typeName,
                        IsNetworked = isNetworked,
                        IsIgnored = isIgnored,
                        DeclaringTypeIsNetworkBehaviour = true,
                    };
                    group.MembersBySymbol[propSymbol] = info;
                }
                else
                {
                    info.IsNetworked |= isNetworked;
                    info.IsIgnored |= isIgnored;
                }
            }
        }
    }

    private static void CollectMethods(ClassGroup group, Func<SyntaxTree, SemanticModel> getModel)
    {
        foreach (var part in group.Parts)
        {
            var model = getModel(part.Tree);
            foreach (var m in part.Decl.Members.OfType<MethodDeclarationSyntax>())
            {
                if (model.GetDeclaredSymbol(m) is not IMethodSymbol ms)
                    continue;
                if (!SymbolDeclaredInType(ms, group.TypeSymbol))
                    continue;
                group.Methods[ms] = m;
            }
        }
    }

    private static List<(IMethodSymbol Symbol, string Label)> FindSimEntrypoints(ClassGroup group, Func<SyntaxTree, SemanticModel> getModel)
    {
        throw new NotSupportedException("Use FindSimEntrypoints(group, getModel, entrypointSet)");
    }

    private static List<(IMethodSymbol Symbol, string Label)> FindSimEntrypoints(
        ClassGroup group,
        Func<SyntaxTree, SemanticModel> getModel,
        HashSet<string> entrypointSet)
    {
        var roots = new List<(IMethodSymbol, string)>();

        foreach (var kv in group.Methods)
        {
            var mSyntax = kv.Value;
            var label = GetEntrypointLabel(mSyntax);
            if (label is null)
                continue;
            if (!entrypointSet.Contains(label))
                continue;
            roots.Add((kv.Key, label));
        }

        return roots;
    }

    private static void TraceSimReachableAndCollectWrites(
        ClassGroup group,
        Func<SyntaxTree, SemanticModel> getModel,
        IMethodSymbol entry,
        string entryLabel,
        MethodKind rootKind,
        bool traceCalls,
        int maxDepth,
        int contextRadius,
        bool force)
    {
        var visited = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
        var queue = new Queue<(IMethodSymbol Symbol, string[] Chain)>();

        queue.Enqueue((entry, new[] { entryLabel }));
        visited.Add(entry);
        group.SimReachable.Add(entry);
        SetMethodKind(group, entry, rootKind);
        group.SimChainByMethod.TryAdd(entry, new[] { entryLabel });

        while (queue.Count > 0)
        {
            var (current, chain) = queue.Dequeue();
            if (!group.Methods.TryGetValue(current, out var currentSyntax))
                continue;

            var model = getModel(currentSyntax.SyntaxTree);
            CollectWrites(model, group, currentSyntax, currentSyntax.SyntaxTree, chain, contextRadius, force);

            if (!traceCalls)
                continue;

            var depth = chain.Length - 1;
            if (depth >= maxDepth)
                continue;

            foreach (var called in FindSameClassCalls(model, group.TypeSymbol, currentSyntax))
            {
                if (!group.Methods.ContainsKey(called))
                    continue;

                if (visited.Add(called))
                {
                    group.SimReachable.Add(called);
                    SetMethodKind(group, called, rootKind);
                    var nextChain = chain.Concat(new[] { called.Name }).ToArray();
                    group.SimChainByMethod.TryAdd(called, nextChain);
                    queue.Enqueue((called, nextChain));
                }
            }
        }
    }

    private static void SetMethodKind(ClassGroup group, IMethodSymbol method, MethodKind kind)
    {
        if (!group.MethodKinds.TryGetValue(method, out var existing) || existing == MethodKind.Unknown)
        {
            group.MethodKinds[method] = kind;
            return;
        }

        // Upgrade sim tick -> resim when we discover a resim path.
        if (existing == MethodKind.SimTick && kind == MethodKind.SimResim)
        {
            group.MethodKinds[method] = MethodKind.SimResim;
            return;
        }

        // If it was previously classified as render/other but is reachable from a sim entrypoint,
        // the sim classification should win for rollback-safety reasoning.
        if ((existing == MethodKind.Render || existing == MethodKind.Other) && (kind == MethodKind.SimTick || kind == MethodKind.SimResim))
        {
            group.MethodKinds[method] = kind;
        }
    }

    private static bool IsResimEntrypointLabel(string label)
    {
        if (label.Equals("NetworkFixedUpdate", StringComparison.Ordinal))
            return true;

        // Explicit-interface methods are treated as "fixed-tick" hooks in this project.
        // This is conservative for rollback-safety and can be overridden by supplying custom entrypoints.
        return label.Contains('.', StringComparison.Ordinal);
    }

    private static bool CollectWrites(
        SemanticModel model,
        ClassGroup group,
        MethodDeclarationSyntax method,
        SyntaxTree tree,
        string[] chain,
        int contextRadius,
        bool force)
    {
        var body = (SyntaxNode?)method.Body ?? method.ExpressionBody;
        if (body is null)
            return false;

        var wroteAny = false;

        foreach (var assign in body.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (!force && (HasLintIgnore(assign.GetLeadingTrivia()) || HasLintIgnore(assign.GetTrailingTrivia())))
                continue;

            if (TryGetWrittenMemberSymbol(model, group.TypeSymbol, assign.Left, out var memberSymbol) &&
                group.MembersBySymbol.TryGetValue(memberSymbol, out var info))
            {
                if (!force && info.IsIgnored)
                    continue;
                var line = GetLine(tree, assign.SpanStart);
                info.Writes.Add(new WriteSite(tree.FilePath, line, chain, contextRadius));
                wroteAny = true;
            }
        }

        foreach (var unary in body.DescendantNodes().OfType<PrefixUnaryExpressionSyntax>())
        {
            if (unary.IsKind(SyntaxKind.PreIncrementExpression) || unary.IsKind(SyntaxKind.PreDecrementExpression))
            {
                if (!force && (HasLintIgnore(unary.GetLeadingTrivia()) || HasLintIgnore(unary.GetTrailingTrivia())))
                    continue;

                if (TryGetWrittenMemberSymbol(model, group.TypeSymbol, unary.Operand, out var memberSymbol) &&
                    group.MembersBySymbol.TryGetValue(memberSymbol, out var info))
                {
                    if (!force && info.IsIgnored)
                        continue;
                    var line = GetLine(tree, unary.SpanStart);
                    info.Writes.Add(new WriteSite(tree.FilePath, line, chain, contextRadius));
                    wroteAny = true;
                }
            }
        }

        foreach (var unary in body.DescendantNodes().OfType<PostfixUnaryExpressionSyntax>())
        {
            if (unary.IsKind(SyntaxKind.PostIncrementExpression) || unary.IsKind(SyntaxKind.PostDecrementExpression))
            {
                if (!force && (HasLintIgnore(unary.GetLeadingTrivia()) || HasLintIgnore(unary.GetTrailingTrivia())))
                    continue;

                if (TryGetWrittenMemberSymbol(model, group.TypeSymbol, unary.Operand, out var memberSymbol) &&
                    group.MembersBySymbol.TryGetValue(memberSymbol, out var info))
                {
                    if (!force && info.IsIgnored)
                        continue;
                    var line = GetLine(tree, unary.SpanStart);
                    info.Writes.Add(new WriteSite(tree.FilePath, line, chain, contextRadius));
                    wroteAny = true;
                }
            }
        }

        return wroteAny;
    }

    private static IEnumerable<IMethodSymbol> FindSameClassCalls(
        SemanticModel model,
        INamedTypeSymbol classSymbol,
        MethodDeclarationSyntax method)
    {
        var body = (SyntaxNode?)method.Body ?? method.ExpressionBody;
        if (body is null)
            yield break;

        foreach (var invocation in body.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            var symbol = model.GetSymbolInfo(invocation).Symbol as IMethodSymbol;
            if (symbol is null)
                continue;

            // Only follow methods declared on this class.
            if (SymbolDeclaredInType(symbol, classSymbol))
                yield return symbol;
        }
    }

    private static IMethodSymbol NormalizeMethodSymbol(IMethodSymbol method)
    {
        // Invocation symbols can be reduced/constructed; normalize so dictionary keys match.
        method = method.ReducedFrom ?? method;
        method = method.OriginalDefinition;
        return method;
    }

    private static string MethodChainLabel(IMethodSymbol method)
    {
        var typeName = method.ContainingType?.Name ?? "<type>";
        return typeName + "." + method.Name;
    }

    private static Dictionary<IMethodSymbol, MethodDeclarationSyntax> CollectAllMethods(
        IReadOnlyList<SyntaxTree> trees,
        Func<SyntaxTree, SemanticModel> getModel)
    {
        var methods = new Dictionary<IMethodSymbol, MethodDeclarationSyntax>(SymbolEqualityComparer.Default);
        var debug = string.Equals(Environment.GetEnvironmentVariable("NETICK_LINT_DEBUG"), "1", StringComparison.Ordinal);
        foreach (var tree in trees)
        {
            var model = getModel(tree);
            var root = tree.GetRoot();
            foreach (var m in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (model.GetDeclaredSymbol(m) is not IMethodSymbol ms)
                {
                    if (debug)
                    {
                        var id = m.Identifier.ValueText;
                        var parentType = m.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault()?.Identifier.ValueText ?? "<type>";
                        if (parentType.Contains("EarlyUpdateBrain", StringComparison.Ordinal) ||
                            parentType.Contains("HeadContactCheck", StringComparison.Ordinal) ||
                            parentType.Contains("ExtraForce", StringComparison.Ordinal) ||
                            id.Equals("NetworkFixedUpdate", StringComparison.Ordinal) ||
                            id.Equals("OnUpdate", StringComparison.Ordinal))
                        {
                            var loc = m.GetLocation().GetLineSpan();
                            Console.WriteLine($"[debug-methods] no symbol for {parentType}.{id} @ {Path.GetFileName(loc.Path)}:{loc.StartLinePosition.Line + 1}");
                        }
                    }
                    continue;
                }
                ms = NormalizeMethodSymbol(ms);
                methods.TryAdd(ms, m);
            }
        }

        return methods;
    }

    private static Dictionary<IMethodSymbol, HashSet<IMethodSymbol>> BuildCallGraph(
        Dictionary<IMethodSymbol, MethodDeclarationSyntax> methods,
        Dictionary<IMethodSymbol, List<IMethodSymbol>> interfaceImpls,
        Dictionary<IMethodSymbol, List<IMethodSymbol>> virtualOverrides,
        Func<SyntaxTree, SemanticModel> getModel)
    {
        var graph = new Dictionary<IMethodSymbol, HashSet<IMethodSymbol>>(SymbolEqualityComparer.Default);
        var debug = string.Equals(Environment.GetEnvironmentVariable("NETICK_LINT_DEBUG"), "1", StringComparison.Ordinal);

        foreach (var kv in methods)
        {
            var caller = kv.Key;
            var syntax = kv.Value;
            var body = (SyntaxNode?)syntax.Body ?? syntax.ExpressionBody;
            if (body is null)
                continue;

            var model = getModel(syntax.SyntaxTree);

            foreach (var inv in body.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                var info = model.GetSymbolInfo(inv);
                var sym = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();

                if (debug && caller.ContainingType is not null &&
                    (caller.ContainingType.Name.Contains("EarlyUpdateBrain", StringComparison.Ordinal) ||
                     caller.ContainingType.Name.Contains("HeadContactCheck", StringComparison.Ordinal) ||
                     caller.ContainingType.Name.Contains("ExtraForce", StringComparison.Ordinal)))
                {
                    var loc = inv.GetLocation().GetLineSpan();
                    var locText = $"{Path.GetFileName(loc.Path)}:{loc.StartLinePosition.Line + 1}";
                    Console.WriteLine($"[debug-callgraph] caller={caller.ContainingType.Name}.{caller.Name} inv@{locText} expr={inv.Expression}");
                    Console.WriteLine($"[debug-callgraph]   sym={(sym is null ? "<null>" : sym.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat))}");
                    if (sym is null && info.CandidateSymbols.Length > 0)
                        Console.WriteLine($"[debug-callgraph]   candidates={info.CandidateSymbols.Length}");
                }

                if (sym is not IMethodSymbol called)
                {
                    var argCount = inv.ArgumentList?.Arguments.Count ?? 0;

                    // Best-effort fallback: if the invocation target is an interface-typed expression,
                    // connect to all implementations of a matching interface method.
                    if (inv.Expression is MemberAccessExpressionSyntax ma)
                    {
                        var methodName = ma.Name.Identifier.ValueText;
                        var receiverType = model.GetTypeInfo(ma.Expression).Type as INamedTypeSymbol;

                        // 1) If we can resolve the receiver type as an interface, use its members.
                        if (receiverType?.TypeKind == TypeKind.Interface)
                        {
                            foreach (var ifaceMethod in receiverType.GetMembers(methodName).OfType<IMethodSymbol>())
                            {
                                if (ifaceMethod.Parameters.Length != argCount)
                                    continue;

                                var key = NormalizeMethodSymbol(ifaceMethod);
                                if (!interfaceImpls.TryGetValue(key, out var ifaceImplsForMethod))
                                    continue;

                                if (!graph.TryGetValue(caller, out var callerSet))
                                {
                                    callerSet = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
                                    graph[caller] = callerSet;
                                }

                                foreach (var impl in ifaceImplsForMethod)
                                    callerSet.Add(NormalizeMethodSymbol(impl));
                            }

                            if (debug && caller.ContainingType is not null && caller.ContainingType.Name.Contains("EarlyUpdateBrain", StringComparison.Ordinal))
                            {
                                Console.WriteLine($"[debug-callgraph]   fallback-interface-call receiver={receiverType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)} kind={receiverType.TypeKind} method={methodName}/{argCount}");
                            }
                        }
                        else
                        {
                            // 2) If binding is degraded (often due to missing Unity/Netick refs), Roslyn may give
                            //    an error type for the receiver even though we *did* collect explicit-interface impls.
                            //    In that case, match against interfaceImpls keys by receiver type name/display.
                            var receiverName = receiverType?.Name;
                            var receiverDisplay = receiverType?.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

                            List<IMethodSymbol>? matchedIfaceKeys = null;
                            foreach (var ifaceKey0 in interfaceImpls.Keys)
                            {
                                var ifaceKey = NormalizeMethodSymbol(ifaceKey0);
                                if (!ifaceKey.Name.Equals(methodName, StringComparison.Ordinal) || ifaceKey.Parameters.Length != argCount)
                                    continue;

                                if (receiverType is not null)
                                {
                                    var ifaceType = ifaceKey.ContainingType;
                                    if (ifaceType is null)
                                        continue;

                                    var ifaceTypeName = ifaceType.Name;
                                    if (!string.IsNullOrEmpty(receiverName) && ifaceTypeName.Equals(receiverName, StringComparison.Ordinal))
                                    {
                                        matchedIfaceKeys ??= new List<IMethodSymbol>();
                                        matchedIfaceKeys.Add(ifaceKey);
                                        continue;
                                    }

                                    if (!string.IsNullOrEmpty(receiverDisplay))
                                    {
                                        var ifaceTypeDisplay = ifaceType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                                        if (ifaceTypeDisplay.Equals(receiverDisplay, StringComparison.Ordinal) ||
                                            ifaceTypeDisplay.EndsWith(receiverDisplay, StringComparison.Ordinal) ||
                                            receiverDisplay.EndsWith(ifaceTypeDisplay, StringComparison.Ordinal))
                                        {
                                            matchedIfaceKeys ??= new List<IMethodSymbol>();
                                            matchedIfaceKeys.Add(ifaceKey);
                                        }
                                    }
                                }
                            }

                            // 3) Last resort: if there is exactly one interface method in our map with this name/arity,
                            //    assume it is the target.
                            if (matchedIfaceKeys is null)
                            {
                                var candidateSet = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
                                foreach (var k0 in interfaceImpls.Keys)
                                {
                                    var k = NormalizeMethodSymbol(k0);
                                    if (k.Name.Equals(methodName, StringComparison.Ordinal) && k.Parameters.Length == argCount)
                                        candidateSet.Add(k);
                                }

                                var candidates = candidateSet.ToList();
                                if (candidates.Count == 1)
                                    matchedIfaceKeys = candidates;
                            }

                            if (matchedIfaceKeys is not null)
                            {
                                if (!graph.TryGetValue(caller, out var callerSet))
                                {
                                    callerSet = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
                                    graph[caller] = callerSet;
                                }

                                foreach (var ifaceKey in matchedIfaceKeys)
                                {
                                    if (!interfaceImpls.TryGetValue(ifaceKey, out var ifaceImplsForMethod))
                                        continue;
                                    foreach (var impl in ifaceImplsForMethod)
                                        callerSet.Add(NormalizeMethodSymbol(impl));
                                }

                                if (debug && caller.ContainingType is not null && caller.ContainingType.Name.Contains("EarlyUpdateBrain", StringComparison.Ordinal))
                                {
                                    var receiverText = receiverDisplay ?? receiverName ?? "<unknown>";
                                    Console.WriteLine($"[debug-callgraph]   fallback-interface-call(receiver-map) receiver={receiverText} kind={(receiverType is null ? "<null>" : receiverType.TypeKind.ToString())} method={methodName}/{argCount} keys={matchedIfaceKeys.Count}");
                                }
                            }
                            else
                            {
                                // 4) Foreach element-type fallback:
                                //    foreach (var update in _updates) { update.OnUpdate(dt); }
                                // If `update` is an error-type `var`, infer the intended interface from the collection element type.
                                if (ma.Expression is IdentifierNameSyntax receiverId)
                                {
                                    var foreachStmt = inv.Ancestors().OfType<ForEachStatementSyntax>()
                                        .FirstOrDefault(f => f.Identifier.ValueText == receiverId.Identifier.ValueText);
                                    if (foreachStmt is not null)
                                    {
                                        var collectionType = model.GetTypeInfo(foreachStmt.Expression).Type as INamedTypeSymbol;
                                        var elemType = collectionType?.TypeArguments.FirstOrDefault() as INamedTypeSymbol;
                                        var elemName = elemType?.Name;
                                        var elemDisplay = elemType?.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

                                        List<IMethodSymbol>? elemMatchedKeys = null;
                                        foreach (var ifaceKey0 in interfaceImpls.Keys)
                                        {
                                            var ifaceKey = NormalizeMethodSymbol(ifaceKey0);
                                            if (!ifaceKey.Name.Equals(methodName, StringComparison.Ordinal) || ifaceKey.Parameters.Length != argCount)
                                                continue;

                                            var ifaceType = ifaceKey.ContainingType;
                                            if (ifaceType is null)
                                                continue;

                                            if (!string.IsNullOrEmpty(elemName) && ifaceType.Name.Equals(elemName, StringComparison.Ordinal))
                                            {
                                                elemMatchedKeys ??= new List<IMethodSymbol>();
                                                elemMatchedKeys.Add(ifaceKey);
                                                continue;
                                            }

                                            if (!string.IsNullOrEmpty(elemDisplay))
                                            {
                                                var ifaceTypeDisplay = ifaceType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                                                if (ifaceTypeDisplay.Equals(elemDisplay, StringComparison.Ordinal) ||
                                                    ifaceTypeDisplay.EndsWith(elemDisplay, StringComparison.Ordinal) ||
                                                    elemDisplay.EndsWith(ifaceTypeDisplay, StringComparison.Ordinal))
                                                {
                                                    elemMatchedKeys ??= new List<IMethodSymbol>();
                                                    elemMatchedKeys.Add(ifaceKey);
                                                }
                                            }
                                        }

                                        if (elemMatchedKeys is not null)
                                        {
                                            if (!graph.TryGetValue(caller, out var callerSet))
                                            {
                                                callerSet = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
                                                graph[caller] = callerSet;
                                            }

                                            foreach (var ifaceKey in elemMatchedKeys)
                                            {
                                                if (!interfaceImpls.TryGetValue(ifaceKey, out var ifaceImplsForMethod))
                                                    continue;
                                                foreach (var impl in ifaceImplsForMethod)
                                                    callerSet.Add(NormalizeMethodSymbol(impl));
                                            }

                                            if (debug && caller.ContainingType is not null && caller.ContainingType.Name.Contains("EarlyUpdateBrain", StringComparison.Ordinal))
                                            {
                                                var elemText = elemDisplay ?? elemName ?? "<unknown>";
                                                Console.WriteLine($"[debug-callgraph]   fallback-interface-call(foreach-elem) elem={elemText} method={methodName}/{argCount} keys={elemMatchedKeys.Count}");
                                            }

                                            // Successfully recovered; don't spam the no-match log.
                                            continue;
                                        }
                                    }
                                }

                                if (debug && caller.ContainingType is not null && caller.ContainingType.Name.Contains("EarlyUpdateBrain", StringComparison.Ordinal))
                                {
                                    var receiverText = receiverDisplay ?? receiverName ?? "<unknown>";
                                    Console.WriteLine($"[debug-callgraph]   fallback-interface-call(no-match) receiver={receiverText} kind={(receiverType is null ? "<null>" : receiverType.TypeKind.ToString())} method={methodName}/{argCount}");
                                }
                            }
                        }
                    }

                    // Null-conditional call: receiver?.Method(args)
                    if (inv.Expression is MemberBindingExpressionSyntax mb && inv.Parent is ConditionalAccessExpressionSyntax ca)
                    {
                        var receiverType = model.GetTypeInfo(ca.Expression).Type as INamedTypeSymbol;
                        if (receiverType?.TypeKind == TypeKind.Interface)
                        {
                            var methodName = mb.Name.Identifier.ValueText;
                            foreach (var ifaceMethod in receiverType.GetMembers(methodName).OfType<IMethodSymbol>())
                            {
                                if (ifaceMethod.Parameters.Length != argCount)
                                    continue;

                                var key = NormalizeMethodSymbol(ifaceMethod);
                                if (!interfaceImpls.TryGetValue(key, out var ifaceImplsForMethod))
                                    continue;

                                if (!graph.TryGetValue(caller, out var callerSet))
                                {
                                    callerSet = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
                                    graph[caller] = callerSet;
                                }

                                foreach (var impl in ifaceImplsForMethod)
                                    callerSet.Add(NormalizeMethodSymbol(impl));
                            }
                        }
                    }

                    // Direct call in current type/base types: MethodName(args)
                    // This is important when argument typing fails due to missing external references,
                    // but the method name/arity is still unambiguous (e.g., EarlyUpdateBrain.OnUpdate(...)).
                    if (inv.Expression is IdentifierNameSyntax id)
                    {
                        var methodName = id.Identifier.ValueText;
                        for (var t = caller.ContainingType; t is not null; t = t.BaseType)
                        {
                            foreach (var cand in t.GetMembers(methodName).OfType<IMethodSymbol>())
                            {
                                if (cand.Parameters.Length != argCount)
                                    continue;

                                var norm = NormalizeMethodSymbol(cand);
                                if (!methods.ContainsKey(norm))
                                    continue;

                                if (!graph.TryGetValue(caller, out var callerSet))
                                {
                                    callerSet = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
                                    graph[caller] = callerSet;
                                }

                                callerSet.Add(norm);
                            }
                        }
                    }

                    continue;
                }

                called = NormalizeMethodSymbol(called);

                if (debug && called.ContainingType is not null && called.ContainingType.TypeKind == TypeKind.Interface &&
                    caller.ContainingType is not null && caller.ContainingType.Name.Contains("EarlyUpdateBrain", StringComparison.Ordinal))
                {
                    var direct = interfaceImpls.TryGetValue(called, out var implsHit) ? implsHit.Count : 0;
                    Console.WriteLine($"[debug-callgraph]   interface-call {called.ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}.{called.Name}/{called.Parameters.Length} impls={direct}");
                }
                if (!graph.TryGetValue(caller, out var set))
                {
                    set = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
                    graph[caller] = set;
                }

                if (methods.ContainsKey(called))
                {
                    set.Add(called);

                    // Interface dispatch: even if the interface method declaration is scanned,
                    // also connect directly to all scanned concrete implementations.
                    if (called.ContainingType is not null && called.ContainingType.TypeKind == TypeKind.Interface &&
                        interfaceImpls.TryGetValue(called, out var implsFromIface))
                    {
                        foreach (var impl in implsFromIface)
                            set.Add(NormalizeMethodSymbol(impl));
                    }

                    // Virtual dispatch: add all scanned overrides as possible targets.
                    if (virtualOverrides.TryGetValue(called, out var overrides))
                    {
                        foreach (var o in overrides)
                            set.Add(NormalizeMethodSymbol(o));
                    }

                    continue;
                }

                // Interface dispatch: connect to all scanned implementations.
                if (called.ContainingType is not null && called.ContainingType.TypeKind == TypeKind.Interface &&
                    interfaceImpls.TryGetValue(called, out var impls))
                {
                    foreach (var impl in impls)
                        set.Add(NormalizeMethodSymbol(impl));
                }
            }

            // Treat constructors as calls as well (best-effort), so helper logic in constructors can be traced.
            foreach (var obj in body.DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
            {
                var info = model.GetSymbolInfo(obj);
                var sym = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
                if (sym is not IMethodSymbol ctor)
                    continue;

                ctor = NormalizeMethodSymbol(ctor);
                if (!methods.ContainsKey(ctor))
                    continue;

                if (!graph.TryGetValue(caller, out var set))
                {
                    set = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
                    graph[caller] = set;
                }

                set.Add(ctor);
            }
        }

        return graph;
    }

    private static Dictionary<IMethodSymbol, List<IMethodSymbol>> BuildVirtualOverrideMap(
        Dictionary<IMethodSymbol, MethodDeclarationSyntax> methods)
    {
        var map = new Dictionary<IMethodSymbol, List<IMethodSymbol>>(SymbolEqualityComparer.Default);

        foreach (var method in methods.Keys)
        {
            if (method.OverriddenMethod is null)
                continue;

            var overrideImpl = NormalizeMethodSymbol(method);
            var currentBase = method.OverriddenMethod;
            while (currentBase is not null)
            {
                var baseKey = NormalizeMethodSymbol(currentBase);
                if (!map.TryGetValue(baseKey, out var list))
                {
                    list = new List<IMethodSymbol>();
                    map[baseKey] = list;
                }

                if (!list.Any(m => SymbolEqualityComparer.Default.Equals(m, overrideImpl)))
                    list.Add(overrideImpl);

                currentBase = currentBase.OverriddenMethod;
            }
        }

        return map;
    }

    private static List<INamedTypeSymbol> CollectAllNamedTypes(
        IReadOnlyList<SyntaxTree> trees,
        Func<SyntaxTree, SemanticModel> getModel)
    {
        var result = new List<INamedTypeSymbol>();
        var seen = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);

        foreach (var tree in trees)
        {
            var model = getModel(tree);
            var root = tree.GetRoot();
            foreach (var t in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (model.GetDeclaredSymbol(t) is not INamedTypeSymbol ts)
                    continue;
                if (seen.Add(ts))
                    result.Add(ts);
            }
        }

        return result;
    }

    private static Dictionary<IMethodSymbol, List<IMethodSymbol>> BuildInterfaceImplementationMap(
        IEnumerable<INamedTypeSymbol> types,
        Dictionary<IMethodSymbol, MethodDeclarationSyntax> methods)
    {
        var methodSet = new HashSet<IMethodSymbol>(methods.Keys, SymbolEqualityComparer.Default);
        var map = new Dictionary<IMethodSymbol, List<IMethodSymbol>>(SymbolEqualityComparer.Default);

        // 0) Explicit-interface implementations are robust even when type/interface binding is degraded
        // (e.g., missing Unity/Netick references). Seed the map from method symbols directly.
        foreach (var impl0 in methods.Keys)
        {
            var impl = NormalizeMethodSymbol(impl0);
            foreach (var ifaceMember0 in impl0.ExplicitInterfaceImplementations)
            {
                var ifaceMember = NormalizeMethodSymbol(ifaceMember0);
                if (!map.TryGetValue(ifaceMember, out var list))
                {
                    list = new List<IMethodSymbol>();
                    map[ifaceMember] = list;
                }

                if (!list.Any(m => SymbolEqualityComparer.Default.Equals(m, impl)))
                    list.Add(impl);
            }
        }

        foreach (var type in types)
        {
            // Interfaces map to themselves; we only care about concrete implementers.
            if (type.TypeKind == TypeKind.Interface)
                continue;

            foreach (var iface in type.AllInterfaces)
            {
                foreach (var member in iface.GetMembers().OfType<IMethodSymbol>())
                {
                    var impl = type.FindImplementationForInterfaceMember(member) as IMethodSymbol;
                    if (impl is null)
                        continue;

                    impl = NormalizeMethodSymbol(impl);
                    if (!methodSet.Contains(impl))
                        continue;

                    var key = NormalizeMethodSymbol(member);
                    if (!map.TryGetValue(key, out var list))
                    {
                        list = new List<IMethodSymbol>();
                        map[key] = list;
                    }

                    // Avoid duplicates if multiple partial declarations produce equivalent symbols.
                    if (!list.Any(m => SymbolEqualityComparer.Default.Equals(m, impl)))
                        list.Add(impl);
                }
            }
        }

        return map;
    }

    private static (Dictionary<IMethodSymbol, MethodKind> Kinds, Dictionary<IMethodSymbol, string[]> Chains)
        ComputeSimReachability(
            Dictionary<IMethodSymbol, HashSet<IMethodSymbol>> callGraph,
            List<(IMethodSymbol Symbol, string Label, MethodKind Kind)> roots,
            int maxDepth)
    {
        var kinds = new Dictionary<IMethodSymbol, MethodKind>(SymbolEqualityComparer.Default);
        var chains = new Dictionary<IMethodSymbol, string[]>(SymbolEqualityComparer.Default);

        // Queue items carry their chain depth.
        var queue = new Queue<(IMethodSymbol Method, MethodKind Kind, string[] Chain, int Depth)>();

        foreach (var r in roots)
        {
            var root = NormalizeMethodSymbol(r.Symbol);
            var chain = new[] { (root.ContainingType?.Name ?? "<type>") + "." + r.Label };

            if (!kinds.TryGetValue(root, out var existing) || existing == MethodKind.Unknown ||
                (existing == MethodKind.SimTick && r.Kind == MethodKind.SimResim) ||
                (existing == MethodKind.Other || existing == MethodKind.Render))
            {
                kinds[root] = r.Kind;
                chains[root] = chain;
                queue.Enqueue((root, r.Kind, chain, 0));
            }
        }

        while (queue.Count > 0)
        {
            var (current, currentKind, currentChain, depth) = queue.Dequeue();
            if (depth >= maxDepth)
                continue;

            if (!callGraph.TryGetValue(current, out var callees) || callees.Count == 0)
                continue;

            foreach (var callee0 in callees)
            {
                var callee = NormalizeMethodSymbol(callee0);
                var nextKind = currentKind == MethodKind.SimResim ? MethodKind.SimResim : MethodKind.SimTick;
                var nextChain = currentChain.Concat(new[] { MethodChainLabel(callee) }).ToArray();

                if (kinds.TryGetValue(callee, out var existing))
                {
                    if (existing == MethodKind.SimResim)
                        continue;

                    // Upgrade tick -> resim if we discover a resim path.
                    if (existing == MethodKind.SimTick && nextKind == MethodKind.SimResim)
                    {
                        kinds[callee] = MethodKind.SimResim;
                        chains[callee] = nextChain;
                        queue.Enqueue((callee, nextKind, nextChain, depth + 1));
                    }

                    continue;
                }

                kinds[callee] = nextKind;
                chains[callee] = nextChain;
                queue.Enqueue((callee, nextKind, nextChain, depth + 1));
            }
        }

        return (kinds, chains);
    }

    private static IMethodSymbol? GetContainingMethodSymbol(SemanticModel model, SyntaxNode node)
    {
        var methodDecl = node.AncestorsAndSelf().OfType<MethodDeclarationSyntax>().FirstOrDefault();
        if (methodDecl is not null)
            return model.GetDeclaredSymbol(methodDecl) as IMethodSymbol;

        var localFunc = node.AncestorsAndSelf().OfType<LocalFunctionStatementSyntax>().FirstOrDefault();
        if (localFunc is not null)
            return model.GetDeclaredSymbol(localFunc) as IMethodSymbol;

        return null;
    }

    private static bool TryGetReferencedMemberSymbol(SemanticModel model, ExpressionSyntax expr, out ISymbol memberSymbol)
    {
        memberSymbol = null!;

        while (expr is ParenthesizedExpressionSyntax paren)
            expr = paren.Expression;

        var symbol = model.GetSymbolInfo(expr).Symbol;
        if (symbol is null)
            return false;

        if (symbol is IFieldSymbol fs)
        {
            if (fs.IsStatic)
                return false;
            memberSymbol = fs;
            return true;
        }

        if (symbol is IPropertySymbol ps)
        {
            if (ps.IsStatic)
                return false;
            memberSymbol = ps;
            return true;
        }

        return false;
    }

    private static void CollectSimWritesAcrossTrees(
        IReadOnlyList<SyntaxTree> trees,
        Func<SyntaxTree, SemanticModel> getModel,
        Dictionary<ISymbol, MemberInfo> members,
        Dictionary<IMethodSymbol, MethodKind> methodKinds,
        Dictionary<IMethodSymbol, string[]> simChainByMethod,
        int contextRadius,
        bool force)
    {
        foreach (var tree in trees)
        {
            var model = getModel(tree);
            var root = tree.GetRoot();

            foreach (var assign in root.DescendantNodes().OfType<AssignmentExpressionSyntax>())
            {
                if (!force && (HasLintIgnore(assign.GetLeadingTrivia()) || HasLintIgnore(assign.GetTrailingTrivia())))
                    continue;

                if (!TryGetReferencedMemberSymbol(model, assign.Left, out var memberSymbol))
                    continue;

                if (!members.TryGetValue(memberSymbol, out var member))
                {
                    // Allow reporting rollback-unsafe state on non-NetworkBehaviour types (e.g., helper components).
                    if (memberSymbol.ContainingType is null)
                        continue;

                    var declFilePath = memberSymbol.Locations.FirstOrDefault(l => l.IsInSource)?.SourceTree?.FilePath ?? tree.FilePath;
                    var declTypeName = memberSymbol.ContainingType.Name;
                    var classId = memberSymbol.ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

                    var typeName = memberSymbol switch
                    {
                        IFieldSymbol fs => fs.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                        IPropertySymbol ps => ps.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                        _ => "<type>",
                    };

                    member = new MemberInfo
                    {
                        Symbol = memberSymbol,
                        Key = new MemberKey(classId, memberSymbol.Name),
                        DeclFilePath = declFilePath,
                        DeclClassName = declTypeName,
                        TypeName = typeName,
                        IsNetworked = false,
                        IsIgnored = false,
                        DeclaringTypeIsNetworkBehaviour = IsNetworkBehaviourType(memberSymbol.ContainingType),
                    };

                    members[memberSymbol] = member;
                }

                if (!force && member.IsIgnored)
                    continue;

                var containing = GetContainingMethodSymbol(model, assign);
                if (containing is null)
                    continue;
                containing = NormalizeMethodSymbol(containing);

                if (!methodKinds.TryGetValue(containing, out var kind) || (kind != MethodKind.SimResim && kind != MethodKind.SimTick))
                    continue;

                var chain = simChainByMethod.TryGetValue(containing, out var c) ? c : new[] { MethodChainLabel(containing) };
                var line = GetLine(tree, assign.SpanStart);
                member.Writes.Add(new WriteSite(tree.FilePath, line, chain, contextRadius));
            }

            foreach (var unary in root.DescendantNodes().OfType<PrefixUnaryExpressionSyntax>())
            {
                if (!(unary.IsKind(SyntaxKind.PreIncrementExpression) || unary.IsKind(SyntaxKind.PreDecrementExpression)))
                    continue;
                if (!force && (HasLintIgnore(unary.GetLeadingTrivia()) || HasLintIgnore(unary.GetTrailingTrivia())))
                    continue;
                if (!TryGetReferencedMemberSymbol(model, unary.Operand, out var memberSymbol))
                    continue;
                if (!members.TryGetValue(memberSymbol, out var member))
                    continue;
                if (!force && member.IsIgnored)
                    continue;
                var containing = GetContainingMethodSymbol(model, unary);
                if (containing is null)
                    continue;
                containing = NormalizeMethodSymbol(containing);
                if (!methodKinds.TryGetValue(containing, out var kind) || (kind != MethodKind.SimResim && kind != MethodKind.SimTick))
                    continue;
                var chain = simChainByMethod.TryGetValue(containing, out var c) ? c : new[] { MethodChainLabel(containing) };
                var line = GetLine(tree, unary.SpanStart);
                member.Writes.Add(new WriteSite(tree.FilePath, line, chain, contextRadius));
            }

            foreach (var unary in root.DescendantNodes().OfType<PostfixUnaryExpressionSyntax>())
            {
                if (!(unary.IsKind(SyntaxKind.PostIncrementExpression) || unary.IsKind(SyntaxKind.PostDecrementExpression)))
                    continue;
                if (!force && (HasLintIgnore(unary.GetLeadingTrivia()) || HasLintIgnore(unary.GetTrailingTrivia())))
                    continue;
                if (!TryGetReferencedMemberSymbol(model, unary.Operand, out var memberSymbol))
                    continue;
                if (!members.TryGetValue(memberSymbol, out var member))
                    continue;
                if (!force && member.IsIgnored)
                    continue;
                var containing = GetContainingMethodSymbol(model, unary);
                if (containing is null)
                    continue;
                containing = NormalizeMethodSymbol(containing);
                if (!methodKinds.TryGetValue(containing, out var kind) || (kind != MethodKind.SimResim && kind != MethodKind.SimTick))
                    continue;
                var chain = simChainByMethod.TryGetValue(containing, out var c) ? c : new[] { MethodChainLabel(containing) };
                var line = GetLine(tree, unary.SpanStart);
                member.Writes.Add(new WriteSite(tree.FilePath, line, chain, contextRadius));
            }
        }
    }

    private static bool TryGetWrittenMember(
        SemanticModel model,
        INamedTypeSymbol classSymbol,
        ExpressionSyntax expr,
        out string memberName)
    {
        memberName = "";

        // Normalize parentheses.
        while (expr is ParenthesizedExpressionSyntax paren)
            expr = paren.Expression;

        var symbol = model.GetSymbolInfo(expr).Symbol;
        if (symbol is null)
            return false;

        if (symbol is IFieldSymbol fs)
        {
            if (fs.IsStatic)
                return false;
            if (!SymbolDeclaredInType(fs, classSymbol))
                return false;

            memberName = fs.Name;
            return true;
        }

        if (symbol is IPropertySymbol ps)
        {
            if (ps.IsStatic)
                return false;
            if (!SymbolDeclaredInType(ps, classSymbol))
                return false;

            memberName = ps.Name;
            return true;
        }

        return false;
    }

    private static bool TryGetWrittenMemberSymbol(
        SemanticModel model,
        INamedTypeSymbol classSymbol,
        ExpressionSyntax expr,
        out ISymbol memberSymbol)
    {
        memberSymbol = null!;

        while (expr is ParenthesizedExpressionSyntax paren)
            expr = paren.Expression;

        var symbol = model.GetSymbolInfo(expr).Symbol;
        if (symbol is null)
            return false;

        if (symbol is IFieldSymbol fs)
        {
            if (fs.IsStatic)
                return false;
            if (!SymbolDeclaredInType(fs, classSymbol))
                return false;
            memberSymbol = fs;
            return true;
        }

        if (symbol is IPropertySymbol ps)
        {
            if (ps.IsStatic)
                return false;
            if (!SymbolDeclaredInType(ps, classSymbol))
                return false;
            memberSymbol = ps;
            return true;
        }

        return false;
    }

    private static bool SymbolDeclaredInType(ISymbol symbol, INamedTypeSymbol type) =>
        SymbolEqualityComparer.Default.Equals(symbol.ContainingType, type);

    private static string? GetEntrypointLabel(MethodDeclarationSyntax m)
    {
        if (m.ExplicitInterfaceSpecifier is not null)
        {
            var iface = m.ExplicitInterfaceSpecifier.Name.ToString();
            // Exact label for explicit-interface entrypoints.
            return iface + "." + m.Identifier.ValueText;
        }

        var name = m.Identifier.ValueText;
        return name;
    }

    private static HashSet<string> BuildEntrypointSet(string entrypoints)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);

        // Defaults.
        foreach (var e in DefaultEntrypoints)
            set.Add(e);


        // User overrides/additions.
        foreach (var e in SplitPaths(entrypoints))
            set.Add(e);


        return set;
    }

    private static bool IsNetworkBehaviourType(INamedTypeSymbol type)
    {
        // Prefer symbol-based checks over syntax so partial declarations work.
        // We intentionally match by simple name to avoid binding issues when Netick assemblies
        // aren't fully resolved in this lightweight compilation.
        for (INamedTypeSymbol? t = type; t is not null; t = t.BaseType)
        {
            if (string.Equals(t.Name, "NetworkBehaviour", StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool HasNetworkedAttribute(SyntaxList<AttributeListSyntax> lists)
    {
        foreach (var list in lists)
        {
            foreach (var attr in list.Attributes)
            {
                var name = attr.Name.ToString();
                if (name.EndsWith("Networked", StringComparison.Ordinal) || name.EndsWith("NetworkedAttribute", StringComparison.Ordinal))
                    return true;
            }
        }
        return false;
    }

    private static bool HasLintIgnore(SyntaxTriviaList trivia)
    {
        foreach (var t in trivia)
        {
            if (t.IsKind(SyntaxKind.SingleLineCommentTrivia) || t.IsKind(SyntaxKind.MultiLineCommentTrivia))
            {
                var text = t.ToString();
                if (text.Contains("netick-lint:ignore", StringComparison.Ordinal))
                    return true;
            }
        }
        return false;
    }

    private static int GetLine(SyntaxTree tree, int spanStart)
    {
        var lineSpan = tree.GetLineSpan(new TextSpan(spanStart, 0));
        return lineSpan.StartLinePosition.Line + 1;
    }

    private static bool IsTypeNetworkable(string typeName, HashSet<string> allowed)
    {
        // Normalize common namespace qualifiers: UnityEngine.Vector3 -> Vector3.
        var shortName = typeName;
        var lastDot = shortName.LastIndexOf('.');
        if (lastDot >= 0)
            shortName = shortName[(lastDot + 1)..];

        // Handle nullable.
        if (shortName.EndsWith("?", StringComparison.Ordinal))
            shortName = shortName[..^1];

        // Handle arrays.
        if (shortName.EndsWith("[]", StringComparison.Ordinal))
            shortName = shortName[..^2];

        return allowed.Contains(shortName);
    }

    private static string GetTypeName(TypeSyntax typeSyntax) => typeSyntax.ToString();

    private static string Indent(string s, string pad)
    {
        var lines = s.Replace("\r\n", "\n").Split('\n');
        return string.Join("\n", lines.Select(l => pad + l));
    }

    private static string FormatContext(string text, int line, int radius)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n');
        var idx = Math.Clamp(line, 1, lines.Length);
        var start = Math.Max(1, idx - radius);
        var end = Math.Min(lines.Length, idx + radius);
        var width = end.ToString().Length;

        var outLines = new List<string>();
        for (var ln = start; ln <= end; ln++)
        {
            var prefix = ln == idx ? ">" : " ";
            outLines.Add($"{prefix} {ln.ToString().PadLeft(width)} | {lines[ln - 1]}");
        }
        return string.Join("\n", outLines);
    }

    private static IReadOnlyList<string> SplitPaths(string paths)
    {
        if (string.IsNullOrWhiteSpace(paths))
            return Array.Empty<string>();

        return paths
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToArray();
    }

    private static IEnumerable<string> EnumerateCsFiles(string rootPath, IReadOnlyList<string> relPaths)
    {
        if (relPaths.Count == 0)
        {
            foreach (var f in Directory.EnumerateFiles(rootPath, "*.cs", SearchOption.AllDirectories))
                yield return f;
            yield break;
        }

        foreach (var rel in relPaths)
        {
            var basePath = Path.GetFullPath(Path.Combine(rootPath, rel));
            if (!Directory.Exists(basePath) && !File.Exists(basePath))
                continue;

            if (File.Exists(basePath) && basePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                yield return basePath;
                continue;
            }

            if (Directory.Exists(basePath))
            {
                foreach (var f in Directory.EnumerateFiles(basePath, "*.cs", SearchOption.AllDirectories))
                    yield return f;
            }
        }
    }

    private static IReadOnlyList<MetadataReference> BuildPlatformReferences()
    {
        var refs = new List<MetadataReference>();
        var tpa = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;
        if (string.IsNullOrWhiteSpace(tpa))
            return refs;

        foreach (var path in tpa.Split(Path.PathSeparator))
        {
            // Keep it light: only core libs are needed for symbol binding of locals/fields.
            // (Unity/Netick assemblies are not required to avoid local-variable false positives.)
            var fileName = Path.GetFileName(path);
            if (fileName.StartsWith("System.", StringComparison.OrdinalIgnoreCase) ||
                fileName.Equals("System.Private.CoreLib.dll", StringComparison.OrdinalIgnoreCase) ||
                fileName.Equals("netstandard.dll", StringComparison.OrdinalIgnoreCase) ||
                fileName.Equals("mscorlib.dll", StringComparison.OrdinalIgnoreCase))
            {
                refs.Add(MetadataReference.CreateFromFile(path));
            }
        }

        return refs;
    }

    private static (Verdict Verdict, string Confidence, string Reason) ClassifyWithReason(MemberInfo m)
    {
        // Common safe pattern in Netick sample code: work that should not run during rollback resim is gated.
        // If a member is only read under `if (!IsResimulating)` it cannot poison rollback/resimulation state.
        if ((m.ReadInSimButNotResimulating || m.ReadExternalSimButNotResimulating)
            && !(m.ReadInResim || m.ReadExternalResim)
            && !(m.ReadInSimTick || m.ReadExternalTick)
            && !m.ReadInOther)
        {
            return (Verdict.IgnoreOk, "medium", "Read only when not resimulating (guarded by !IsResimulating)");
        }

        // Another safe pattern: per-tick temporary fields that are always written before use inside the same sim method.
        if (m.ReadInResimSafeTemp
            && !(m.ReadInResim || m.ReadExternalResim)
            && !(m.ReadInSimTick || m.ReadExternalTick)
            && !m.ReadInOther)
        {
            return (Verdict.IgnoreOk, "medium", "Per-tick temporary: written before use in the same sim method (local-variable candidate)");
        }

        // Netick rollback/resimulation repeats NetworkFixedUpdate on predicted objects.
        // Reads on that path are strongly rollback-critical.
        if (m.ReadInResim || m.ReadExternalResim)
            return (Verdict.MustNetworked, "high", "Read in resim code (rollback-critical)");

        // Reads only in non-resim tick code (e.g., NetworkUpdate) are not a strong rollback signal.
        if (m.ReadInSimTick || m.ReadExternalTick)
            return (Verdict.Review, "medium", "Read in non-resim tick code (likely not rollback-critical)");

        // If it's only read in render, and never used for simulation branching, it's usually safe to ignore.
        if (m.ReadInRender && !m.ReadInOther)
            return (Verdict.IgnoreOk, "medium", "Read only in render/editor-like code");

        if (m.ReadInOther)
            return (Verdict.Review, "low", "Read in non-sim methods (cannot prove rollback safety)");

        return (Verdict.Review, "low", "No reads found; write might still be dangerous (review)");
    }

    private static void ScanUsagesAcrossTrees(
        IReadOnlyList<SyntaxTree> trees,
        Func<SyntaxTree, SemanticModel> getModel,
        Dictionary<ISymbol, MemberInfo> members,
        Dictionary<IMethodSymbol, MethodKind> methodKinds,
        Dictionary<IMethodSymbol, string[]> simChainByMethod)
    {
        foreach (var tree in trees)
        {
            var model = getModel(tree);
            var root = tree.GetRoot();

            foreach (var node in root.DescendantNodes())
            {
                if (node is IdentifierNameSyntax id)
                {
                    // Avoid double-counting `this.Member` (MemberAccessExpression includes IdentifierName).
                    if (id.Parent is MemberAccessExpressionSyntax ma && ma.Name == id)
                        continue;
                    TrackSymbolUse(model, id, tree, members, methodKinds, simChainByMethod);
                }
                else if (node is MemberAccessExpressionSyntax access)
                {
                    TrackSymbolUse(model, access, tree, members, methodKinds, simChainByMethod);
                }
            }
        }
    }

    private static void TrackSymbolUse(
        SemanticModel model,
        ExpressionSyntax expr,
        SyntaxTree tree,
        Dictionary<ISymbol, MemberInfo> members,
        Dictionary<IMethodSymbol, MethodKind> methodKinds,
        Dictionary<IMethodSymbol, string[]> simChainByMethod)
    {
        var symbol = model.GetSymbolInfo(expr).Symbol;
        if (symbol is null)
            return;

        if (!members.TryGetValue(symbol, out var member))
            return;

        var isWrite = IsWriteContext(expr);
        var isRead = IsReadContext(expr);

        // Identify whether the use is inside the member's declaring type.
        var containingTypeDecl = expr.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault();
        INamedTypeSymbol? containingTypeSymbol = null;
        if (containingTypeDecl is not null)
            containingTypeSymbol = model.GetDeclaredSymbol(containingTypeDecl) as INamedTypeSymbol;

        // Determine containing method kind (best-effort).
        var methodDecl = expr.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
        IMethodSymbol? methodSymbol = null;
        if (methodDecl is not null)
            methodSymbol = model.GetDeclaredSymbol(methodDecl) as IMethodSymbol;

        if (methodSymbol is not null)
            methodSymbol = NormalizeMethodSymbol(methodSymbol);

        MethodKind kind;
        if (methodSymbol is null)
        {
            kind = MethodKind.Other;
        }
        else
        {
            if (!methodKinds.TryGetValue(methodSymbol, out var k))
                kind = IsRenderLikeMethod(methodSymbol) ? MethodKind.Render : MethodKind.Other;
            else
                kind = k == MethodKind.Unknown ? MethodKind.Other : k;
        }

        var isInternal = containingTypeSymbol is not null && SymbolEqualityComparer.Default.Equals(containingTypeSymbol, member.Symbol.ContainingType);

        var isUnderNotResimulatingGate = IsUnderNotResimulatingGate(expr);

        if (!isInternal)
        {
            if (isRead)
            {
                member.ReadExternal = true;
                member.FirstReadExternal ??= new Site(tree.FilePath, GetLine(tree, expr.SpanStart));

                switch (kind)
                {
                    case MethodKind.SimResim:
                        if (isUnderNotResimulatingGate)
                        {
                            member.ReadExternalSimButNotResimulating = true;
                            member.FirstReadExternalSimButNotResimulating ??= new Site(tree.FilePath, GetLine(tree, expr.SpanStart));
                        }
                        else
                        {
                            member.ReadExternalResim = true;
                            member.FirstReadExternalResim ??= new Site(tree.FilePath, GetLine(tree, expr.SpanStart));
                            if (methodSymbol is not null && simChainByMethod.TryGetValue(methodSymbol, out var exrChain))
                                member.FirstReadExternalResimStack ??= exrChain;
                        }
                        break;
                    case MethodKind.SimTick:
                        member.ReadExternalTick = true;
                        member.FirstReadExternalTick ??= new Site(tree.FilePath, GetLine(tree, expr.SpanStart));
                        if (methodSymbol is not null && simChainByMethod.TryGetValue(methodSymbol, out var extChain))
                            member.FirstReadExternalTickStack ??= extChain;
                        break;
                    case MethodKind.Render:
                        member.ReadExternalRender = true;
                        member.FirstReadExternalRender ??= new Site(tree.FilePath, GetLine(tree, expr.SpanStart));
                        // Render paths are not derived from sim roots; still include the containing method name for context.
                        if (methodSymbol is not null)
                            member.FirstReadExternalRenderStack ??= new[] { MethodChainLabel(methodSymbol) };
                        break;
                    default:
                        member.ReadExternalOther = true;
                        member.FirstReadExternalOther ??= new Site(tree.FilePath, GetLine(tree, expr.SpanStart));
                        break;
                }
            }
            if (isWrite)
            {
                member.WrittenExternal = true;
                member.FirstWriteExternal ??= new Site(tree.FilePath, GetLine(tree, expr.SpanStart));
                member.FirstWriteExternalKind ??= kind switch
                {
                    MethodKind.SimResim => "external_resim",
                    MethodKind.SimTick => "external_tick",
                    _ => "external_other",
                };
            }
        }

        if (methodSymbol is null)
        {
            if (isRead)
                member.ReadInOther = true;
            return;
        }

        if (isRead)
        {
            switch (kind)
            {
                case MethodKind.SimResim:
                    if (isUnderNotResimulatingGate)
                    {
                        member.ReadInSimButNotResimulating = true;
                        member.FirstReadSimButNotResimulating ??= new Site(tree.FilePath, GetLine(tree, expr.SpanStart));
                    }
                    else if (!member.IsNetworked && HasPriorWriteInSameMethod(model, member.Symbol, expr))
                    {
                        member.ReadInResimSafeTemp = true;
                        member.FirstReadResimSafeTemp ??= new Site(tree.FilePath, GetLine(tree, expr.SpanStart));
                        if (simChainByMethod.TryGetValue(methodSymbol, out var safeChain))
                            member.FirstReadResimSafeTempStack ??= safeChain;
                    }
                    else
                    {
                        member.ReadInResim = true;
                        member.FirstReadResim ??= new Site(tree.FilePath, GetLine(tree, expr.SpanStart));
                        if (simChainByMethod.TryGetValue(methodSymbol, out var rChain))
                            member.FirstReadResimStack ??= rChain;
                        UpdateRelevancyHint(member, expr);
                    }
                    break;
                case MethodKind.SimTick:
                    member.ReadInSimTick = true;
                    member.FirstReadSimTick ??= new Site(tree.FilePath, GetLine(tree, expr.SpanStart));
                    if (simChainByMethod.TryGetValue(methodSymbol, out var tChain))
                        member.FirstReadSimTickStack ??= tChain;
                    UpdateRelevancyHint(member, expr);
                    break;
                case MethodKind.Render:
                    member.ReadInRender = true;
                    member.FirstReadRender ??= new Site(tree.FilePath, GetLine(tree, expr.SpanStart));
                    break;
                default:
                    member.ReadInOther = true;
                    member.FirstReadOther ??= new Site(tree.FilePath, GetLine(tree, expr.SpanStart));
                    break;
            }
        }
    }

    private static bool IsUnderNotResimulatingGate(SyntaxNode node)
    {
        // Best-effort heuristic:
        // - `if (!IsResimulating) { ... }`  => inside then-branch
        // - `if (IsResimulating) { ... } else { ... }` => inside else-branch
        // Does not attempt to model early returns (e.g. `if (IsResimulating) return;`).
        foreach (var ifStmt in node.Ancestors().OfType<IfStatementSyntax>())
        {
            if (!TryFindResimGate(ifStmt.Condition, out var gateNotResimulating))
                continue;

            var pos = node.SpanStart;
            var inThen = ifStmt.Statement.Span.Contains(pos);
            var inElse = ifStmt.Else?.Statement.Span.Contains(pos) == true;

            if (inThen && gateNotResimulating)
                return true;
            if (inElse && !gateNotResimulating)
                return true;
        }

        return false;
    }

    private static bool TryFindResimGate(ExpressionSyntax condition, out bool gateNotResimulating)
    {
        // gateNotResimulating:
        //   true  => condition requires !IsResimulating
        //   false => condition requires IsResimulating
        gateNotResimulating = false;

        condition = Unwrap(condition);

        if (condition is PrefixUnaryExpressionSyntax pre
            && pre.IsKind(SyntaxKind.LogicalNotExpression))
        {
            if (TryFindResimGate(pre.Operand, out var innerGateNotResim))
            {
                gateNotResimulating = !innerGateNotResim;
                return true;
            }

            // Direct `!IsResimulating` case.
            if (IsIsResimulatingExpr(Unwrap(pre.Operand)))
            {
                gateNotResimulating = true;
                return true;
            }
        }

        if (IsIsResimulatingExpr(condition))
        {
            gateNotResimulating = false;
            return true;
        }

        // Allow `cond && !IsResimulating` as a gate (but not `||`).
        if (condition is BinaryExpressionSyntax bin && bin.IsKind(SyntaxKind.LogicalAndExpression))
        {
            if (TryFindResimGate(bin.Left, out gateNotResimulating))
                return true;
            if (TryFindResimGate(bin.Right, out gateNotResimulating))
                return true;
        }

        return false;

        static ExpressionSyntax Unwrap(ExpressionSyntax e)
        {
            while (e is ParenthesizedExpressionSyntax p)
                e = p.Expression;
            return e;
        }

        static bool IsIsResimulatingExpr(ExpressionSyntax e)
        {
            return e switch
            {
                IdentifierNameSyntax id => id.Identifier.ValueText.Equals("IsResimulating", StringComparison.Ordinal),
                MemberAccessExpressionSyntax ma => ma.Name.Identifier.ValueText.Equals("IsResimulating", StringComparison.Ordinal),
                _ => false,
            };
        }
    }

    private static bool HasPriorWriteInSameMethod(SemanticModel model, ISymbol memberSymbol, ExpressionSyntax readExpr)
    {
        var method = readExpr.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault();
        if (method is null)
            return false;

        // Scan earlier nodes in the same method for a write to the same member.
        // This is intentionally a lightweight heuristic, not full definite-assignment analysis.
        foreach (var node in method.DescendantNodes().OfType<ExpressionSyntax>())
        {
            if (node.SpanStart >= readExpr.SpanStart)
                break;

            if (node is not IdentifierNameSyntax && node is not MemberAccessExpressionSyntax)
                continue;

            if (!IsWriteContext(node))
                continue;

            var sym = model.GetSymbolInfo(node).Symbol;
            if (sym is null)
                continue;

            if (SymbolEqualityComparer.Default.Equals(sym, memberSymbol))
                return true;
        }

        return false;
    }

    private static void UpdateRelevancyHint(MemberInfo member, SyntaxNode expr)
    {
        // Extremely conservative heuristic: only emit a hint when clearly guarded.
        // This is meant as a suggestion, not a proof.
        foreach (var ifStmt in expr.Ancestors().OfType<IfStatementSyntax>())
        {
            var condText = ifStmt.Condition.ToString();
            if (condText.Contains("IsInputSource", StringComparison.Ordinal))
                member.RelevancyHint = MergeHint(member.RelevancyHint, RelevancyHint.InputSource);
            else if (condText.Contains("IsOwner", StringComparison.Ordinal))
                member.RelevancyHint = MergeHint(member.RelevancyHint, RelevancyHint.OwnerOnly);
            else if (condText.Contains("IsServer", StringComparison.Ordinal))
                member.RelevancyHint = MergeHint(member.RelevancyHint, RelevancyHint.ServerOnly);
        }
    }

    private static RelevancyHint MergeHint(RelevancyHint existing, RelevancyHint next)
    {
        if (existing == RelevancyHint.Unknown)
            return next;
        if (existing == next)
            return existing;
        // Conflicting signals -> unknown.
        return RelevancyHint.Unknown;
    }

    private static string? FormatRelevancyHint(RelevancyHint hint) => hint switch
    {
        RelevancyHint.OwnerOnly => "OwnerOnly candidate (guarded by IsOwner)",
        RelevancyHint.InputSource => "InputSource candidate (guarded by IsInputSource)",
        RelevancyHint.ServerOnly => "ServerOnly candidate (guarded by IsServer)",
        _ => null,
    };

    private static void PrintReadSites(
        MemberInfo m,
        ConcurrentDictionary<string, string> fileTextCache,
        bool explain,
        int contextRadius,
        bool useColor)
    {
        var parts = new List<string>();
        if (m.FirstReadResim is { } rs)
            parts.Add($"resim@{ShortPath(rs.FilePath)}:L{rs.Line}");
        if (m.FirstReadSimTick is { } rt)
            parts.Add($"tick@{ShortPath(rt.FilePath)}:L{rt.Line}");
        if (m.FirstReadExternalResim is { } exr)
            parts.Add($"external_resim@{ShortPath(exr.FilePath)}:L{exr.Line}");
        else if (m.FirstReadExternalTick is { } ext)
            parts.Add($"external_tick@{ShortPath(ext.FilePath)}:L{ext.Line}");
        else if (m.FirstReadExternalRender is { } exrender)
            parts.Add($"external_render@{ShortPath(exrender.FilePath)}:L{exrender.Line}");
        else if (m.FirstReadExternalOther is { } exo)
            parts.Add($"external_other@{ShortPath(exo.FilePath)}:L{exo.Line}");
        if (m.FirstReadRender is { } rr)
            parts.Add($"render@{ShortPath(rr.FilePath)}:L{rr.Line}");
        if (m.FirstReadOther is { } ro)
            parts.Add($"other@{ShortPath(ro.FilePath)}:L{ro.Line}");

        if (parts.Count == 0)
        {
            Console.WriteLine($"  reads: {Colorize("(none found)", AnsiColor.Yellow, useColor)}");
            Console.WriteLine();
            return;
        }

        Console.WriteLine($"  reads: {string.Join(" | ", parts)}");

        if (explain)
        {
            PrintReadContext("resim", m.FirstReadResim, m.FirstReadResimStack);
            PrintReadContext("tick", m.FirstReadSimTick, m.FirstReadSimTickStack);
            PrintReadContext("external_resim", m.FirstReadExternalResim, m.FirstReadExternalResimStack);
            PrintReadContext("external_tick", m.FirstReadExternalTick, m.FirstReadExternalTickStack);
            PrintReadContext("external_render", m.FirstReadExternalRender, m.FirstReadExternalRenderStack);
            PrintReadContext("external_other", m.FirstReadExternalOther);
            PrintReadContext("render", m.FirstReadRender);
            PrintReadContext("other", m.FirstReadOther);
            if (m.HasOnChangedCallback && m.OnChangedSites.Count > 0)
            {
                var first = m.OnChangedSites.OrderBy(s => s.FilePath, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.Line).First();
                Console.WriteLine($"    {Colorize("onchanged", AnsiColor.BrightCyan, useColor)} @ {ShortPath(first.FilePath)}:L{first.Line}");
            }
        }

        Console.WriteLine();

        void PrintReadContext(string label, Site? site, string[]? stack = null)
        {
            if (site is null)
                return;
            if (!fileTextCache.TryGetValue(site.FilePath, out var text))
                return;

            var ctx = FormatContext(text, site.Line, contextRadius);
            Console.WriteLine($"    {Colorize(label, AnsiColor.BrightCyan, useColor)} @ {ShortPath(site.FilePath)}:L{site.Line}");
            if (stack is not null && stack.Length > 0)
                Console.WriteLine($"      stack: {string.Join(" -> ", stack)}");
            Console.WriteLine(Indent(ctx, 6));
        }
    }

    private static void PrintWriteSites(
        MemberInfo m,
        ConcurrentDictionary<string, string> fileTextCache,
        bool explain,
        bool useColor,
        int maxWritesToShow = 3)
    {
        var orderedWrites = m.Writes
            .OrderBy(w => w.FilePath, StringComparer.OrdinalIgnoreCase)
            .ThenBy(w => w.Line)
            .ToList();

        if (orderedWrites.Count == 0 && m.FirstWriteExternal is null)
        {
            Console.WriteLine($"  writes: {Colorize("(none found)", AnsiColor.Yellow, useColor)}");
            Console.WriteLine();
            return;
        }

        var parts = new List<string>();
        if (orderedWrites.Count > 0)
        {
            var first = orderedWrites[0];
            parts.Add($"internal={orderedWrites.Count} (first {ShortPath(first.FilePath)}:L{first.Line})");
        }

        if (m.FirstWriteExternal is { } ex)
        {
            var label = m.FirstWriteExternalKind ?? "external";
            parts.Add($"{label}@{ShortPath(ex.FilePath)}:L{ex.Line}");
        }

        Console.WriteLine($"  writes: {string.Join(" | ", parts)}");

        if (explain && orderedWrites.Count > 0)
        {
            var count = Math.Min(maxWritesToShow, orderedWrites.Count);
            for (var i = 0; i < count; i++)
            {
                var w = orderedWrites[i];
                Console.WriteLine($"    internal_write @ {ShortPath(w.FilePath)}:L{w.Line}");
                if (w.CallChain.Length > 0)
                    Console.WriteLine($"      stack: {string.Join(" -> ", w.CallChain)}");
                if (fileTextCache.TryGetValue(w.FilePath, out var text))
                    Console.WriteLine(Indent(FormatContext(text, w.Line, w.ContextRadius), 6));
            }
        }

        Console.WriteLine();
    }

    private static void CollectOnChangedCallbacks(ClassGroup group, Func<SyntaxTree, SemanticModel> getModel)
    {
        foreach (var part in group.Parts)
        {
            var model = getModel(part.Tree);
            foreach (var m in part.Decl.Members.OfType<MethodDeclarationSyntax>())
            {
                foreach (var list in m.AttributeLists)
                {
                    foreach (var attr in list.Attributes)
                    {
                        var attrName = attr.Name.ToString();
                        if (!attrName.EndsWith("OnChanged", StringComparison.Ordinal) && !attrName.EndsWith("OnChangedAttribute", StringComparison.Ordinal))
                            continue;

                        var argExpr = attr.ArgumentList?.Arguments.FirstOrDefault()?.Expression;
                        if (argExpr is null)
                            continue;

                        var target = TryExtractOnChangedTargetName(model, argExpr);
                        if (string.IsNullOrWhiteSpace(target))
                            continue;

                        foreach (var kv in group.MembersBySymbol)
                        {
                            if (!kv.Value.Key.MemberName.Equals(target, StringComparison.Ordinal))
                                continue;
                            kv.Value.HasOnChangedCallback = true;
                            kv.Value.OnChangedSites.Add(new Site(part.Tree.FilePath, GetLine(part.Tree, attr.SpanStart)));
                        }
                    }
                }
            }
        }
    }

    private static string? TryExtractOnChangedTargetName(SemanticModel model, ExpressionSyntax expr)
    {
        // [OnChanged(nameof(Foo))]
        if (expr is InvocationExpressionSyntax inv && inv.Expression is IdentifierNameSyntax id && id.Identifier.ValueText == "nameof")
        {
            var arg = inv.ArgumentList.Arguments.FirstOrDefault()?.Expression;
            if (arg is IdentifierNameSyntax ident)
                return ident.Identifier.ValueText;
            if (arg is MemberAccessExpressionSyntax ma)
                return ma.Name.Identifier.ValueText;
        }

        // [OnChanged("Foo")]
        var cv = model.GetConstantValue(expr);
        if (cv.HasValue && cv.Value is string s && !string.IsNullOrWhiteSpace(s))
            return s;

        return null;
    }

    private static string BuildMarkdownReport(
        List<ReportItem> items,
        ConcurrentDictionary<string, string> fileTextCache,
        bool explain,
        int contextRadius,
        bool dumpNetworked,
        IEnumerable<MemberInfo> allMembers)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# netick_networked_lint_roslyn report");
        sb.AppendLine();
        sb.AppendLine($"generated: {DateTime.UtcNow:O} (UTC)");
        sb.AppendLine();

        if (items.Count == 0 && !dumpNetworked)
        {
            sb.AppendLine("No issues found.");
            return sb.ToString();
        }

        if (dumpNetworked)
        {
            AppendNetworkedDump(sb, allMembers);
            sb.AppendLine();
        }

        if (items.Count > 0)
        {
            sb.AppendLine("## Findings");
            sb.AppendLine();
        }

        foreach (var classGroup in items
                     .GroupBy(i => i.Member.DeclClassName)
                     .OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            sb.AppendLine($"## {classGroup.Key}");
            sb.AppendLine();

            foreach (var item in classGroup.OrderBy(i => i.Member.Key.MemberName, StringComparer.Ordinal))
            {
                var m = item.Member;
                sb.AppendLine($"### {m.Key.MemberName}");
                sb.AppendLine();
                sb.AppendLine($"- file: `{m.DeclFilePath.Replace('\\', '/')}`");
                sb.AppendLine($"- type: `{m.TypeName}`");
                sb.AppendLine($"- issue: `{item.Kind}`");
                sb.AppendLine($"- verdict: `{FormatVerdict(item.Verdict)}` (confidence: `{item.Confidence}`)");
                sb.AppendLine($"- reason: {item.Reason}");
                sb.AppendLine();

                // Reads
                sb.AppendLine("#### Reads");
                sb.AppendLine();
                WriteSite("resim", m.FirstReadResim, m.FirstReadResimStack);
                WriteSite("tick", m.FirstReadSimTick, m.FirstReadSimTickStack);
                WriteSite("external_resim", m.FirstReadExternalResim, m.FirstReadExternalResimStack);
                WriteSite("external_tick", m.FirstReadExternalTick, m.FirstReadExternalTickStack);
                WriteSite("external_render", m.FirstReadExternalRender, m.FirstReadExternalRenderStack);
                WriteSite("external_other", m.FirstReadExternalOther, null);
                WriteSite("render", m.FirstReadRender, null);
                WriteSite("other", m.FirstReadOther, null);

                if (m.HasOnChangedCallback && m.OnChangedSites.Count > 0)
                {
                    var oc = m.OnChangedSites.OrderBy(s => s.FilePath, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.Line).First();
                    sb.AppendLine($"- onchanged: `{ShortPath(oc.FilePath)}:L{oc.Line}`");
                }

                sb.AppendLine();

                // Writes
                sb.AppendLine("#### Writes");
                sb.AppendLine();
                var orderedWrites = m.Writes
                    .OrderBy(w => w.FilePath, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(w => w.Line)
                    .ToList();

                if (orderedWrites.Count == 0)
                {
                    sb.AppendLine("(none)");
                    sb.AppendLine();
                }
                else
                {
                    for (var i = 0; i < orderedWrites.Count; i++)
                    {
                        var w = orderedWrites[i];
                        sb.AppendLine($"- write {i + 1}: `{ShortPath(w.FilePath)}:L{w.Line}`");
                        if (explain)
                        {
                            sb.AppendLine($"  - stack: `{string.Join(" -> ", w.CallChain)}`");
                            if (fileTextCache.TryGetValue(w.FilePath, out var text))
                            {
                                sb.AppendLine();
                                sb.AppendLine("```text");
                                sb.AppendLine(FormatContext(text, w.Line, w.ContextRadius));
                                sb.AppendLine("```");
                            }
                        }
                    }
                    sb.AppendLine();
                }
            }
        }

        return sb.ToString();

        void AppendNetworkedDump(StringBuilder target, IEnumerable<MemberInfo> membersAll)
        {
            var networked = membersAll
                .Where(m => m.IsNetworked)
                .OrderBy(m => m.Key.ClassId, StringComparer.Ordinal)
                .ThenBy(m => m.Key.MemberName, StringComparer.Ordinal)
                .ToList();

            target.AppendLine("## Dump: All [Networked] Members");
            target.AppendLine();
            target.AppendLine("This section is an inventory (not warnings). It includes all [Networked] members found in scanned NetworkBehaviour classes.");
            target.AppendLine();

            if (networked.Count == 0)
            {
                target.AppendLine("(none found)");
                return;
            }

            foreach (var grp in networked.GroupBy(m => m.Key.ClassId))
            {
                var first = grp.First();
                target.AppendLine($"### {first.DeclClassName}");
                target.AppendLine();

                foreach (var m in grp)
                {
                    target.AppendLine($"- **{m.Key.MemberName}** : `{m.TypeName}`");
                    target.AppendLine($"  - decl: `{m.DeclFilePath.Replace('\\', '/')}`");

                    var readParts = new List<string>();
                    if (m.FirstReadResim is { } rs)
                        readParts.Add($"resim `{ShortPath(rs.FilePath)}:L{rs.Line}`");
                    if (m.FirstReadSimTick is { } rt)
                        readParts.Add($"tick `{ShortPath(rt.FilePath)}:L{rt.Line}`");
                    if (m.FirstReadExternalResim is { } exr)
                        readParts.Add($"external_resim `{ShortPath(exr.FilePath)}:L{exr.Line}`");
                    else if (m.FirstReadExternalTick is { } ext)
                        readParts.Add($"external_tick `{ShortPath(ext.FilePath)}:L{ext.Line}`");
                    else if (m.FirstReadExternalRender is { } exrender)
                        readParts.Add($"external_render `{ShortPath(exrender.FilePath)}:L{exrender.Line}`");
                    else if (m.FirstReadExternalOther is { } exo)
                        readParts.Add($"external_other `{ShortPath(exo.FilePath)}:L{exo.Line}`");
                    if (m.FirstReadRender is { } rr)
                        readParts.Add($"render `{ShortPath(rr.FilePath)}:L{rr.Line}`");
                    if (m.FirstReadOther is { } ro)
                        readParts.Add($"other `{ShortPath(ro.FilePath)}:L{ro.Line}`");

                    target.AppendLine(readParts.Count == 0 ? "  - reads: (none found)" : $"  - reads: {string.Join(", ", readParts)}");

                    if (m.Writes.Count > 0)
                    {
                        var w = m.Writes.OrderBy(w => w.FilePath, StringComparer.OrdinalIgnoreCase).ThenBy(w => w.Line).First();
                        target.AppendLine($"  - writes: internal={m.Writes.Count} (first `{ShortPath(w.FilePath)}:L{w.Line}`)");
                        if (m.Writes.Count > 0 && w.CallChain.Length > 0)
                            target.AppendLine($"    - stack: `{string.Join(" -> ", w.CallChain)}`");
                    }
                    else
                    {
                        target.AppendLine("  - writes: internal=0");
                    }

                    if (m.FirstWriteExternal is { } ew)
                    {
                        var label = m.FirstWriteExternalKind ?? "external";
                        target.AppendLine($"  - writes: {label} `{ShortPath(ew.FilePath)}:L{ew.Line}`");
                    }

                    if (m.HasOnChangedCallback && m.OnChangedSites.Count > 0)
                    {
                        var oc = m.OnChangedSites.OrderBy(s => s.FilePath, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.Line).First();
                        target.AppendLine($"  - onchanged: `{ShortPath(oc.FilePath)}:L{oc.Line}`");
                    }
                }

                target.AppendLine();
            }
        }

        void WriteSite(string label, Site? site, string[]? stack)
        {
            if (site is null)
                return;
            sb.AppendLine($"- {label}: `{ShortPath(site.FilePath)}:L{site.Line}`");
            if (stack is not null && stack.Length > 0)
                sb.AppendLine($"  - stack: `{string.Join(" -> ", stack)}`");
            if (!explain)
                return;
            if (fileTextCache.TryGetValue(site.FilePath, out var text))
            {
                sb.AppendLine();
                sb.AppendLine("```text");
                sb.AppendLine(FormatContext(text, site.Line, contextRadius));
                sb.AppendLine("```");
            }
        }
    }

    private static string Indent(string s, int spaces)
    {
        var pad = new string(' ', spaces);
        return string.Join("\n", s.Split('\n').Select(l => pad + l));
    }

    private static string ShortPath(string p)
    {
        p = p.Replace('\\', '/');
        var idx = p.LastIndexOf("Assets/", StringComparison.OrdinalIgnoreCase);
        if (idx >= 0)
            return p[idx..];
        return p;
    }

    private static bool IsWriteContext(SyntaxNode node)
    {
        // member = ...
        if (node.Parent is AssignmentExpressionSyntax assign && assign.Left == node)
            return true;

        // ++member / member++
        if (node.Parent is PrefixUnaryExpressionSyntax pre &&
            (pre.IsKind(SyntaxKind.PreIncrementExpression) || pre.IsKind(SyntaxKind.PreDecrementExpression)))
            return true;
        if (node.Parent is PostfixUnaryExpressionSyntax post &&
            (post.IsKind(SyntaxKind.PostIncrementExpression) || post.IsKind(SyntaxKind.PostDecrementExpression)))
            return true;

        // ref/out
        if (node.Parent is ArgumentSyntax arg && (arg.RefOrOutKeyword.IsKind(SyntaxKind.OutKeyword) || arg.RefOrOutKeyword.IsKind(SyntaxKind.RefKeyword)))
            return true;

        return false;
    }

    private static bool IsReadContext(SyntaxNode node)
    {
        // ++member reads and writes.
        if (node.Parent is PrefixUnaryExpressionSyntax pre &&
            (pre.IsKind(SyntaxKind.PreIncrementExpression) || pre.IsKind(SyntaxKind.PreDecrementExpression)))
            return true;
        if (node.Parent is PostfixUnaryExpressionSyntax post &&
            (post.IsKind(SyntaxKind.PostIncrementExpression) || post.IsKind(SyntaxKind.PostDecrementExpression)))
            return true;

        // member on left of assignment is not a read.
        if (node.Parent is AssignmentExpressionSyntax assign && assign.Left == node)
            return false;

        // out argument isn't a read.
        if (node.Parent is ArgumentSyntax arg && arg.RefOrOutKeyword.IsKind(SyntaxKind.OutKeyword))
            return false;

        return true;
    }

    private static bool IsRenderLikeMethod(IMethodSymbol ms)
    {
        var name = ms.Name;
        return name is "NetworkRender" or "Render" or "OnDrawGizmos" or "OnDrawGizmosSelected";
    }

    private enum AnsiColor
    {
        Reset,
        Green,
        Yellow,
        Cyan,
        BrightCyan,
        BrightYellow,
        BrightRed,
    }

    private static string Colorize(string s, AnsiColor color, bool useColor)
    {
        if (!useColor || color == AnsiColor.Reset)
            return s;
        var code = color switch
        {
            AnsiColor.Green => "32",
            AnsiColor.Yellow => "33",
            AnsiColor.Cyan => "36",
            AnsiColor.BrightCyan => "96",
            AnsiColor.BrightYellow => "93",
            AnsiColor.BrightRed => "91",
            _ => "0",
        };
        return $"\u001b[{code}m{s}\u001b[0m";
    }

    private static string NormalizeColorMode(string mode)
    {
        mode = (mode ?? "auto").Trim().ToLowerInvariant();
        return mode switch
        {
            "auto" => "auto",
            "always" => "always",
            "never" => "never",
            _ => "auto",
        };
    }

    private static bool ShouldUseColor(string mode)
    {
        if (mode == "never")
            return false;
        if (mode == "always")
            return true;
        // auto
        return !Console.IsOutputRedirected;
    }

    private static string FormatVerdict(Verdict v) => v switch
    {
        Verdict.MustNetworked => "MUST_NETWORKED",
        Verdict.IgnoreOk => "IGNORE_OK",
        Verdict.Review => "REVIEW",
        Verdict.KeepNetworked => "KEEP_NETWORKED",
        Verdict.MaybeUnneeded => "MAYBE_UNNEEDED",
        _ => "REVIEW",
    };
}
