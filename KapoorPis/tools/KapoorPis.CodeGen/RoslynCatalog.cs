using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace KapoorPis.CodeGen;

/// <summary>
/// Parses HRServiceBLL.cs (and friends) with Roslyn and extracts the call
/// contract of every public method: name, params, return kind, SP name,
/// AddWithValue argument list (constants vs forwarded params) and #region.
/// Never loads the file as one string into analysis by hand — the syntax tree
/// does the work.
/// </summary>
public static class RoslynCatalog
{
    public static List<CatalogMethod> Parse(string sourceFile)
    {
        var text = File.ReadAllText(sourceFile);
        var tree = CSharpSyntaxTree.ParseText(text);
        var root = tree.GetRoot();

        // region map: position → region name (regions don't nest in this file's
        // usage; track a stack anyway).
        var regionSpans = BuildRegionSpans(root, text);

        var methods = new List<CatalogMethod>();
        foreach (var m in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
        {
            var cm = new CatalogMethod
            {
                Name = m.Identifier.Text,
                ReturnKind = NormalizeReturn(m.ReturnType.ToString()),
                Region = RegionFor(regionSpans, m.SpanStart),
                Params = m.ParameterList.Parameters
                    .Select(p => new MethodParam { Name = p.Identifier.Text, Type = p.Type?.ToString() ?? "object" })
                    .ToList()
            };

            if (m.Body is not null)
                AnalyzeBody(m.Body, cm);

            methods.Add(cm);
        }
        return methods;
    }

    private static void AnalyzeBody(BlockSyntax body, CatalogMethod cm)
    {
        foreach (var oc in body.DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
        {
            if (oc.Type.ToString() is not ("SqlCommand")) continue;
            var args = oc.ArgumentList?.Arguments;
            if (args is null || args.Value.Count == 0) continue;
            if (args.Value[0].Expression is LiteralExpressionSyntax lit &&
                lit.IsKind(SyntaxKind.StringLiteralExpression))
            {
                cm.SpName = lit.Token.ValueText;
                break; // first SqlCommand wins (the pattern has exactly one)
            }
        }

        foreach (var inv in body.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            var exprText = inv.Expression.ToString();
            if (exprText.EndsWith(".Parameters.AddWithValue", StringComparison.Ordinal))
            {
                var a = inv.ArgumentList.Arguments;
                if (a.Count < 2) continue;
                if (a[0].Expression is not LiteralExpressionSyntax pname ||
                    !pname.IsKind(SyntaxKind.StringLiteralExpression)) continue;

                var arg = new SpArgument { Name = pname.Token.ValueText.TrimStart('@') };
                var valueExpr = a[1].Expression;
                switch (valueExpr)
                {
                    case LiteralExpressionSyntax v when v.IsKind(SyntaxKind.StringLiteralExpression):
                        arg.ConstantValue = v.Token.ValueText;
                        break;
                    case LiteralExpressionSyntax v:
                        arg.ConstantValue = v.Token.Text; // 0, true, false, 0.0
                        break;
                    case IdentifierNameSyntax id when cm.Params.Any(p => p.Name == id.Identifier.Text):
                        arg.FromMethodParam = id.Identifier.Text;
                        break;
                    default:
                        // Convert.ToInt32(x), x.Trim(), ternaries… record the raw text
                        var inner = valueExpr.DescendantNodesAndSelf()
                            .OfType<IdentifierNameSyntax>()
                            .FirstOrDefault(i => cm.Params.Any(p => p.Name == i.Identifier.Text));
                        if (inner is not null) arg.FromMethodParam = inner.Identifier.Text;
                        else arg.ConstantValue = valueExpr.ToString();
                        break;
                }
                cm.SpArgs.Add(arg);
                if (arg.Name.Equals("QryType", StringComparison.OrdinalIgnoreCase) && arg.ConstantValue is not null)
                    cm.QryType = arg.ConstantValue;
            }
            else if (exprText.EndsWith(".Fill", StringComparison.Ordinal))
            {
                cm.CallKind = "Fill";
            }
            else if (exprText.EndsWith(".ExecuteNonQuery", StringComparison.Ordinal) && cm.CallKind == "")
            {
                cm.CallKind = "ExecuteNonQuery";
            }
            else if (exprText.EndsWith(".ExecuteScalar", StringComparison.Ordinal) && cm.CallKind == "")
            {
                cm.CallKind = "ExecuteScalar";
            }
        }
    }

    private static string NormalizeReturn(string ret) => ret switch
    {
        "DataTable" or "System.Data.DataTable" => "DataTable",
        "DataSet" or "System.Data.DataSet" => "DataSet",
        "bool" or "Boolean" => "bool",
        "int" or "Int32" => "int",
        "string" or "String" => "string",
        "void" => "void",
        _ => ret
    };

    private static List<(int Start, int End, string Name)> BuildRegionSpans(SyntaxNode root, string text)
    {
        var result = new List<(int, int, string)>();
        var stack = new Stack<(int Start, string Name)>();
        foreach (var trivia in root.DescendantTrivia())
        {
            if (trivia.IsKind(SyntaxKind.RegionDirectiveTrivia))
            {
                var line = text.AsSpan(trivia.SpanStart, Math.Min(200, text.Length - trivia.SpanStart));
                var nl = line.IndexOfAny('\r', '\n');
                var full = (nl >= 0 ? line[..nl] : line).ToString();
                var name = full.Replace("#region", "", StringComparison.Ordinal).Trim();
                stack.Push((trivia.SpanStart, name));
            }
            else if (trivia.IsKind(SyntaxKind.EndRegionDirectiveTrivia) && stack.Count > 0)
            {
                var (start, name) = stack.Pop();
                result.Add((start, trivia.SpanStart, name));
            }
        }
        while (stack.Count > 0)
        {
            var (start, name) = stack.Pop();
            result.Add((start, int.MaxValue, name));
        }
        return result;
    }

    private static string RegionFor(List<(int Start, int End, string Name)> spans, int pos)
    {
        // innermost (smallest) region containing pos
        string best = "";
        var bestSize = long.MaxValue;
        foreach (var (start, end, name) in spans)
        {
            if (pos >= start && pos <= end && (long)end - start < bestSize)
            {
                best = name;
                bestSize = (long)end - start;
            }
        }
        return best;
    }
}
