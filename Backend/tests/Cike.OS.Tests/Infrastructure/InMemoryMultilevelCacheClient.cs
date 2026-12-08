using Cike.Caching;
using Cike.Caching.Options;

namespace Cike.OS.Tests;

/// <summary>
/// 内存版两级缓存客户端，供 HTTP 测试宿主替换真实的 Redis 实现：让真实的
/// BaseCacheService / ToolCacheService / UserToolCacheService 跑在字典上，
/// 从而在不依赖 Redis 的前提下验证写时同步、次级索引与刷新逻辑。
/// 键按「类型名.key」组合，复刻真实实现的键格式化，避免不同类型的同 id 条目相互覆盖。
/// 只实现缓存服务实际用到的 Get/Set/Remove 各重载；GetOrSet 与 Refresh 用不到，抛异常兜底。
/// </summary>
public sealed class InMemoryMultilevelCacheClient : IMultilevelCacheClient
{
    private readonly Dictionary<string, object?> _store = [];

    private static string Key<T>(string key) => $"{typeof(T).Name}.{key}";

    private T? Read<T>(string key) => _store.TryGetValue(Key<T>(key), out var value) ? (T?)value : default;

    private IEnumerable<T?> ReadMany<T>(IEnumerable<string> keys) => keys.Select(Read<T>).ToList();

    private void Write<T>(string key, T? value) => _store[Key<T>(key)] = value;

    private void WriteMany<T>(Dictionary<string, T?> keyValues)
    {
        foreach (var (key, value) in keyValues)
        {
            _store[Key<T>(key)] = value;
        }
    }

    private void Delete<T>(IEnumerable<string> keys)
    {
        foreach (var key in keys)
        {
            _store.Remove(Key<T>(key));
        }
    }

    private static NotSupportedException Unsupported() => new("内存缓存测试替身不支持该操作。");

    // ---- ICacheClient：读 ----
    public IEnumerable<T?> GetList<T>(params string[] keys) => ReadMany<T>(keys);
    public Task<IEnumerable<T?>> GetListAsync<T>(params string[] keys) => Task.FromResult(ReadMany<T>(keys));

    // ---- ICacheClient：写 ----
    public void Set<T>(string key, T value, DateTimeOffset? absoluteExpiration, Action<CacheOptions>? action = null) => Write(key, value);
    public void Set<T>(string key, T value, TimeSpan? absoluteExpirationRelativeToNow, Action<CacheOptions>? action = null) => Write(key, value);
    public void Set<T>(string key, T value, CacheEntryOptions? options = null, Action<CacheOptions>? action = null) => Write(key, value);
    public Task SetAsync<T>(string key, T value, DateTimeOffset? absoluteExpiration, Action<CacheOptions>? action = null) { Write(key, value); return Task.CompletedTask; }
    public Task SetAsync<T>(string key, T value, TimeSpan? absoluteExpirationRelativeToNow, Action<CacheOptions>? action = null) { Write(key, value); return Task.CompletedTask; }
    public Task SetAsync<T>(string key, T value, CacheEntryOptions? options = null, Action<CacheOptions>? action = null) { Write(key, value); return Task.CompletedTask; }
    public void SetList<T>(Dictionary<string, T?> keyValues, DateTimeOffset? absoluteExpiration, Action<CacheOptions>? action = null) => WriteMany(keyValues);
    public void SetList<T>(Dictionary<string, T?> keyValues, TimeSpan? absoluteExpirationRelativeToNow, Action<CacheOptions>? action = null) => WriteMany(keyValues);
    public void SetList<T>(Dictionary<string, T?> keyValues, CacheEntryOptions? options = null, Action<CacheOptions>? action = null) => WriteMany(keyValues);
    public Task SetListAsync<T>(Dictionary<string, T?> keyValues, DateTimeOffset? absoluteExpiration, Action<CacheOptions>? action = null) { WriteMany(keyValues); return Task.CompletedTask; }
    public Task SetListAsync<T>(Dictionary<string, T?> keyValues, TimeSpan? absoluteExpirationRelativeToNow, Action<CacheOptions>? action = null) { WriteMany(keyValues); return Task.CompletedTask; }
    public Task SetListAsync<T>(Dictionary<string, T?> keyValues, CacheEntryOptions? options = null, Action<CacheOptions>? action = null) { WriteMany(keyValues); return Task.CompletedTask; }

