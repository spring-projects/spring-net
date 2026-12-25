---
title: "DataTable and DataSet"
description: "Fill and update DataTables and DataSets."
---

<div id="ado-datatable-dataset"></div>

AdoTemplate contains several 'families' of methods to help remove boilerplate code and reduce common programming errors when using DataTables and DataSets. There are many methods in AdoTemplate so it is easy to feel a bit overwhelmed when taking a look at the SDK documentation. However, after a while you will hopefully find the class 'easy to navigate' with intellisense. Here is a quick categorization of the method names and their associated data access operation. Each method is overloaded to handle common cases of passing in parameter values.

The 'catch-all' Execute methods upon which other functionality is built up upon are shown below.

In `Spring.Data.Core.AdoTemplate`

- `object Execute(IDataAdapterCallback dataAdapterCallback)` - Execute ADO.NET operations on a IDbDataAdapter object using an interface based callback.

Where `IDataAdapterCallback` is defined as

```csharp
public interface IDataAdapterCallback
{
    object DoInDataAdapter(IDbDataAdapter dataAdapter);
}
```

The passed in `IDbDataAdapter` will have its `SelectCommand` property created and set with its `Connection` and `Transaction` values based on the calling transaction context. The return value is the result of processing or null.

There are type-safe versions of this method in `Spring.Data.Generic.AdoTemplate`

- `T Execute<T>(IDataAdapterCallback<T> dataAdapterCallback)` - Execute ADO.NET operations on a IDbDataAdapter object using an interface based callback.
- `T Execute<T>(DataAdapterDelegate<T> del)` - Execute ADO.NET operations on a IDbDataAdapter object using an delegate based callback.

Where IDataAdapterCallback\<T> and DataAdapterDelegate\<T> are defined as

```csharp
public interface IDataAdapterCallback<T>
{
    T DoInDataAdapter(IDbDataAdapter dataAdapter);
}

public delegate T DataAdapterDelegate<T>(IDbDataAdapter dataAdapter);
```

## DataTables {#ado-datatable}

DataTable operations are available on the class `Spring.Data.Core.AdoTemplate`. If you are using the generic version, `Spring.Data.Generic.AdoTemplate`, you can access these methods through the property `ClassicAdoTemplate`, which returns the non-generic version of AdoTemplate. DataTable operations available fall into the general family of methods with 3-5 overloads per method.

- `DataTableCreate` - Create and Fill DataTables
- `DataTableCreateWithParameters` - Create and Fill DataTables using a parameter collection.
- `DataTableFill` - Fill a pre-existing DataTable.
- `DataTableFillWithParameters` - Fill a pre-existing DataTable using a parameter collection.
- `DataTableUpdate` - Update the database using the provided DataTable, insert, update, delete SQL.
- `DataTableUpdateWithCommandBuilder` - Update the database using the provided DataTable, select SQL, and parameters.

## DataSets {#ado-dataset}

DataSet operations are available on the class `Spring.Data.Core.AdoTemplate`. If you are using the generic version, `Spring.Data.Generic.AdoTemplate`, you can access these methods through the property `ClassicAdoTemplate`, which returns the non-generic version of AdoTemplate. DataSet operations available fall into the following family of methods with 3-5 overloads per method.

- `DataSetCreate` - Create and Fill DataSets
- `DataSetCreateWithParameters` - Create and Fill DataTables using a parameter collection.
- `DataSetFill` - Fill a pre-existing DataSet
- `DataSetFillWithParameters` - Fill a pre-existing DataTable using parameter collection.
- `DataSetUpdate` - Update the database using the provided DataSet, insert, update, delete SQL.
- `DataSetUpdateWithCommandBuilder` - Update the database using the provided DataSet, select SQL, and parameters.

The following code snippets demonstrate the basic functionality of these methods using the Northwind database. See the SDK documentation for more details on other overloaded methods.

