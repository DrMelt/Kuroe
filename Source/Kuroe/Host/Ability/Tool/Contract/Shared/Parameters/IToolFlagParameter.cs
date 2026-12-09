namespace Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;

/// <summary>布尔开关形态的参数。</summary>
public interface IToolFlagParameter
{
    /// <summary>未给出时的值。</summary>
    bool DefaultFlag { get; }
}