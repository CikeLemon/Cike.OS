using Cike.Core.Extensions;
using Cike.OS.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cike.OS.Runtime;

/// <summary>
/// 运行时模块：只负责绑定选项；各组件通过 Cike 的约定接口（ISingleton / IScoped / ITransientDependency）自动注册。
/// Application 依赖本模块；Service.Open 另行注册向量库实现（内存 / Milvus）。
/// </summary>
[DependsOn(typeof(CikeOSDomainModule))]
public class CikeOSRuntimeModule : CikeModule
{
    public override Task ConfigureServicesAsync(ServiceConfigurationContext context)
    {
        var configuration = context.Services.GetConfiguration();
        context.Services.Configure<ConversationRuntimeOptions>(configuration.GetSection(ConversationRuntimeOptions.SectionName));
        context.Services.Configure<ConversationRuntimeOptions>(options =>
        {
            // 技能包根目录与 Application 的技能包存储共用同一配置键
            options.SkillStorageRoot = configuration["SkillStorage:RootPath"] ?? options.SkillStorageRoot;
        });
        context.Services.Configure<ConversationFileStorageOptions>(configuration.GetSection(ConversationFileStorageOptions.SectionName));
        return base.ConfigureServicesAsync(context);
    }
}
