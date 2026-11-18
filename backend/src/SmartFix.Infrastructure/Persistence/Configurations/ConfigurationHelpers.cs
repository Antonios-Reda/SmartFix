using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace SmartFix.Infrastructure.Persistence.Configurations;

internal static class ConfigurationHelpers
{
    /// <summary>Stores an enum as a string column constrained by a CHECK constraint listing the allowed values.</summary>
    public static PropertyBuilder<TEnum> EnumAsString<TEntity, TEnum>(this EntityTypeBuilder<TEntity> builder, System.Linq.Expressions.Expression<Func<TEntity, TEnum>> property, string table, string column, int maxLength = 40)
        where TEntity : class where TEnum : struct, Enum
    {
        var values = string.Join(", ", Enum.GetNames<TEnum>().Select(n => $"'{n}'"));
        builder.ToTable(t => t.HasCheckConstraint($"CK_{table}_{column}", $"[{column}] IN ({values})"));
        return builder.Property(property).HasConversion<string>().HasMaxLength(maxLength);
    }

    public static PropertyBuilder<TEnum?> NullableEnumAsString<TEntity, TEnum>(this EntityTypeBuilder<TEntity> builder, System.Linq.Expressions.Expression<Func<TEntity, TEnum?>> property, string table, string column, int maxLength = 40)
        where TEntity : class where TEnum : struct, Enum
    {
        var values = string.Join(", ", Enum.GetNames<TEnum>().Select(n => $"'{n}'"));
        builder.ToTable(t => t.HasCheckConstraint($"CK_{table}_{column}", $"[{column}] IS NULL OR [{column}] IN ({values})"));
        return builder.Property(property).HasConversion<string>().HasMaxLength(maxLength);
    }
}
