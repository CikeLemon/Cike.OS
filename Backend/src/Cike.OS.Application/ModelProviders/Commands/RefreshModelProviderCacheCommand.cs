namespace Cike.OS.Application.ModelProviders.Commands;

/// <summary>清空模型提供方缓存并从库里全量重灌（含名下模型）。手动刷新用。</summary>
public record RefreshModelProviderCacheCommand : Command;
