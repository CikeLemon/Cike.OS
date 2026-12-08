namespace Cike.OS.Caching;

public interface ICacheService<TModel> where TModel : EntityDto<long>, IMultiTenant
{
    Task SetAsync(TModel model, CancellationToken cancellationToken = default);

    Task SetListAsync(IEnumerable<TModel> models, CancellationToken cancellationToken = default);

    Task RemoveAsync(long id, CancellationToken cancellationToken = default);

    Task RemoveRangeAsync(IEnumerable<long> ids, CancellationToken cancellationToken = default);

    /// <summary>清空当前租户下这一类的全部缓存（条目 + id 清单 + 次级索引），供刷新时先清后灌。</summary>
    Task ClearAsync(CancellationToken cancellationToken = default);

    Task<IEnumerable<TModel>> GetListAsync(Expression<Func<TModel, bool>>? filter = null, CancellationToken cancellationToken = default);

    Task<IEnumerable<TModel>> GetListAsync(IEnumerable<long> ids, CancellationToken cancellationToken = default);

    Task<TModel?> GetAsync(long id, CancellationToken cancellationToken = default);
}
