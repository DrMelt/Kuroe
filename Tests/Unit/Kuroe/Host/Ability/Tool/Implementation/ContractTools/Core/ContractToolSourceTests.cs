using Kuroe.Host.Ability.Tool.Contract.Shared.Contracts;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTools.Tests;

/// <summary>契约工具源声明四条固定路径，运行时按执行创建全部载体。</summary>
public sealed class ContractToolSourceTests
{
    [Fact(DisplayName = "定义覆盖四条契约路径")]
    public void Definitions_cover_the_four_contract_paths()
    {
        ContractToolSource source = new();

        Assert.Equal(
            [
                ContractToolPaths.Port,
                ContractToolPaths.CannotComplete,
                ContractToolPaths.WithdrawCannotComplete,
                ContractToolPaths.Status,
            ],
            source.Definitions.Select(definition => definition.Path.Value));
    }
}