```csharp
public class DataSetDemo : AdoDaoSupport
{
  private string selectAll = @"select Address, City, CompanyName, ContactName, " +
                              "ContactTitle, Country, Fax, CustomerID, Phone, PostalCode, " +
                              "Region from Customers";


  public void DemoDataSetCreate()
  {
    DataSet customerDataSet = AdoTemplate.DataSetCreate(CommandType.Text, selectAll);

    // customerDataSet has a table named 'Table' with 91 rows

    customerDataSet = AdoTemplate.DataSetCreate(CommandType.Text, selectAll, new string[] { "Customers" });

    // customerDataSet has a table named 'Customers' with 91 rows

}


  public void DemoDataSetCreateWithParameters()
  {
    string selectLike = @"select Address, City, CompanyName, ContactName, " +
                         "ContactTitle, Country, Fax, CustomerID, Phone, PostalCode, " +
                         "Region from Customers where ContactName like @ContactName";

    DbParameters dbParameters = CreateDbParameters();
    dbParameters.Add("ContactName", DbType.String).Value = "M%';
    DataSet customerLikeMDataSet = AdoTemplate.DataSetCreateWithParams(CommandType.Text, selectLike, dbParameters);

   // customerLikeMDataSet has a table named 'Table' with 12 rows
  }

  public void DemoDataSetFill()
  {
    DataSet dataSet = new DataSet();
    dataSet.Locale = CultureInfo.InvariantCulture;
    AdoTemplate.DataSetFill(dataSet, CommandType.Text, selectAll);
  }
```

Updating a DataSet can be done using a CommandBuilder, automatically created from the specified select command and select parameters, or by explicitly specifying the insert, update, delete commands and parameters. Below is an example, refer to the SDK documentation for additional overloads

```csharp
public class DataSetDemo : AdoDaoSupport
{
  private string selectAll = @"select Address, City, CompanyName, ContactName, " +
                              "ContactTitle, Country, Fax, CustomerID, Phone, PostalCode, " +
                              "Region from Customers";

  public void DemoDataSetUpdateWithCommandBuilder()
  {
    DataSet dataSet = new DataSet();
    dataSet.Locale = CultureInfo.InvariantCulture;
    AdoTemplate.DataSetFill(dataSet, CommandType.Text, selectAll, new string[]{ "Customers" } );

    AddAndEditRow(dataSet);.

    AdoTemplate.DataSetUpdateWithCommandBuilder(dataSet, CommandType.Text, selectAll, null, "Customers");
  }

  public void DemoDataSetUpdateWithoutCommandBuilder()
  {
    DataSet dataSet = new DataSet();
    dataSet.Locale = CultureInfo.InvariantCulture;
    AdoTemplate.DataSetFill(dataSet, CommandType.Text, selectAll, new string[]{ "Customers" } );

    AddAndEditRow(dataSet);.

    string insertSql = @"INSERT Customers (CustomerID, CompanyName) VALUES (@CustomerId, @CompanyName)";
    IDbParameters insertParams = CreateDbParameters();
    insertParams.Add("CustomerId", DbType.String, 0, "CustomerId");   //.Value = "NewID";
    insertParams.Add("CompanyName", DbType.String, 0, "CompanyName"); //.Value = "New Company Name";

    string updateSql = @"update Customers SET Phone=@Phone where CustomerId = @CustomerId";
    IDbParameters updateParams = CreateDbParameters();
    updateParams.Add("Phone", DbType.String, 0, "Phone");//.Value = "030-0074322"; // simple change, last digit changed from 1 to 2.
    updateParams.Add("CustomerId", DbType.String, 0, "CustomerId");//.Value = "ALFKI";

    AdoTemplate.DataSetUpdate(dataSet, "Customers",
                                        CommandType.Text, insertSql, insertParams,
                                        CommandType.Text, updateSql, updateParams,
                                        CommandType.Text, null , null);
  }

  private static void AddAndEditRow(DataSet dataSet)
  {
    DataRow dataRow = dataSet.Tables["Customers"].NewRow();
    dataRow["CustomerId"] = "NewID";
    dataRow["CompanyName"] = "New Company Name";
    dataRow["ContactName"] = "New Name";
    dataRow["ContactTitle"] = "New Contact Title";
    dataRow["Address"] = "New Address";
    dataRow["City"] = "New City";
    dataRow["Region"] = "NR";
    dataRow["PostalCode"] = "New Code";
    dataRow["Country"] = "New Country";
    dataRow["Phone"] = "New Phone";
    dataRow["Fax"] = "New Fax";
    dataSet.Tables["Customers"].Rows.Add(dataRow);

    DataRow alfkiDataRow = dataSet.Tables["Customers"].Rows[0];
    alfkiDataRow["Phone"] = "030-0074322"; // simple change, last digit changed from 1 to 2.
  }
}
```

In the case of needing to set parameter SourceColumn or SourceVersion properties it may be more convenient to use IDbParameterBuilder.
