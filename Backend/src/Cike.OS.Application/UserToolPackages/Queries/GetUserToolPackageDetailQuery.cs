namespace Cike.OS.Application.UserToolPackages.Queries;

/// <summary>Id 是安装记录（<see cref="UserToolPackage"/>）的 Id。</summary>
public record GetUserToolPackageDetailQuery(long Id) : Query<UserToolPackageDetailDto>;
