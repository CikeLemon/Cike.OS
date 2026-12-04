namespace Cike.OS.Application.UserToolPackages.Commands;

/// <summary>卸载：Id 是安装记录（<see cref="UserToolPackage"/>）的 Id。</summary>
public record UninstallUserToolPackageCommand(long Id) : Command;
