using System.Diagnostics;
using Microsoft.Extensions.AI;

namespace Cike.OS.Runtime;

/// <summary>给一次工具调用计时，结果交给处理过程的状态，随工具结果事件保存。</summary>
internal sealed class TimedAIFunction(AIFunction inner, Action<string, TimeSpan> onCalled) : DelegatingAIFunction(inner)
{
    protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            return await base.InvokeCoreAsync(arguments, cancellationToken);
        }
        finally
        {
            onCalled(Name, stopwatch.Elapsed);
        }
    }
}
