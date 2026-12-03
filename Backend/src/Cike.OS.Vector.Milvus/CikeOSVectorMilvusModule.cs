using Cike.Core.Modularity;
using Microsoft.Extensions.DependencyInjection;

namespace Cike.OS.Vector.Milvus;

/// <summary>
/// 加载了这个模块 = 用 Milvus：<see cref="MilvusVectorStore"/> 标记接口自动注册，并以 <see cref="DependencyAttribute.ReplaceServices"/>
/// 盖掉 Vector 类库默认注册的进程内实现。这里只绑定配置，不手写任何服务注册。
/// </summary>
[DependsOn(typeof(CikeOSVectorModule))]
public class CikeOSVectorMilvusModule : CikeModule
{
    public override Task ConfigureServicesAsync(ServiceConfigurationContext context)
    {
        context.Services.Configure<MilvusVectorOptions>(context.Services.GetConfiguration().GetSection(MilvusVectorOptions.SectionName));
        return base.ConfigureServicesAsync(context);
    }
}
