# 1. Copy exactly or fail

Date: 2026-12-24

## Status

Accepted

## Context

PostgreSQL has types and ranges SQL Server does not: unbounded `numeric`, `interval`, arrays,
`infinity` dates. Version 1 mapped several of them to a narrower type. `numeric` became
`decimal(18,0)`, and `SqlBulkCopy` rounded the values without an error.

## Decision

- A type gets a SQL Server counterpart only if that counterpart holds all of its values, apart from
  special values such as `infinity` and `NaN`.
- Every other type is read as text into `nvarchar(max)`.
- A value that does not fit its destination fails the table. It is never rounded or clamped.
- A user may choose a narrower numeric type with `--numeric`. The same rule applies to it.

## Consequences

Unbounded `numeric` columns arrive as text by default and need converting before arithmetic.
A new mapping has to show it cannot lose data.
