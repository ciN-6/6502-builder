using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace RetroComputer.Analyzers;

/// <summary>
/// Keeps parts and the engine deterministic (ADR-0006): reports the use of a banned symbol
/// (unseeded randomness, wall-clock time, files, network, threads) and mutable static state.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DeterminismAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The id of the diagnostic for a banned symbol.</summary>
    public const string BannedSymbolId = "RCD0001";

    /// <summary>The id of the diagnostic for mutable static state.</summary>
    public const string MutableStaticStateId = "RCD0002";

    /// <summary>The diagnostic property holding the list entry a banned symbol matched.</summary>
    public const string EntryProperty = "Entry";

    private const string Category = "Determinism";

    private static readonly DiagnosticDescriptor BannedSymbol = new(
        BannedSymbolId,
        "Nondeterministic API",
        "'{0}' is banned in parts and the engine: {1}",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Parts and the engine take time and randomness from the contract, and touch no files, network or threads, so that the same build and the same Seed give the same run.");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [BannedSymbol];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            var index = BanIndex.Build(start.Compilation);

            start.RegisterOperationAction(
                operation => ReportBanned(operation.ReportDiagnostic, operation.Operation.Syntax.GetLocation(), index.CheckOperation(operation.Operation)),
                BanIndex.CheckedOperations);

            // Base lists are the one use the operation tree does not hold; attributes are object
            // creations inside it.
            start.RegisterSyntaxNodeAction(
                node => ReportBanned(node.ReportDiagnostic, node.Node.GetLocation(), index.CheckType(node.SemanticModel.GetTypeInfo(((BaseTypeSyntax)node.Node).Type, node.CancellationToken).Type)),
                SyntaxKind.SimpleBaseType,
                SyntaxKind.PrimaryConstructorBaseType);
        });
    }

    private static void ReportBanned(Action<Diagnostic> report, Location location, SymbolListEntry? entry)
    {
        if (entry is null)
            return;

        var properties = ImmutableDictionary<string, string?>.Empty.Add(EntryProperty, entry.DocumentationId);
        report(Diagnostic.Create(BannedSymbol, location, properties, entry.Name, entry.Reason));
    }
}
