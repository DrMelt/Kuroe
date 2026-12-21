namespace Kuroe.Host.Ability.Tool.Implementation.KuroeInfo;

/// <summary>KuroeInfo 查询结果的上限：任务、执行、输入文本、过程记录与失败文本。</summary>
public static class KuroeInfoOutputLimit
{
    /// <summary>任务列表最多返回的任务数。</summary>
    public const int Tasks = 50;

    /// <summary>任务详情最多返回的执行数。</summary>
    public const int Executions = 20;

    /// <summary>开始输入的文本字符上限。</summary>
    public const int InputCharacters = 2000;

    /// <summary>待处理步骤提问的字符上限。</summary>
    public const int QuestionCharacters = 1000;

    /// <summary>执行输入压成一行后的字符上限。</summary>
    public const int OneLineCharacters = 70;

    /// <summary>过程记录最多返回的条数。</summary>
    public const int ProcessRecordEntries = 10;

    /// <summary>单条过程记录文本的字符上限。</summary>
    public const int ProcessRecordCharacters = 2000;

    /// <summary>单条过程记录载荷的字符上限。</summary>
    public const int ProcessRecordPayloadCharacters = 4000;

    /// <summary>失败说明的字符上限。</summary>
    public const int FailureCharacters = 4000;

    /// <summary>执行摘要字段取值的字符上限。</summary>
    public const int SummaryValueCharacters = 200;
}
