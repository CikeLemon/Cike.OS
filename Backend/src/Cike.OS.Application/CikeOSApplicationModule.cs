using Cike.Cqrs;
using Cike.EventBus.Local;
using Cike.OS.Application.Contracts;
using Cike.OS.Application.FileStorages;
using Cike.OS.Application.SkillPackages;
using Cike.OS.Caching;
using Cike.OS.Domain;
using Cike.OS.Memory;
using Cike.OS.Runtime;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;

namespace Cike.OS.Application;

[DependsOn(
    typeof(CikeCqrsModule),
    typeof(CikeEventBusLocalModule),
    typeof(CikeOSCachingModule),
    typeof(CikeMultiTenancyModule),

    typeof(CikeOSApplicationContractsModule),
    typeof(CikeOSDomainModule),
    typeof(CikeOSMemoryModule),
    typeof(CikeOSRuntimeModule)
)]
public class CikeOSApplicationModule : CikeModule
{
    public override Task ConfigureServicesAsync(ServiceConfigurationContext context)
    {
        context.Services.Configure<SkillStorageOptions>(context.Services.GetConfiguration().GetSection(SkillStorageOptions.SectionName));
        context.Services.Configure<FileStorageOptions>(context.Services.GetConfiguration().GetSection(FileStorageOptions.SectionName));
        context.Services.AddHttpClient();
        return base.ConfigureServicesAsync(context);
    }
}
