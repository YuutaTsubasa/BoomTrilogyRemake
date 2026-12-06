using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Boom.Remake.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DefaultParameterAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor DEFAULT_VALUE = new("YTS0024", "Pass every argument explicitly",
        "Remove the default value of '{0}' and pass it at every call site, or name the shared value with a factory or overload",
        "Style", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [DEFAULT_VALUE];

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterSyntaxNodeAction(_Check, SyntaxKind.Parameter);
    }

    private static void _Check(SyntaxNodeAnalysisContext context)
    {
        var parameter = (ParameterSyntax)context.Node;
        if (parameter.Default is { } value)
            context.ReportDiagnostic(Diagnostic.Create(DEFAULT_VALUE, value.GetLocation(), parameter.Identifier.ValueText));
    }
}
