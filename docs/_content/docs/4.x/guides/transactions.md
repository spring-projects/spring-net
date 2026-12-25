---
title: A transfer in a transaction
description: Two inserts that happen together or not at all, tested against SQL Server.
---

A transfer writes a credit into one table and a debit into another. When something fails in between, neither may stay. The example is a small service with `[Transaction]`, and tests that count the rows afterwards.

## Prepare the database

You need Docker. Start SQL Server:

```sh
docker run -d --name spring-examples -p 1433:1433 -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD=Spring-Examples-1 mcr.microsoft.com/mssql/server:2022-CU27-ubuntu-22.04
```

Wait half a minute. Then create the databases, the login `springqa` and the tables, from the root of the repository:

```sh
docker cp build-support/create-integration-test-databases-and-users.sql spring-examples:/tmp/databases.sql
docker cp examples/Spring/Spring.TxQuickStart/src/Spring/Spring.TxQuickStart/TxQuickStart/CreditsDebitsSchema.sql spring-examples:/tmp/tables.sql
docker exec spring-examples /opt/mssql-tools18/bin/sqlcmd -C -U sa -P Spring-Examples-1 -i /tmp/databases.sql -i /tmp/tables.sql
```

- `Login failed for user 'sa'` means that the server is still starting.
- In Git Bash, run `export MSYS_NO_PATHCONV=1` first, or it changes the paths.

:::danger[Not on a server that you use]
The first script deletes the databases `Spring`, `Credits`, `Debits` and `CreditsAndDebits`, and the login `springqa`.
:::

## Run it

```sh
cd examples/Spring/Spring.TxQuickStart
dotnet test
```

```text
Test run summary: Passed!
  total: 5
  failed: 0
  succeeded: 4
  skipped: 1
```

The skipped test is for the experiment below.

## The service

<!-- snippet: transactions-guide-transfer title="AccountManager.cs" {1,8} -->
```csharp title="AccountManager.cs" {1,8}
[Transaction(TransactionPropagation.Required)]
public void DoTransfer(float creditAmount, float debitAmount)
{
    accountCreditDao.CreateCredit(creditAmount);

    if (creditAmount > maxTransferAmount || debitAmount > maxTransferAmount)
    {
        throw new ArithmeticException("see a teller big spender...");
    }

    accountDebitDao.DebitAccount(debitAmount);
}
```
<!-- endsnippet -->

The limit is checked *after* the credit is written. The test `TransferAboveMaxAmount` transfers two million, catches the exception and finds no row in either table: the credit was rolled back.

In your code, `[Transaction]` is enough, because `Required` is the default. Use `decimal` for money, not `float`.

## The configuration

<!-- snippet: transactions-guide-root+transactions-guide-manager title="system-test-local-config.xml" -->
```xml title="system-test-local-config.xml"
<objects xmlns="http://www.springframework.net"
         xmlns:db="http://www.springframework.net/database"
         xmlns:tx="http://www.springframework.net/tx">

  <alias name="DebitDbProvider" alias="CreditDbProvider"/>

  <!-- For a single database that has both the credit and the debit table -->
  <object id="transactionManager"
          type="Spring.Data.Core.AdoPlatformTransactionManager, Spring.Data">
    <property name="DbProvider" ref="DebitDbProvider"/>
  </object>

  <!-- Transaction aspect -->

  <tx:attribute-driven/>

</objects>
```
<!-- endsnippet -->

`<tx:attribute-driven/>` makes the attribute work, with the object that is called `transactionManager`.

The alias is more important than it looks. One class writes the credit with `CreditDbProvider`, the other writes the debit with `DebitDbProvider`. Both must be the same object as the provider of the transaction manager. The file defines one provider, `DebitDbProvider`, and the alias gives it the second name. Two providers are not enough, even with equal connection strings: the credit stays in the table after the exception.

## Keep the credit

Exceptions can be excluded from the rollback. Replace the attribute:

```csharp title="AccountManager.cs"
[Transaction(NoRollbackFor = new[] { typeof(ArithmeticException) })]
```

Remove `[Ignore]` from the test `TransferAboveMaxAmountNoRollbackFor`, and run the tests. This one passes: the caller still gets the exception, and the credit stays. `TransferAboveMaxAmount` fails now, as it should.

## Two databases

`system-test-dtc-config.xml` puts the tables into two databases. That takes a [distributed transaction](../data/transaction-managers.md#distributed-transactions), which works on Windows only, and not with the container from this page.

## Next

- [Declarative transactions](../data/transactions.md) has the configuration in code, and the calls that the attribute doesn't cover. Async methods are among them.
- [ADO.NET data access](ado-net.md) uses the same server. `docker rm -f spring-examples` removes it.
- The [code is on GitHub](https://github.com/spring-projects/spring-net/tree/main/examples/Spring/Spring.TxQuickStart).
