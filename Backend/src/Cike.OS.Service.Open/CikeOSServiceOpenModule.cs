using Cike.AspNetCore.MinimalAPIs;
using Cike.AspNetCore.MinimalAPIs.Extensions;
using Cike.AspNetCore.MinimalAPIs.Options;
using Cike.AspNetCore.Swagger;
using Cike.Core.Modularity;
using Cike.FluentValidation;
using Cike.OS.Application;
using Cike.OS.Application.FileStorages;
using Cike.OS.EntityFrameworkCore;
using Cike.OS.Runtime;
using Cike.OS.Service.Open.Swagger;
using Cike.Security;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using System.Reflection;
using System.Text.Json.Serialization;

namespace Cike.OS.Service.Open;

[DependsOn(
    typeof(CikeAspNetCoreMinimalApiModule),
    typeof(CikeFluentValidationModule),

    typeof(CikeOSApplicationModule),
    typeof(CikeOSEntityFrameworkCoreModule)
)]
public class CikeOSServiceOpenModule : CikeModule
{
    public override async Task ConfigureServicesAsync(ServiceConfigurationContext context)
    {
        await base.ConfigureServicesAsync(context);
        var environment = context.Services.GetSingletonInstance<IHostEnvironment>();
        var configuration = context.Services.GetConfiguration();

        context.Services.Configure<GlobalMinimalApiRouteOptions>(options =>
        {
            options.EnabledAuthorization = !environment.IsDevelopment();
        });

        // 开发态没有认证也就没有当前用户：用户工具配置与会话文件按当前用户隔离，给一个固定的开发用户
        if (environment.IsDevelopment())
        {
            context.Services.Replace(ServiceDescriptor.Singleton<ICurrentUser>(new DevelopmentCurrentUser()));
        }

        // 请求 / 响应 JSON 与持久化共用同一容忍度：多态判别键 type 不要求在对象首位
        context.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.AllowOutOfOrderMetadataProperties = true;
        });

        context.Services.AddCikeSwagger("Cike.OS", options =>
        {
            options.MapType<long>(() => new OpenApiSchema { Type = JsonSchemaType.String, Format = "int64" });
            options.SchemaFilter<JsonPolymorphicDiscriminatorSchemaFilter>();
            options.SelectDiscriminatorNameUsing(type =>
            {
                var baseType = JsonPolymorphicHelper.GetBaseType(type, out var attr);
                if (baseType != null)
                {
                    return attr!.TypeDiscriminatorPropertyName ?? "$type";
                }

                return null;
            });

            // mapping 条目只在判别值 selector 返回非 null 时生成（Swashbuckle 默认 selector 返回 null），反射读 [JsonDerivedType] 的判别值
            options.SelectDiscriminatorValueUsing(type =>
            {
                var baseType = JsonPolymorphicHelper.GetBaseType(type, out _);
                return baseType?.GetCustomAttributes<JsonDerivedTypeAttribute>(false)
                    .FirstOrDefault(attr => attr.DerivedType == type)
                    ?.TypeDiscriminator?.ToString();
            });
        });

        var maxUploadBytes = 50L * 1024 * 1024;
        context.Services.Configure<KestrelServerOptions>(options => options.Limits.MaxRequestBodySize = maxUploadBytes);
        context.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = maxUploadBytes);

        // 运行时的技能根目录与技能包上传用的是同一个配置项
        context.Services.PostConfigure<RuntimeOptions>(options =>
            options.SkillStorageRoot = configuration["SkillStorage:RootPath"] ?? options.SkillStorageRoot);
    }

    public override async Task InitializeAsync(ApplicationInitializationContext context)
    {
        await base.InitializeAsync(context);

        context.GetApplicationBuilder().UseMultiTenant();

        // 会话文件：本地磁盘目录开放为 /files 静态访问。图片允许浏览器直接打开，其他类型一律按附件下载，
        // 避免上传的网页类文件在站内被直接运行。
        var runtimeOptions = context.GetApplicationBuilder().ApplicationServices.GetRequiredService<IOptions<RuntimeOptions>>().Value;
        Directory.CreateDirectory(runtimeOptions.FileStorageRoot);
        context.GetApplicationBuilder().UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(Path.GetFullPath(runtimeOptions.FileStorageRoot)),
            RequestPath = LocalConversationFileStorage.RequestPath,
            OnPrepareResponse = ctx =>
            {
                ctx.Context.Response.Headers.XContentTypeOptions = "nosniff";
                if (ctx.Context.Response.ContentType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) != true)
                {
                    ctx.Context.Response.Headers.ContentDisposition = $"attachment; filename*=UTF-8''{Uri.EscapeDataString(Path.GetFileName(ctx.File.Name))}";
                }
            },
        });

        // 通用文件存储：本地磁盘目录开放为 /{StorageDirectory} 静态访问，响应头沿用会话文件那套安全策略
        var fileStorageOptions = context.GetApplicationBuilder().ApplicationServices
            .GetRequiredService<IOptions<FileStorageOptions>>().Value;
        Directory.CreateDirectory(fileStorageOptions.StorageDirectory);
        context.GetApplicationBuilder().UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(Path.GetFullPath(fileStorageOptions.StorageDirectory)),
            RequestPath = "/" + fileStorageOptions.StorageDirectory.Trim('/'),
            OnPrepareResponse = ctx =>
            {
                ctx.Context.Response.Headers.XContentTypeOptions = "nosniff";
                if (ctx.Context.Response.ContentType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) != true)
                {
                    ctx.Context.Response.Headers.ContentDisposition = $"attachment; filename*=UTF-8''{Uri.EscapeDataString(Path.GetFileName(ctx.File.Name))}";
                }
            },
        });

#if DEBUG
        context.GetApplicationBuilder().UseCikeSwaggerUI("Cike.OS");
#endif
    }
}
