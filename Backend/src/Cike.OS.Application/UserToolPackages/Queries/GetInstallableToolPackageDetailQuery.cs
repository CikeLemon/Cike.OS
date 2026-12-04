namespace Cike.OS.Application.UserToolPackages.Queries;

/// <summary>安装弹窗第二步的数据来源；ToolPackageId 是平台工具包的 Id（此时还没有安装记录）。</summary>
public record GetInstallableToolPackageDetailQuery(long ToolPackageId) : Query<InstallableToolPackageDetailDto>;
