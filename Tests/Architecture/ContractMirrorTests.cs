using System.Text.RegularExpressions;
using Xunit;
using static Kuroe.Architecture.Tests.Support.RepositoryLayout;

namespace Kuroe.Architecture.Tests;

/// <summary>跨层重复声明的常量以防漂移校验：代码接口错误码与内核及宿主错误码一致，报告种类与字段与各执行器解码器一致。</summary>
public sealed partial class ContractMirrorTests
{
    [Fact(DisplayName = "代码接口错误码是内核与宿主错误码的镜像")]
    public void ApplicationErrorCodesMirrorTheEngineDefinitions()
    {
        string identifiers = File.ReadAllText(Path.Combine(KuroeRoot, "Application", "Contract", "Identifiers.cs"));
        HashSet<string> application = [.. Values(Block(identifiers, "FlowErrorCodes"))];
        HashSet<string> engine = [];
        foreach (string file in SourceFiles(Path.Combine(KuroeRoot, "Engine")).Where(file => file.EndsWith(".cs", StringComparison.Ordinal)))
        {
            foreach (Match match in Const().Matches(File.ReadAllText(file)))
            {
                engine.Add(match.Groups[2].Value);
            }
        }

        string[] direct = [.. File.ReadAllLines(Path.Combine(KuroeRoot, "Engine", "Kernel", "TaskModel", "Contract", "FlowErrorCodes.cs"))
            .SelectMany(line => Const().Matches(line))
            .Select(match => match.Groups[2].Value)];
        string[] platform = [.. File.ReadAllLines(Path.Combine(KuroeRoot, "Engine", "Host", "Platform", "ErrorCodes.cs"))
            .SelectMany(line => Const().Matches(line))
            .Select(match => match.Groups[2].Value)];
        HashSet<string> mirrored = [.. direct, .. platform];

        string[] applicationOnly = ["Dialogue.Busy", "Request.Invalid", "Application.Internal"];
        string[] missing = [.. application.Where(value => !applicationOnly.Contains(value) && !mirrored.Contains(value))];

        Assert.True(missing.Length == 0, $"代码接口错误码在内核与宿主错误码中找不到同值定义：{string.Join('、', missing)}");
    }

    [Fact(DisplayName = "报告种类与字段键覆盖全部执行器解码器")]
    public void ReportKindsAndFieldsCoverEveryDecoder()
    {
        string views = File.ReadAllText(Path.Combine(KuroeRoot, "Application", "Contract", "ExecutionViews.cs"));
        HashSet<string> kinds = [.. Values(Block(views, "ExecutionReportKinds"))];
        HashSet<string> fields = [.. Values(Block(views, "ExecutionReportFields"))];
        string[] decoders = [.. SourceFiles(Path.Combine(AbilityRoot, "Runner"))
            .Where(file => file.EndsWith("ExecutionReportDecoder.cs", StringComparison.Ordinal))];

        Assert.Equal(6, decoders.Length);
        foreach (string file in decoders)
        {
            string text = File.ReadAllText(file);
            string kind = Assert.Single(Kind().Matches(text).Select(match => match.Groups[1].Value));
            Assert.Contains(kind, kinds);
            foreach (Match match in Field().Matches(text))
            {
                Assert.Contains(match.Groups[1].Value, fields);
            }
        }
    }

    private static string Block(string text, string name)
    {
        Match match = Regex.Match(
            text,
            $"public static class {name}\\s*\\{{(?<body>.*?)\\n\\}}",
            RegexOptions.Singleline | RegexOptions.CultureInvariant);
        Assert.True(match.Success, $"{name} 不存在。");

        return match.Groups["body"].Value;
    }

    private static IEnumerable<string> Values(string block) =>
        Const().Matches(block).Select(match => match.Groups[2].Value);

    [GeneratedRegex("public const string (\\w+) = \"([^\"]+)\";", RegexOptions.Compiled)]
    private static partial Regex Const();

    [GeneratedRegex("new ExecutionReportData\\(\\s*Executor,\\s*\"([^\"]+)\"", RegexOptions.Singleline | RegexOptions.Compiled)]
    private static partial Regex Kind();

    [GeneratedRegex("new ExecutionReportField\\(\\s*\"([^\"]+)\"", RegexOptions.Singleline | RegexOptions.Compiled)]
    private static partial Regex Field();
}
