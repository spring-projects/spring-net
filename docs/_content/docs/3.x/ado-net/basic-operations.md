---
title: "Basic data access operations"
description: "Run commands that return no rows or a single value."
---

<div id="ado-basic-operations"></div>

The 'ExecuteNonQuery' and 'ExecuteScalar' methods of `AdoTemplate` have the same functionality as the same named methods on the DbCommand object

## ExecuteNonQuery {#ado-executenonquery}

ExecuteNonQuery is used to perform create, update, and delete operations. It has four overloads listed below reflecting different ways to set the parameters.

An example of using this method is shown below

```csharp
public void CreateCredit(float creditAmount)
{
    AdoTemplate.ExecuteNonQuery(CommandType.Text,
            String.Format("insert into Credits(creditAmount) VALUES ({0})",
            creditAmount));
}
```

## ExecuteScalar {#ado-executescalar}

An example of using this method is shown below

```csharp
int iCount = (int)adoTemplate.ExecuteScalar(CommandType.Text, "SELECT COUNT(*) FROM TestObjects");
```
