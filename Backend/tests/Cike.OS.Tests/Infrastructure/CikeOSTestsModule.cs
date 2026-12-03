using Cike.Core.Modularity;
using Cike.EventBus.Local;
using Cike.FluentValidation;
using Cike.OS.Application;
using Cike.OS.EntityFrameworkCore;

namespace Cike.OS.Tests.Infrastructure;

/// <summary>
/// 测试宿主的模块。也依赖 CikeFluentValidationModule：HTTP 测试宿主与本宿主共用进程级的「已注册 Validator 类型」缓存
/// （AutoValidationEndpointFilterProvider 首次构造时从 ModuleLoader.Services 快照扫描），本宿主的快照里也要有 Validator，
/// 否则哪个宿主最后初始化会决定 HTTP 测试里 [AutoValidation] 是否生效。
/// Validator 只在 HTTP 管线里被执行，本宿主直接 Publish Command 的用例测试仍不触发校验。
/// AI 侧接缝全部是假实现（确定性向量、脚本化 IChatClient、假当前用户）：都靠标记接口 + [Dependency(ReplaceServices = true)]
/// 在本程序集里自动注册并替换真实实现，这里不手写任何注册；向量库用 Vector 类库默认的进程内实现。
/// </summary>
[DependsOn(
    typeof(CikeOSApplicationModule),
    typeof(CikeOSEntityFrameworkCoreModule),
    typeof(CikeEventBusLocalModule),
    typeof(CikeFluentValidationModule))]
public class CikeOSTestsModule : CikeModule
{
}
