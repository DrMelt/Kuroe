using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>读取文件的输出上限：正文总字符上限。</summary>
/// <param name="Characters">正文总字符上限。</param>
public readonly record struct ReadLimits(int Characters)
{
    /// <summary>正文总字符上限的参数名。</summary>
    public const string MaxCharsName = "maxChars";

    /// <summary>正文总字符上限的缺省值。</summary>
    public const int DefaultCharacters = 10000;

    /// <summary>正文总字符上限允许的最大值。</summary>
    public const int MaximumCharacters = 50000;

    /// <summary>从 maxChars 取上限。缺省取默认值，越界时拒绝。</summary>
    public static ErrorOr<ReadLimits> Resolve(int? maxChars)
    {
        if (maxChars is null)
        {
            return new ReadLimits(DefaultCharacters);
        }

        int characters = maxChars.Value;

        if (characters is < 1 or > MaximumCharacters)
        {
            return ToolErrors.Argument(
                $"参数 {MaxCharsName} 要在 1 到 {MaximumCharacters} 之间，收到 {characters}。");
        }

        return new ReadLimits(characters);
    }
}