---
title: "Data access using ADO.NET"
description: "Data access with AdoTemplate: queries, parameters, object mapping, DataSets and stored procedures."
---

<div id="ado"></div>

## In this chapter

- [Introduction](introduction.md): What the ADO.NET support of Spring.NET offers.
- [Motivations](motivations.md): The repetitive code of plain ADO.NET, and how the framework removes it.
- [Provider Abstraction](provider-abstraction.md): Connect to a database through IDbProvider.
- [Namespaces](namespaces.md): The namespaces of the ADO.NET framework and what each contains.
- [Approaches to Data Access](approaches.md): The two styles of data access: AdoTemplate and database operations as objects.
- [Introduction to AdoTemplate](ado-template.md): Run code against connections and commands that AdoTemplate opens and closes.
- [Transaction Management](transaction-management.md): Use AdoTemplate with the transaction managers of Spring.NET.
- [Exception Translation](exception-translation.md): How provider errors become data access exceptions.
- [Parameter Management](parameter-management.md): Create command parameters with IDbParametersBuilder and IDbParameters.
- [Custom IDataReader implementations](custom-data-readers.md): Replace the IDataReader, for instance to handle null values.
- [Basic data access operations](basic-operations.md): Run commands that return no rows or a single value.
- [Queries and Lightweight Object Mapping](queries-and-object-mapping.md): Turn the rows of a result into objects with callbacks and mappers.
- [DataTable and DataSet](datatable-and-dataset.md): Fill and update DataTables and DataSets.
- [TableAdapters and participation in transactional context](table-adapters.md): Make the table adapters of typed DataSets join the current transaction.
- [Database operations as Objects](database-operations-as-objects.md): Model queries and stored procedures as reusable objects.
