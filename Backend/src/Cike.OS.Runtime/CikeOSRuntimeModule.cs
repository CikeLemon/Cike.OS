using Cike.Core.Modularity;
using Cike.OS.Memory;
using Cike.OS.Vector.Milvus;

namespace Cike.OS.Runtime;

[DependsOn(typeof(CikeOSVectorMilvusModule), typeof(CikeOSMemoryModule))]
internal class CikeOSRuntimeModule : CikeModule
{
}
