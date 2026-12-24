# Changelog

This project follows [semantic versioning](https://semver.org).

## [2.0.0] - unreleased

### Breaking

- Needs the .NET 10 SDK. The project moved to `src/PostgresqlToMssql` and the program is `pg2mssql`.
- `connectionString.json` is no longer in the repository or copied to the build output. It is read
  from the current directory.
- `numeric(p,s)` becomes `decimal(p,s)`. It used to become `decimal`, which is `decimal(18,0)` and
  dropped fractions. Check data copied by earlier versions.
- `numeric` without precision becomes `nvarchar(max)`, unless `--numeric` says otherwise.
- `character varying(n)` becomes `nvarchar(n)` and `character(n)` becomes `nchar(n)`, instead of
  `nvarchar(max)` and `char(1)`.
- `interval` and `time with time zone` become text. `bit(n)` above 1 and `bit varying` become text.
- `NOT NULL` is carried over.
- `infinity` dates and timestamps fail the table instead of becoming the lowest or highest date.
- Schemas with no selected table are no longer created.
- The exit code is 1 or 2 on failure, and the program no longer waits for a key press.

### Added

- Options for schema names, table filters, tables only, numeric fallback and timeouts (#12, #16, #20).
- Environment variables for the connection strings.

### Changed

- Rows are streamed instead of loaded into memory, and all database calls are asynchronous (#24).
- Every table is copied in its own transaction on its own connection (#20).

### Fixed

- Precision and scale of `numeric` (#27).
- `geometry` and other types Npgsql cannot read no longer fail the table (#23).
- Names are quoted, so mixed case and punctuation work.
- Existing destination schemas are reused instead of stopping the run.
