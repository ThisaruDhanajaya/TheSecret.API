-- READ ONLY: optional manual metadata review by the database owner.
-- Not executed by this investigation. No business data or credentials are selected.
-- Run only against the intended database with permission to view its metadata.

IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    SELECT [MigrationId], [ProductVersion]
    FROM [dbo].[__EFMigrationsHistory]
    ORDER BY [MigrationId];
ELSE
    SELECT N'No dbo.__EFMigrationsHistory visible; verify schema and metadata permissions.' AS [Finding];

SELECT s.name AS [SchemaName], t.name AS [TableName], c.column_id,
       c.name AS [ColumnName], ty.name AS [TypeName], c.max_length,
       c.precision, c.scale, c.is_nullable, c.is_identity,
       dc.definition AS [DefaultDefinition]
FROM sys.tables t
JOIN sys.schemas s ON s.schema_id = t.schema_id
JOIN sys.columns c ON c.object_id = t.object_id
JOIN sys.types ty ON ty.user_type_id = c.user_type_id
LEFT JOIN sys.default_constraints dc ON dc.object_id = c.default_object_id
WHERE t.is_ms_shipped = 0
ORDER BY s.name, t.name, c.column_id;

SELECT s.name AS [SchemaName], t.name AS [TableName], i.name AS [IndexName],
       i.is_unique, i.is_primary_key, i.filter_definition,
       ic.key_ordinal, ic.is_included_column, c.name AS [ColumnName]
FROM sys.tables t
JOIN sys.schemas s ON s.schema_id = t.schema_id
JOIN sys.indexes i ON i.object_id = t.object_id
JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
WHERE t.is_ms_shipped = 0
ORDER BY s.name, t.name, i.name, ic.key_ordinal, ic.index_column_id;

SELECT s.name AS [SchemaName], t.name AS [TableName], fk.name AS [ForeignKeyName],
       pc.name AS [ColumnName], rs.name AS [ReferencedSchema], rt.name AS [ReferencedTable],
       rc.name AS [ReferencedColumn], fk.delete_referential_action_desc
FROM sys.foreign_keys fk
JOIN sys.tables t ON t.object_id = fk.parent_object_id
JOIN sys.schemas s ON s.schema_id = t.schema_id
JOIN sys.foreign_key_columns fc ON fc.constraint_object_id = fk.object_id
JOIN sys.columns pc ON pc.object_id = fc.parent_object_id AND pc.column_id = fc.parent_column_id
JOIN sys.tables rt ON rt.object_id = fc.referenced_object_id
JOIN sys.schemas rs ON rs.schema_id = rt.schema_id
JOIN sys.columns rc ON rc.object_id = fc.referenced_object_id AND rc.column_id = fc.referenced_column_id
ORDER BY s.name, t.name, fk.name, fc.constraint_column_id;
