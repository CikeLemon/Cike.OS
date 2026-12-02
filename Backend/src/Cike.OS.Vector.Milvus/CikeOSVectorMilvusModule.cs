using Cike.Core.Modularity;
using Cike.OS.Vector;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Cike.OS.Vector.Milvus;

[DependsOn(typeof(CikeOSVectorModule))]
public class CikeOSVectorMilvusModule : CikeModule
{
    public override Task ConfigureServicesAsync(ServiceConfigurationContext context)
    {
        context.Services.Configure<MilvusVectorOptions>(context.Services.GetConfiguration().GetSection(MilvusVectorOptions.SectionName));

        // 没配 Milvus 就用进程内实现：宿主模块不碰这里
        var endpoint = context.Services.GetConfiguration()[($"{MilvusVectorOptions.SectionName}:Endpoint")] ?? string.Empty;
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            context.Services.TryAddSingleton<IVectorStore, InMemoryVectorStore>();
        }
        else
        {
            context.Services.TryAddSingleton<IVectorStore, MilvusVectorStore>();
        }

        return base.ConfigureServicesAsync(context);
    }
}
