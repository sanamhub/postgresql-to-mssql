# postgresql-to-mssql

A .NET console tool that copies tables and views, with their data, from PostgreSQL into SQL Server.

It copies columns, nullability and rows. It does not copy keys, indexes, constraints, defaults,
sequences, functions or materialized views, and it never changes the PostgreSQL database.

## Run it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), a PostgreSQL
database to read and an existing SQL Server database to write into.

```bash
git clone https://github.com/sanamhub/postgresql-to-mssql.git
cd postgresql-to-mssql
```

Give it the two connection strings. Environment variables keep passwords out of files and out of
your shell's argument list:

```bash
export PG2MSSQL_POSTGRES='Host=<host>;Database=<database>;Username=<user>;Password=<password>'
export PG2MSSQL_SQLSERVER='Server=<server>;Database=<database>;User Id=<user>;Password=<password>;Encrypt=True'

dotnet run -c Release --project src/PostgresqlToMssql
```

Or copy `connectionString.example.json` to `connectionString.json`, which git ignores, and fill it
in. The tool reads it from the current directory. An environment variable wins over the file.

For a SQL Server with a self-signed certificate, add `TrustServerCertificate=True`.

## Options

Pass them after `--`, for example `dotnet run -c Release --project src/PostgresqlToMssql -- --tables-only`.
`--help` lists them all.

| Option | Default | What it does |
| --- | --- | --- |
| `--config <path>` | `connectionString.json` | Connection string file. |
| `--schema-suffix <suffix>` | `_new` | Schema `sales` is copied to `sales_new`. `""` keeps the name. |
| `--schema-map <source=destination>` | | Destination for one schema, such as `public=dbo`. Repeatable. |
| `--include <pattern>` | everything | Copy matching tables only. Repeatable. |
| `--exclude <pattern>` | nothing | Skip matching tables. Wins over `--include`. Repeatable. |
| `--tables-only` | off | Skip views and foreign tables. |
| `--numeric <precision,scale>` | | See [numeric](#numeric). |
| `--command-timeout <seconds>` | 300 | Limit for each read and write. 0 means none. |

A pattern is a table name (`audit_*`) or `schema.table` (`sales.*`). `*` and `?` are wildcards and
matching is case-sensitive.

## Types

| PostgreSQL | SQL Server |
| --- | --- |
| `smallint`, `integer`, `bigint` | same |
| `oid` | `bigint` |
| `boolean`, `bit(1)` | `bit` |
| `real`, `double precision` | `real`, `float` |
| `money` | `money` |
| `numeric(p,s)` | `decimal(p,s)` |
| `character varying(n)`, `character(n)` | `nvarchar(n)`, `nchar(n)`; `nvarchar(max)` above 4000 |
| `text` | `nvarchar(max)` |
| `date` | `date` |
| `time`, `timestamp` | `time`, `datetime2`, same precision |
| `timestamp with time zone` | `datetimeoffset`, in UTC |
| `uuid` | `uniqueidentifier` |
| `bytea` | `varbinary(max)` |
| everything else | `nvarchar(max)`, the text PostgreSQL prints |

"Everything else" includes `interval` (SQL Server `time` stops at 24 hours), `time with time zone`,
arrays, `json`, `jsonb`, `xml`, longer bit strings, enums, composite types, network addresses and
PostGIS `geometry`. Geometry arrives as hex EWKB. For readable WKT, create a view that selects
`ST_AsText(column)` and copy that.

A domain is treated as its base type.

### numeric

`decimal(p,s)` holds at most 38 digits. A column declared without precision, or with more than 38
digits, becomes `nvarchar(max)` so that no digit is lost.

`--numeric 38,10` makes those columns `decimal(38,10)`. A value that does not fit fails its table.
Nothing is rounded.

## When something fails

Each table is created and filled in one transaction. A table that fails leaves nothing behind, the
others carry on, and the failures are listed at the end.

| Exit code | Meaning |
| --- | --- |
| 0 | Every selected table was copied. |
| 1 | At least one table failed. |
| 2 | The run did not finish: bad options, no connection or cancelled. |

An existing destination table is never appended to or replaced: it counts as a failure. Drop it, or
use another suffix, to run again.

Other things that fail a table:

- `infinity` in a date or timestamp, and `NaN` or `Infinity` in a floating point column.
- Two tables whose names differ only in case, under a case-insensitive SQL Server collation.
- Text outside the Basic Multilingual Plane (emoji, for example) that fills a `varchar(n)` column
  to its limit: SQL Server counts such a character as two.
- A large table that does not finish within `--command-timeout`. Raise it or use 0.

A large table is one transaction, so give the destination enough log space. The source is read
table by table, not as one snapshot: stop writes to it if tables must agree with each other.

## Development

```bash
dotnet test
```

The integration tests start PostgreSQL and SQL Server in Docker. Without Docker they are skipped on
your machine and fail in CI.

## Licence

[MIT](LICENSE). See [CONTRIBUTING.md](CONTRIBUTING.md) and [CHANGELOG.md](CHANGELOG.md).
