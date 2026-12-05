using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Boom.Remake.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ExpressionComplexityAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor TOO_COMPLEX = new("YTS0021", "Keep expressions within four conditional operators",
        "Name parts of this expression: it uses {0} conditional operators, at most {1} are allowed", "Style", DiagnosticSeverity.Error,
        isEnabledByDefault: true);
    private const int MAX_OPERATORS = 4, NONE = 0, ONE = 1;
    private const string EQUALS = nameof(object.Equals);
    private static readonly ImmutableHashSet<SyntaxKind> COUNTED = [SyntaxKind.ConditionalExpression, SyntaxKind.LogicalAndExpression,
        SyntaxKind.LogicalOrExpression, SyntaxKind.CoalesceAssignmentExpression, SyntaxKind.AndPattern, SyntaxKind.OrPattern];
    private static readonly ImmutableHashSet<SyntaxKind> TRANSPARENT = [SyntaxKind.CoalesceExpression, SyntaxKind.BitwiseOrExpression,
        SyntaxKind.ExclusiveOrExpression, SyntaxKind.BitwiseAndExpression, SyntaxKind.EqualsExpression, SyntaxKind.NotEqualsExpression,
        SyntaxKind.LessThanExpression, SyntaxKind.LessThanOrEqualExpression, SyntaxKind.GreaterThanExpression,
        SyntaxKind.GreaterThanOrEqualExpression, SyntaxKind.LeftShiftExpression, SyntaxKind.RightShiftExpression,
        SyntaxKind.UnsignedRightShiftExpression, SyntaxKind.AddExpression, SyntaxKind.SubtractExpression, SyntaxKind.MultiplyExpression,
        SyntaxKind.DivideExpression, SyntaxKind.ModuloExpression, SyntaxKind.ParenthesizedExpression, SyntaxKind.LogicalNotExpression,
        SyntaxKind.ParenthesizedPattern, SyntaxKind.NotPattern];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [TOO_COMPLEX];

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterSyntaxNodeAction(_Check, [.. COUNTED, .. TRANSPARENT]);
    }

    private static void _Check(SyntaxNodeAnalysisContext context)
    {
        if (context.Node.Parent is { } parent && _Joins(parent))
            return;

        var count = _Count(context.Node);
        if (count > MAX_OPERATORS && !_InEquals(context))
            context.ReportDiagnostic(Diagnostic.Create(TOO_COMPLEX, context.Node.GetLocation(), count, MAX_OPERATORS));
    }

    private static bool _Joins(SyntaxNode node) => COUNTED.Contains(node.Kind()) || TRANSPARENT.Contains(node.Kind());

    private static int _Count(SyntaxNode node) => (COUNTED.Contains(node.Kind()) ? ONE : NONE) + _Children(node).Sum(_Count);

    private static IEnumerable<SyntaxNode> _Children(SyntaxNode node) => !_Joins(node) ? [] : node switch
    {
        ConditionalExpressionSyntax conditional => [conditional.Condition, conditional.WhenTrue, conditional.WhenFalse],
        BinaryExpressionSyntax binary => [binary.Left, binary.Right],
        BinaryPatternSyntax pattern => [pattern.Left, pattern.Right],
        AssignmentExpressionSyntax assignment => [assignment.Left, assignment.Right],
        ParenthesizedExpressionSyntax parenthesized => [parenthesized.Expression],
        PrefixUnaryExpressionSyntax unary => [unary.Operand],
        ParenthesizedPatternSyntax parenthesized => [parenthesized.Pattern],
        UnaryPatternSyntax negated => [negated.Pattern],
        _ => []
    };

    private static bool _InEquals(SyntaxNodeAnalysisContext context)
    {
        if (context.ContainingSymbol is not IMethodSymbol { Parameters.Length: ONE } method || !_NamedEquals(method))
            return false;

        var parameter = method.Parameters[NONE].Type;
        return parameter.SpecialType == SpecialType.System_Object || SymbolEqualityComparer.Default.Equals(parameter, method.ContainingType);
    }

    private static bool _NamedEquals(IMethodSymbol method) =>
        method.Name == EQUALS || method.ExplicitInterfaceImplementations.Any(implemented => implemented.Name == EQUALS);
}
