---
title: Database providers
description: All names that db:provider and DbProviderFactory accept, on modern .NET and on .NET Framework.
---

These are the names for `<db:provider provider="…">` and `DbProviderFactory.GetDbProvider("…")`. The case matters. [Connect to a database](../data/providers.md) shows how to use one.

## Names for the driver you install

They load the driver in any version, from the folder of the program.

| Name | Assembly | Parameter | Modern .NET | .NET Framework |
|---|---|---|---|---|
| `Firebird` | `FirebirdSql.Data.FirebirdClient` | `@` | Yes | Yes |
| `MicrosoftSqlServer`, `Microsoft.Data.SqlClient` | `Microsoft.Data.SqlClient` | `@` | Yes | Yes |
| `MySql.Data` | `MySql.Data` | `@` | Yes | Yes |
| `Npgsql` | `Npgsql` | `:` | Yes | Yes |
| `Oracle` | `Oracle.ManagedDataAccess` | `:` | Yes | Yes |
| `SQLite` | `System.Data.SQLite` | `:` | Yes | Yes |
| `SqlServer`, `System.Data.SqlClient` | `System.Data.SqlClient` | `@` | Yes | Only the second name |

On modern .NET, these names mean the same as the ones above: `MySql`, `MySql.Data.MySqlClient`, `System.Data.OracleClient`, `System.Data.SQLite`, `FirebirdSql.Data.FirebirdClient`.

## Names for one version, on .NET Framework

They load exactly one version of an assembly, so they need this version or a [binding redirect](../upgrade/binding-redirects.md). Those of .NET Framework itself always load.

| Database | Names | Parameter |
|---|---|---|
| SQL Server, part of .NET Framework | `SqlServer-1.1`, `SqlServer-2.0` (= `System.Data.SqlClient`), `SqlServer-4.0` | `@` |
| SQL Server Compact | `SqlServerCe-3.1`, `SqlServerCe-3.5.1` (= `System.Data.SqlServerCe`) | `@` |
| Oracle | `OracleODP-2.0` (= `Oracle.DataAccess.Client`), `OracleODP-11-2.0`, `OracleODP-11-4.0`, `OracleODP-12-2.0`, `OracleODP-12-4.0`, `OracleODP-Managed-12-4.0`, `OracleClient-2.0` (= `System.Data.OracleClient`) | `:` |
| MySQL | `MySql-6.1.3`, `MySql-6.2.2` (= `MySql.Data.MySqlClient`) | `@` |
| MySQL, older | `MySql`, `MySql-1.0.9`, `MySql-5.0`, `MySql-5.0.8.1`, `MySql-5.1`, `MySql-5.1.4`, `MySql-5.2.3` | `?` |
| PostgreSQL | `Npgsql-1.0`, `Npgsql-2.0-beta1`, `Npgsql-2.0` | `:` |
| SQLite | `SQLite-1.0.43`, `SQLite-1.0.44`, `SQLite-1.0.47`, `SQLite-1.0.56`, `SQLite-1.0.65`, `SQLite-1.0.66`, `SQLite-1.0.72`, `SQLite-1.0.80` (= `System.Data.SQLite`) | `:` |
| Firebird | `Firebird-2.1` (= `FirebirdSql.Data.FirebirdClient`) | `@` |
| DB2 | `DB2-9.0.0-1.1`, `DB2-9.0.0-2.0` (= `IBM.Data.DB2`), `DB2-9.1.0-1.1`, `DB2-9.1.0.2` (= `IBM.Data.DB2.9.1.0`), `iDB2-10.0.0.0` | `@` |
| Informix | `IfxDRDA-9.0.0.2` | `@` |
| Informix, older | `IfxOdbc`, `IfxSQLI-3.0.0.2` | `?` |
| Sybase ASE | `SybaseAse-12`, `SybaseAse-15`, `SybaseAse-AdoNet2` | `@` |
| Caché | `Cache-2.0.0.1` (= `InterSystems.Data.CacheClient`) | `?` |
| ODBC, part of .NET Framework | `Odbc-1.1`, `Odbc-2.0` (= `System.Data.Odbc`), `Odbc-4.0` | `?` |
| OLE DB, part of .NET Framework | `OleDb-1.1`, `OleDb-2.0` (= `System.Data.OleDb`), `OleDb-4.0` | `?` |

With ODBC, OLE DB, Caché and the older names of Informix, a parameter is a `?` without a name, and the order counts. With the older names of MySQL, it is `?name`.
