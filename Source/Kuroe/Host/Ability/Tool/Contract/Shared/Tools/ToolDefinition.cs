using System.Text.Json.Serialization.Metadata;
using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Tools;

/// <summary>工具函数的定义：路径、说明、参数、返回 schema、互斥参数组、路径策略、路径变量与工作路径。不含调用体与运行期状态。</summary>
/// <param name="Path">函数在工具层级里的完整路径，模型按它调用，白名单按它匹配。</param>
/// <param name="Description">给模型的说明。</param>
/// <param name="Parameters">参数声明，宿主按它拼装 JSON Schema。</param>
/// <param name="Variables">路径变量名，值由使用处的端口映射提供，对模型不可见。</param>
/// <param name="Groups">互斥参数组，缺省时组内参数可以任意组合。</param>
/// <param name="WorkingPath">程序工作目录的模板，可含路径变量；缺省时取路径变量 root 的值，没有时取工作区根。</param>
/// <param name="PathPolicy">路径参数规则，缺省时没有路径参数。</param>
public sealed record ToolDefinition(
    ToolPath Path,
    string Description,
    IReadOnlyList<ToolParameter> Parameters,
    IReadOnlyList<string>? Variables = null,
    IReadOnlyList<ToolParameterGroup>? Groups = null,
    string? WorkingPath = null,
    ToolPathPolicy? PathPolicy = null)
{
    /// <summary>路径变量名集合，未声明时为空。</summary>
    public IReadOnlyList<string> PathVariables => Variables ?? [];

    /// <summary>互斥参数组，未声明时为空。</summary>
    public IReadOnlyList<ToolParameterGroup> ParameterGroups => Groups ?? [];

    /// <summary>路径参数规则，未声明时为空。</summary>
    public ToolPathPolicy Paths => PathPolicy ?? ToolPathPolicy.Empty;

    /// <summary>工具返回 schema，描述成功与失败 envelope 以及 data 的形状。每个工具定义都必须带有返回 schema。</summary>
    public required ToolReturnSchema ReturnSchema { get; init; }

    /// <summary>按 data 类型元数据建立工具定义，返回 schema 由 data schema 生成。</summary>
    public static ToolDefinition WithData<T>(
        ToolPath path,
        string description,
        IReadOnlyList<ToolParameter> parameters,
        JsonTypeInfo<T> dataType,
        IReadOnlyList<string>? variables = null,
        IReadOnlyList<ToolParameterGroup>? groups = null,
        string? workingPath = null,
        ToolPathPolicy? pathPolicy = null) where T : IToolData =>
        WithData(
            path,
            description,
            parameters,
            ToolDataSchema.FromType(dataType),
            variables,
            groups,
            workingPath,
            pathPolicy);

    /// <summary>按 data schema 建立工具定义，返回 schema 由 data schema 生成。</summary>
    public static ToolDefinition WithData(
        ToolPath path,
        string description,
        IReadOnlyList<ToolParameter> parameters,
        ToolDataSchema dataSchema,
        IReadOnlyList<string>? variables = null,
        IReadOnlyList<ToolParameterGroup>? groups = null,
        string? workingPath = null,
        ToolPathPolicy? pathPolicy = null) =>
        new(path, description, parameters, variables, groups, workingPath, pathPolicy)
        {
            ReturnSchema = ToolReturnSchema.Of(dataSchema),
        };

    /// <summary>把定义绑上结构化调用体，得到模型可调用的函数。声明了路径参数时必须给出路径范围。</summary>
    public ToolFunction BindData(Func<ToolArguments, ErrorOr<ToolPayload>> invoke, ToolPathScope? paths = null)
    {
        if (Parameters.Select(parameter => parameter.Name).Distinct().Count() != Parameters.Count)
        {
            throw new InvalidOperationException($"工具 {Path.Value} 的参数名重复。");
        }

        if (Parameters.Any(parameter => string.IsNullOrWhiteSpace(parameter.Name.Value)))
        {
            throw new InvalidOperationException($"工具 {Path.Value} 的参数名不能为空。");
        }

        string? collision = PathVariables
            .FirstOrDefault(variable => Parameters.Any(parameter => parameter.Name.Value == variable));
        if (collision is not null)
        {
            throw new InvalidOperationException($"工具 {Path.Value} 的路径变量 {collision} 与参数同名。");
        }

        ErrorOr<ToolPathBinding> pathBinding = Paths.Bind(Parameters);
        if (pathBinding.IsError)
        {
            throw new InvalidOperationException($"工具 {Path.Value} 的{pathBinding.FirstError.Description}");
        }

        string? groupReason = ParameterGroups
            .Select(group => group.InvalidReason(Parameters))
            .FirstOrDefault(reason => reason is not null);
        if (groupReason is not null)
        {
            throw new InvalidOperationException($"工具 {Path.Value} 的互斥参数组{groupReason}");
        }

        if (paths is null && pathBinding.Value.HasParameters)
        {
            throw new InvalidOperationException($"工具 {Path.Value} 的路径参数没有路径范围。");
        }

        return new(this, invoke, pathBinding.Value, paths);
    }
}