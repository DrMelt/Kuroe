namespace Kuroe.FlowDescription.Compilation.Contract.NodeType;

/// <summary>参数段取值的读侧：按字段名取本轮取值，形状不符经校验错误出口报出，缺失取安全默认。</summary>
public interface IParameterReader
{
    /// <summary>字段是否写出且取值不是空值。</summary>
    bool Has(string name);

    /// <summary>取文本值，未写或为空值时为 null。</summary>
    string? Text(string name);

    /// <summary>取文本数组，未写时为空集合。</summary>
    IReadOnlyList<string> Texts(string name);

    /// <summary>取整数值，未写或为空值时为 null，形状不符或不是整数时经校验错误出口报出。</summary>
    int? GetInt32(string name);

    /// <summary>取 64 位整数值，未写或为空值时为 null，形状不符或不是整数时经校验错误出口报出。</summary>
    long? GetInt64(string name);

    /// <summary>取布尔值，未写或为空值时为 null，形状不符时经校验错误出口报出。</summary>
    bool? GetBoolean(string name);

    /// <summary>取文本到文本的映射，未写时为空集合，键或值不合法时经校验错误出口报出。</summary>
    IReadOnlyDictionary<string, string> Mappings(string name);

    /// <summary>取文本到文本映射的映射，未写时为空集合，键或值不合法时经校验错误出口报出。</summary>
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> MappingMaps(string name);
}