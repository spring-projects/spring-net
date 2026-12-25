---
title: "Custom IDataReader implementations"
description: "Replace the IDataReader, for instance to handle null values."
---

<div id="ado-dbnull"></div>

The passed in implementation of `IDataReader` can be customized. This lets you add a strategy for handling null values to the standard methods in the `IDataReader` interface or to provide sub-interface of IDataReader that contains extended functionality, for example support for default values. In callback code, i.e. IRowMapper and associated delegate, you would downcast to the sub-interface to perform processing.

Spring provides a class to map `DBNull` values to default values. When reading from a IDataReader there is often the need to map `DBNull` values to some default values, i.e. null or say a magic number such as -1. This is usually done via a ternary operator which decreases readability and also increases the likelihood of mistakes. Spring provides an `IDataReaderWrapper` interface (which inherits from the standard `IDataReader`) so that you can provide your own implementation of a IDataReader that will perform DBNull mapping for you in a consistent and non invasive manner to your result set reading code. A default implementation, `NullMappingDataReader` is provided which you can subclass to customize or simply implement the `IDataReaderWrapper` interface directly. This interface is shown below

```csharp
public interface IDataReaderWrapper : IDataReader
{
    IDataReader WrappedReader
    {
        get;
        set;
    }

}
```

All of AdoTemplates callback interfaces/delegates that have an `IDataReader` as an argument are wrapped with a `IDataReaderWrapper` if the AdoTemplate has been configured with one via its `DataReaderWrapperType` property. Your implementation should support a zero-arg constructor.

Frequently you will use a common mapper for DBNull across your application so only one instance of `AdoTemplate` and `IDataReaderWrapper` in required. If you need to use multiple null mapping strategies you will need to create multiple instances of `AdoTemplate` and configure them appropriately in the DAO objects.
