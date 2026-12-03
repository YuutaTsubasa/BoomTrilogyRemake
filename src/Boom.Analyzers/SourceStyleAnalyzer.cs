using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace FreeRiders.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SourceStyleAnalyzer : DiagnosticAnalyzer
{
    private const string CATEGORY = "Style";

    private static readonly DiagnosticDescriptor MAGIC_NUMBER = new(
        "FRR001", "Magic number", "Put '{0}' in a named constant",
        CATEGORY, DiagnosticSeverity.Error, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor COMMENT = new(
        "FRR002", "Comment in source", "Remove the comment and express its intent in code",
        CATEGORY, DiagnosticSeverity.Error, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor MAGIC_STRING = new(
        "FRR003", "Unnamed UTF-8 literal", "Give UTF-8 literal '{0}' a named static readonly field",
        CATEGORY, DiagnosticSeverity.Error, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor CONSTANT_NAME = new(
        "FRR004", "Constant field name", "Name field '{0}' using UPPER_SNAKE_CASE",
        CATEGORY, DiagnosticSeverity.Error, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor NESTED_TYPE_ORDER = new(
        "FRR005", "Nested type order", "Move nested type '{0}' above constant and static readonly fields",
        CATEGORY, DiagnosticSeverity.Error, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor PRIVATE_METHOD_NAME = new(
        "FRR006", "Private method name", "Name private method '{0}' using _PascalCase",
        CATEGORY, DiagnosticSeverity.Error, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor PRIVATE_FIELD_NAME = new(
        "FRR007", "Private field name", "Name private field '{0}' using _camelCase",
        CATEGORY, DiagnosticSeverity.Error, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor FOR_LOOP = new(
        "FRR008", "Prohibited loop", "Replace the '{0}' loop",
        CATEGORY, DiagnosticSeverity.Error, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor WHILE_LOOP = new(
        "FRR009", "Restricted loop", "Replace the '{0}' loop",
        CATEGORY, DiagnosticSeverity.Error, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor LOOP_PRAGMA = new(
        "FRR010", "Restricted loop pragma", "Do not suppress FRR009 with a pragma",
        CATEGORY, DiagnosticSeverity.Error, isEnabledByDefault: true,
        customTags: [WellKnownDiagnosticTags.NotConfigurable]);

    private static readonly DiagnosticDescriptor BITWISE_OPERATOR = new(
        "FRR011", "Restricted bitwise operator", "Use BitHelper for the '{0}' operator",
        CATEGORY, DiagnosticSeverity.Error, isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor EARLY_RETURN = new(
        "FRR012", "Prefer an early return", "Invert this condition and return early",
        CATEGORY, DiagnosticSeverity.Error, isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [MAGIC_NUMBER, COMMENT, MAGIC_STRING, CONSTANT_NAME, NESTED_TYPE_ORDER, PRIVATE_METHOD_NAME,
            PRIVATE_FIELD_NAME, FOR_LOOP, WHILE_LOOP, LOOP_PRAGMA, BITWISE_OPERATOR, EARLY_RETURN];

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterSyntaxNodeAction(_CheckNumber, SyntaxKind.NumericLiteralExpression, SyntaxKind.SizeOfExpression);
        context.RegisterSyntaxNodeAction(_CheckUtf8Literal, SyntaxKind.Utf8StringLiteralExpression);
        context.RegisterSyntaxTreeAction(_CheckComments);
        context.RegisterSyntaxTreeAction(_CheckLoopPragmas);
        context.RegisterSyntaxNodeAction(_CheckFieldName, SyntaxKind.VariableDeclarator);
        context.RegisterSyntaxNodeAction(_CheckNestedTypeOrder, SyntaxKind.ClassDeclaration,
            SyntaxKind.StructDeclaration, SyntaxKind.InterfaceDeclaration, SyntaxKind.RecordDeclaration,
            SyntaxKind.RecordStructDeclaration, SyntaxKind.EnumDeclaration, SyntaxKind.DelegateDeclaration);
        context.RegisterSyntaxNodeAction(_CheckPrivateMethodName, SyntaxKind.MethodDeclaration);
        context.RegisterSyntaxNodeAction(_CheckEarlyReturn, SyntaxKind.IfStatement);
        context.RegisterSyntaxNodeAction(_CheckForLoop,
            SyntaxKind.ForStatement, SyntaxKind.ForEachStatement, SyntaxKind.ForEachVariableStatement);
        context.RegisterSyntaxNodeAction(_CheckWhileLoop, SyntaxKind.WhileStatement, SyntaxKind.DoStatement);
        context.RegisterSyntaxNodeAction(_CheckBitwiseOperator,
            SyntaxKind.BitwiseAndExpression, SyntaxKind.BitwiseOrExpression, SyntaxKind.ExclusiveOrExpression,
            SyntaxKind.BitwiseNotExpression,
            SyntaxKind.LeftShiftExpression, SyntaxKind.RightShiftExpression, SyntaxKind.UnsignedRightShiftExpression,
            SyntaxKind.AndAssignmentExpression, SyntaxKind.OrAssignmentExpression, SyntaxKind.ExclusiveOrAssignmentExpression,
            SyntaxKind.LeftShiftAssignmentExpression, SyntaxKind.RightShiftAssignmentExpression,
            SyntaxKind.UnsignedRightShiftAssignmentExpression);
    }

    private static void _CheckEarlyReturn(SyntaxNodeAnalysisContext context)
    {
        var conditional = (IfStatementSyntax)context.Node;
        if (conditional.Else is not null || conditional.Parent is not BlockSyntax body
            || body.Parent is not (MethodDeclarationSyntax or LocalFunctionStatementSyntax)
            || body.Statements.LastOrDefault(statement => statement is not LocalFunctionStatementSyntax) != conditional
            || context.SemanticModel.GetDeclaredSymbol(body.Parent, context.CancellationToken)
                is not IMethodSymbol { ReturnsVoid: true })
            return;

        if (conditional.Statement is BlockSyntax { Statements.Count: 0 } or EmptyStatementSyntax)
            return;

        if (context.SemanticModel.AnalyzeControlFlow(conditional.Statement) is { Succeeded: true, EndPointIsReachable: true })
            context.ReportDiagnostic(Diagnostic.Create(EARLY_RETURN, conditional.IfKeyword.GetLocation()));
    }

    private static void _CheckBitwiseOperator(SyntaxNodeAnalysisContext context)
    {
        const string bitHelperType = "FreeRiders.Core.IO.BitHelper";
        var containingType = context.ContainingSymbol as INamedTypeSymbol ?? context.ContainingSymbol?.ContainingType;
        if (containingType?.ToDisplayString() == bitHelperType)
            return;

        var token = context.Node switch
        {
            BinaryExpressionSyntax expression when _IsBooleanOperation(context, expression.Left, expression.Right)
                => default,
            BinaryExpressionSyntax expression => expression.OperatorToken,
            AssignmentExpressionSyntax assignment when _IsBooleanOperation(context, assignment.Left, assignment.Right)
                => default,
            AssignmentExpressionSyntax assignment => assignment.OperatorToken,
            PrefixUnaryExpressionSyntax expression => expression.OperatorToken,
            _ => default
        };
        if (token == default)
            return;

        context.ReportDiagnostic(Diagnostic.Create(BITWISE_OPERATOR, token.GetLocation(), token.Text));
    }

    private static bool _IsBooleanOperation(SyntaxNodeAnalysisContext context, ExpressionSyntax left, ExpressionSyntax right) =>
        _IsBooleanType(context.SemanticModel.GetTypeInfo(left, context.CancellationToken).ConvertedType)
        && _IsBooleanType(context.SemanticModel.GetTypeInfo(right, context.CancellationToken).ConvertedType);

    private static bool _IsBooleanType(ITypeSymbol? type) =>
        type?.SpecialType == SpecialType.System_Boolean
        || (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
            && nullable.TypeArguments.Single().SpecialType == SpecialType.System_Boolean);

    private static void _CheckWhileLoop(SyntaxNodeAnalysisContext context)
    {
        var keyword = context.Node is WhileStatementSyntax loop
            ? loop.WhileKeyword
            : ((DoStatementSyntax)context.Node).DoKeyword;
        context.ReportDiagnostic(Diagnostic.Create(WHILE_LOOP, keyword.GetLocation(), keyword.Text));
    }

    private static void _CheckLoopPragmas(SyntaxTreeAnalysisContext context)
    {
        const string whileRuleId = "FRR009";

        context.Tree.GetRoot(context.CancellationToken).DescendantTrivia()
            .Where(trivia => trivia.IsKind(SyntaxKind.PragmaWarningDirectiveTrivia))
            .Select(trivia => (PragmaWarningDirectiveTriviaSyntax)trivia.GetStructure()!)
            .Where(pragma => pragma.IsActive && pragma.DisableOrRestoreKeyword.IsKind(SyntaxKind.DisableKeyword))
            .Where(pragma => pragma.ErrorCodes.Count == default || pragma.ErrorCodes.Any(code => code.ToString() == whileRuleId))
            .ToList()
            .ForEach(pragma => context.ReportDiagnostic(Diagnostic.Create(LOOP_PRAGMA, pragma.GetLocation())));
    }

    private static void _CheckForLoop(SyntaxNodeAnalysisContext context)
    {
        var keyword = context.Node is ForStatementSyntax loop
            ? loop.ForKeyword
            : ((CommonForEachStatementSyntax)context.Node).ForEachKeyword;
        context.ReportDiagnostic(Diagnostic.Create(FOR_LOOP, keyword.GetLocation(), keyword.Text));
    }

    private static void _CheckNumber(SyntaxNodeAnalysisContext context)
    {
        var initializer = context.Node.FirstAncestorOrSelf<EqualsValueClauseSyntax>();
        if (initializer?.Parent is EnumMemberDeclarationSyntax)
            return;

        if (initializer?.Parent is VariableDeclaratorSyntax { Parent.Parent: FieldDeclarationSyntax field }
            && field.Modifiers.Any(SyntaxKind.ConstKeyword))
            return;

        if (initializer?.Parent is VariableDeclaratorSyntax { Parent.Parent: LocalDeclarationStatementSyntax local }
            && local.Modifiers.Any(SyntaxKind.ConstKeyword))
            return;

        context.ReportDiagnostic(Diagnostic.Create(MAGIC_NUMBER, context.Node.GetLocation(), context.Node.ToString()));
    }

    private static void _CheckUtf8Literal(SyntaxNodeAnalysisContext context)
    {
        var initializer = context.Node.FirstAncestorOrSelf<EqualsValueClauseSyntax>();
        if (initializer?.Parent is VariableDeclaratorSyntax { Parent.Parent: FieldDeclarationSyntax field }
            && field.Modifiers.Any(SyntaxKind.StaticKeyword)
            && field.Modifiers.Any(SyntaxKind.ReadOnlyKeyword))
            return;

        context.ReportDiagnostic(Diagnostic.Create(MAGIC_STRING, context.Node.GetLocation(), context.Node.ToString()));
    }

    private static void _CheckComments(SyntaxTreeAnalysisContext context)
    {
        context.Tree.GetRoot(context.CancellationToken).DescendantTrivia()
            .Where(trivia => trivia.Kind() is SyntaxKind.SingleLineCommentTrivia or SyntaxKind.MultiLineCommentTrivia
                or SyntaxKind.SingleLineDocumentationCommentTrivia or SyntaxKind.MultiLineDocumentationCommentTrivia)
            .ToList()
            .ForEach(comment => context.ReportDiagnostic(Diagnostic.Create(COMMENT, comment.GetLocation())));
    }

    private static bool _IsConstantField(FieldDeclarationSyntax field) =>
        field.Modifiers.Any(SyntaxKind.ConstKeyword)
        || (field.Modifiers.Any(SyntaxKind.StaticKeyword) && field.Modifiers.Any(SyntaxKind.ReadOnlyKeyword));

    private static void _CheckFieldName(SyntaxNodeAnalysisContext context)
    {
        const string constantPattern = @"\A[A-Z][A-Z0-9]*(?:_[A-Z0-9]+)*\z";
        const string privateFieldPattern = @"\A_[a-z][A-Za-z0-9]*\z";
        var variable = (VariableDeclaratorSyntax)context.Node;
        if (variable.Parent?.Parent is not FieldDeclarationSyntax field)
            return;

        var isConstant = _IsConstantField(field);
        if (!isConstant
            && context.SemanticModel.GetDeclaredSymbol(variable, context.CancellationToken)?.DeclaredAccessibility
                != Accessibility.Private)
            return;

        var name = variable.Identifier;
        var pattern = isConstant ? constantPattern : privateFieldPattern;
        if (!Regex.IsMatch(name.ValueText, pattern, RegexOptions.CultureInvariant))
        {
            var rule = isConstant ? CONSTANT_NAME : PRIVATE_FIELD_NAME;
            context.ReportDiagnostic(Diagnostic.Create(rule, name.GetLocation(), name.ValueText));
        }
    }

    private static void _CheckNestedTypeOrder(SyntaxNodeAnalysisContext context)
    {
        if (context.Node.Parent is not TypeDeclarationSyntax containingType)
            return;

        var followsConstant = containingType.Members.TakeWhile(member => member.SpanStart < context.Node.SpanStart)
            .OfType<FieldDeclarationSyntax>()
            .Any(_IsConstantField);
        if (!followsConstant)
            return;

        var name = context.Node is BaseTypeDeclarationSyntax type
            ? type.Identifier
            : ((DelegateDeclarationSyntax)context.Node).Identifier;
        context.ReportDiagnostic(Diagnostic.Create(NESTED_TYPE_ORDER, name.GetLocation(), name.ValueText));
    }

    private static void _CheckPrivateMethodName(SyntaxNodeAnalysisContext context)
    {
        const string pattern = @"\A_[A-Z][A-Za-z0-9]*\z";
        var method = (MethodDeclarationSyntax)context.Node;
        if (method.ExplicitInterfaceSpecifier is not null
            || context.SemanticModel.GetDeclaredSymbol(method, context.CancellationToken)?.DeclaredAccessibility
                != Accessibility.Private)
            return;

        var name = method.Identifier;
        if (!Regex.IsMatch(name.ValueText, pattern, RegexOptions.CultureInvariant))
            context.ReportDiagnostic(Diagnostic.Create(PRIVATE_METHOD_NAME, name.GetLocation(), name.ValueText));
    }
}
