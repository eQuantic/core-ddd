using eQuantic.Core.Domain.Entities;
using eQuantic.Core.Persistence.PostgreSql.Options;
using eQuantic.Core.Persistence.Relational.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace eQuantic.Core.Persistence.PostgreSql.Extensions;

public static class ModelBuilderExtensions
{
    /// <summary>
    /// Applies the conventions of a PostgreSQL schema: snake_case names, fully qualified primary keys, and
    /// <c>CreatedAt</c> stamped by the server with the current instant.
    /// </summary>
    /// <remarks>
    /// The default of <c>CreatedAt</c> follows the type of its column, so configure that type
    /// (<c>HasColumnType</c>, <c>[Column(TypeName = …)]</c>, <c>ConfigureConventions</c>) before this call.
    /// </remarks>
    /// <param name="modelBuilder">The model, with its entities already in it.</param>
    /// <param name="configureOptions">Changes the options of the conventions.</param>
    /// <returns>The model, for chaining.</returns>
    public static ModelBuilder ApplyPostgreSqlDataModelConventions(
        this ModelBuilder modelBuilder,
        Action<PostgreSqlDataModelConventionOptions>? configureOptions = null)
    {
        var options = new PostgreSqlDataModelConventionOptions();
        configureOptions?.Invoke(options);
        modelBuilder.ApplyRelationalDataModelConventions(opt =>
        {
            options.CopyTo(opt);
            
            // Set default options if not provided
            if(!options.NamingCase.HasValue)
                opt.UseSnakeCase();
            
            if (!options.FullyQualifiedPrimaryKeysEnabled.HasValue)
                opt.UseFullyQualifiedPrimaryKeys();
            
            if (!options.EntityAuditingEnabled.HasValue)
                opt.EnableEntityAuditing();
            
            options.CopyFrom(opt);
        });
        

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var clrType = entityType.ClrType;

            if(!options.EntityAuditingEnabled.HasValue || !options.EntityAuditingEnabled.Value) continue;
            
            if (!typeof(IEntityTimeMark).IsAssignableFrom(clrType)) continue;
            
            var createdAtProperty = entityType.FindProperty(nameof(IEntityTimeMark.CreatedAt));
            createdAtProperty?.SetDefaultValueSql(HasTimeZone(createdAtProperty) ? "NOW()" : "NOW() AT TIME ZONE 'UTC'");
        }

        return modelBuilder;
    }

    /// <summary>
    /// Whether the column is a <c>timestamp with time zone</c>, which holds an instant and takes <c>NOW()</c> as it is.
    /// PostgreSQL would read <c>NOW() AT TIME ZONE 'UTC'</c>, a timestamp without time zone, back in the time zone of the
    /// session. A column without time zone needs that expression, or it would hold the local time of the session.
    /// </summary>
    private static bool HasTimeZone(IReadOnlyProperty property)
    {
        if (property.GetColumnType()?.Trim() is { Length: > 0 } columnType)
        {
            // Either name may carry a precision: timestamptz(3), timestamp(3) with time zone.
            return columnType.StartsWith("timestamptz", StringComparison.OrdinalIgnoreCase)
                || columnType.EndsWith("with time zone", StringComparison.OrdinalIgnoreCase);
        }

        // Without a type of its own the column gets the one Npgsql maps DateTime to, which this switch of Npgsql decides.
        return !(AppContext.TryGetSwitch("Npgsql.EnableLegacyTimestampBehavior", out var legacy) && legacy);
    }
}