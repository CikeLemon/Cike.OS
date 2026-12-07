using Cike.Core.Modularity;
using Cike.OS.Memory;
using Cike.OS.Vector;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cike.OS.Runtime;

[DependsOn(typeof(CikeOSVectorModule), typeof(CikeOSMemoryModule))]
public class CikeOSRuntimeModule : CikeModule
{
    public override Task ConfigureServicesAsync(ServiceConfigurationContext context)
    {
        var configuration = context.Services.GetConfiguration();
        context.Services.Configure<RuntimeOptions>(configuration.GetSection(RuntimeOptions.SectionName));
        return base.ConfigureServicesAsync(context);
    }
}