    // ---- ICacheClient：删 / 续期 ----
    public void Remove<T>(string key, Action<CacheOptions>? action = null) => Delete<T>([key]);
    public void Remove<T>(IEnumerable<string> keys, Action<CacheOptions>? action = null) => Delete<T>(keys);
    public Task RemoveAsync<T>(string key, Action<CacheOptions>? action = null) { Delete<T>([key]); return Task.CompletedTask; }
    public Task RemoveAsync<T>(IEnumerable<string> keys, Action<CacheOptions>? action = null) { Delete<T>(keys); return Task.CompletedTask; }
    public void Refresh<T>(IEnumerable<string> keys, Action<CacheOptions>? action = null) => throw Unsupported();
    public Task RefreshAsync<T>(IEnumerable<string> keys, Action<CacheOptions>? action = null) => throw Unsupported();

    // ---- IMultilevelCacheClient：读 ----
    public T? Get<T>(string key, Action<MultilevelCacheOptions>? action = null) => Read<T>(key);
    public T? Get<T>(string key, Action<T?> valueChanged, Action<MultilevelCacheOptions>? action = null) => Read<T>(key);
    public Task<T?> GetAsync<T>(string key, Action<MultilevelCacheOptions>? action = null) => Task.FromResult(Read<T>(key));
    public Task<T?> GetAsync<T>(string key, Action<T?> valueChanged, Action<MultilevelCacheOptions>? action = null) => Task.FromResult(Read<T>(key));
    public IEnumerable<T?> GetList<T>(IEnumerable<string> keys, Action<MultilevelCacheOptions>? action = null) => ReadMany<T>(keys);
    public Task<IEnumerable<T?>> GetListAsync<T>(IEnumerable<string> keys, Action<MultilevelCacheOptions>? action = null) => Task.FromResult(ReadMany<T>(keys));

    // ---- IMultilevelCacheClient：GetOrSet（用不到）----
    public T? GetOrSet<T>(string key, Func<CacheEntry<T>> distributedCacheEntryFunc, Action<CacheEntryOptions>? memoryCacheEntryOptionsAction = null, Action<CacheOptions>? action = null) => throw Unsupported();
    public T? GetOrSet<T>(string key, CombinedCacheEntry<T> combinedCacheEntry, Action<CacheOptions>? action = null) => throw Unsupported();
    public Task<T?> GetOrSetAsync<T>(string key, Func<CacheEntry<T>> distributedCacheEntryFunc, Action<CacheEntryOptions>? memoryCacheEntryOptionsAction = null, Action<CacheOptions>? action = null) => throw Unsupported();
    public Task<T?> GetOrSetAsync<T>(string key, Func<Task<CacheEntry<T>>> distributedCacheEntryFunc, Action<CacheEntryOptions>? memoryCacheEntryOptionsAction = null, Action<CacheOptions>? action = null) => throw Unsupported();
    public Task<T?> GetOrSetAsync<T>(string key, CombinedCacheEntry<T> combinedCacheEntry, Action<CacheOptions>? action = null) => throw Unsupported();

    // ---- IMultilevelCacheClient：续期 / 删 ----
    public void Refresh<T>(params string[] keys) => throw Unsupported();
    public Task RefreshAsync<T>(params string[] keys) => throw Unsupported();
    public void Remove<T>(params string[] keys) => Delete<T>(keys);
    public Task RemoveAsync<T>(params string[] keys) { Delete<T>(keys); return Task.CompletedTask; }

    // ---- IMultilevelCacheClient：写（两级 TTL 重载，测试里 TTL 无意义）----
    public void Set<T>(string key, T value, CacheEntryOptions? distributedOptions, CacheEntryOptions? memoryOptions, Action<CacheOptions>? action = null) => Write(key, value);
    public void Set<T>(string key, T value, CombinedCacheEntryOptions? options, Action<CacheOptions>? action = null) => Write(key, value);
    public Task SetAsync<T>(string key, T value, CacheEntryOptions? distributedOptions, CacheEntryOptions? memoryOptions, Action<CacheOptions>? action = null) { Write(key, value); return Task.CompletedTask; }
    public Task SetAsync<T>(string key, T value, CombinedCacheEntryOptions? options, Action<CacheOptions>? action = null) { Write(key, value); return Task.CompletedTask; }
    public void SetList<T>(Dictionary<string, T?> keyValues, CacheEntryOptions? distributedOptions, CacheEntryOptions? memoryOptions, Action<CacheOptions>? action = null) => WriteMany(keyValues);
    public void SetList<T>(Dictionary<string, T?> keyValues, CombinedCacheEntryOptions? options, Action<CacheOptions>? action = null) => WriteMany(keyValues);
    public Task SetListAsync<T>(Dictionary<string, T?> keyValues, CacheEntryOptions? distributedOptions, CacheEntryOptions? memoryOptions, Action<CacheOptions>? action = null) { WriteMany(keyValues); return Task.CompletedTask; }
    public Task SetListAsync<T>(Dictionary<string, T?> keyValues, CombinedCacheEntryOptions? options, Action<CacheOptions>? action = null) { WriteMany(keyValues); return Task.CompletedTask; }
}
