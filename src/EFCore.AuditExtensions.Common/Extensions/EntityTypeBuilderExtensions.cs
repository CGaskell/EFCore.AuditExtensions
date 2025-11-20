using EFCore.AuditExtensions.Common.Annotations;
using EFCore.AuditExtensions.Common.Annotations.Table;
using EFCore.AuditExtensions.Common.Annotations.Trigger;
using EFCore.AuditExtensions.Common.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EFCore.AuditExtensions.Common.Extensions;

public static class EntityTypeBuilderExtensions
{
    /// <summary>
    ///     Instructs Entity Framework to create the infrastructure necessary for logging entity changes.
    /// </summary>
    public static EntityTypeBuilder<T> IsAudited<T>(
        this EntityTypeBuilder<T> entityTypeBuilder,
        Action<AuditOptions<T>>? configureOptions = null)
        where T : class
    {
        // During design-time: store audit logic in *runtime annotations*
        if (EF.IsDesignTime)
            entityTypeBuilder.AddDelayedAuditAnnotation(entityType =>
            {
                var auditOptions = AuditOptionsFactory.GetConfiguredAuditOptions(configureOptions);
                var auditTable = AuditTableFactory.CreateFromEntityType(entityType, auditOptions);
                var auditTrigger = AuditTriggerFactory.CreateFromAuditTableAndEntityType(auditTable, entityType, auditOptions);

                var auditName = $"{Constants.AnnotationPrefix}:{typeof(T).Name}";
                var audit = new Audit(auditName, auditTable, auditTrigger);

                // Store audit metadata as runtime annotation only
                entityTypeBuilder.AddAuditAnnotation(audit);
            });

        // Always apply trigger placeholder (this is safe for runtime & design-time)
        EntityTypeBuilder.HasTrigger(entityTypeBuilder.GetEntityType(), Constants.Ef7AuditTriggerPlaceholderName);

        return entityTypeBuilder;
    }

    /// <summary>
    ///     Stores a delayed audit action as a *runtime* annotation so it never enters migrations.
    /// </summary>
    private static EntityTypeBuilder<T> AddDelayedAuditAnnotation<T>(
        this EntityTypeBuilder<T> entityTypeBuilder,
        Action<IMutableEntityType> addAuditAction)
        where T : class
    {
        ((IAnnotatable)entityTypeBuilder.Metadata).SetRuntimeAnnotation(
            Constants.AddAuditAnnotationName,
            addAuditAction);

        return entityTypeBuilder;
    }


    private static IMutableEntityType GetEntityType<T>(
        this EntityTypeBuilder<T> entityTypeBuilder)
        where T : class
    {
        var entityType = entityTypeBuilder.Metadata.Model.FindEntityType(typeof(T).FullName!);
        if (entityType == null) throw new InvalidOperationException("Entity type is missing from model");

        return entityType;
    }

    /// <summary>
    ///     Stores the final Audit metadata as a *runtime* annotation.
    /// </summary>
    private static EntityTypeBuilder<T> AddAuditAnnotation<T>(
        this EntityTypeBuilder<T> entityTypeBuilder,
        Audit audit)
        where T : class
    {
        ((IAnnotatable)entityTypeBuilder.GetEntityType()).SetRuntimeAnnotation(
            audit.Name,
            audit.Serialize());

        return entityTypeBuilder;
    }
}