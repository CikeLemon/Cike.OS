using Cike.Auth.Caching;
using Cike.OS.Tools.Caching.Internals;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Cike.OS.Tools.Caching;

public class CikeOSToolsCachingModule : CikeModule
{
    public override async Task ConfigureServicesAsync(ServiceConfigurationContext context)
    {

        context.Services.TryAddEnumerable(ServiceDescriptor.Scoped(typeof(ICacheService<>), typeof(BaseCacheService<>)));
        await base.ConfigureServicesAsync(context);
    }
}
