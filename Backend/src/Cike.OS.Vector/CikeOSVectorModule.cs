using Cike.Core.Modularity;
using Microsoft.Extensions.DependencyInjection;

namespace Cike.OS.Vector;

public class CikeOSVectorModule : CikeModule
{
    public override Task ConfigureServicesAsync(ServiceConfigurationContext context)
    {
        context.Services.Configure<ZhipuEmbeddingOptions>(context.Services.GetConfiguration().GetSection(ZhipuEmbeddingOptions.SectionName));
        return base.ConfigureServicesAsync(context);
    }
}
