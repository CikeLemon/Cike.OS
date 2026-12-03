using Cike.Core.Modularity;
using Cike.OS.Vector;

namespace Cike.OS.Memory;

/// <summary>记忆机制类库：作用域、情景存储、语义向量索引、提取协议。只依赖 Vector 与 Domain.Shared，不引用 Domain / EF。</summary>
[DependsOn(typeof(CikeOSVectorModule))]
public class CikeOSMemoryModule : CikeModule
{
    public override Task ConfigureServicesAsync(ServiceConfigurationContext context)
    {
        return base.ConfigureServicesAsync(context);
    }
}
