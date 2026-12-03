using Cike.Caching;
using Cike.Cqrs;
using Cike.EventBus.Local;
using Cike.MultiTenancy;
using Cike.OS.Application.Contracts;
using Cike.OS.Domain;
using Cike.OS.Memory;

namespace Cike.OS.Application;

[DependsOn(
    typeof(CikeCqrsModule),
    typeof(CikeEventBusLocalModule),
    typeof(CikeCachingModule),
    typeof(CikeMultiTenancyModule),

    typeof(CikeOSApplicationContractsModule),
    typeof(CikeOSDomainModule),
    typeof(CikeOSMemoryModule)
)]
public class CikeOSApplicationModule : CikeModule
{
    public override Task ConfigureServicesAsync(ServiceConfigurationContext context)
    {
        return base.ConfigureServicesAsync(context);
    }
}
