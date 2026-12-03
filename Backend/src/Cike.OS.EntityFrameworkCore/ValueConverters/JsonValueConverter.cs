using Cike.OS.Domain.Shared.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Cike.OS.EntityFrameworkCore.ValueConverters;

public static class JsonValueConverter
{
    public static ValueConverter<T, string> Create<T>() where T : class
    {
        return new ValueConverter<T, string>(
            value => JsonHelper.Serialize(value),
            json => JsonHelper.Deserialize<T>(json)!);
    }

    public static ValueComparer<T> CreateComparer<T>() where T : class
    {
        return new ValueComparer<T>(
            (a, b) => JsonHelper.Serialize(a!) == JsonHelper.Serialize(b!),
            value => JsonHelper.Serialize(value!).GetHashCode(),
            value => JsonHelper.Deserialize<T>(JsonHelper.Serialize(value!))!);
    }
}
