---
title: "Type conversion"
description: "How the strings of the configuration become the types of your properties."
---

<div id="objects-type-conversion"></div>

Type converters are responsible for converting objects from one type to another. When using the XML based file to configure the IoC container, string based property values are converted to the target property type. Spring will rely on the standard .NET support for type conversion unless an alternative `TypeConverter` is registered for a given type. How to register custom TypeConverters will be described shortly. As a reminder, the standard .NET type converter support works by associating a `TypeConverter` attribute with the class definition by passing the type of the converter as an attribute argument. [^1] For example, an abbreviated class definition for the BCL type `Font` is shown below.

```csharp
[Serializable, TypeConverter(typeof(FontConverter)), ...]
public sealed class Font : MarshalByRefObject, ICloneable, ISerializable, IDisposable
{
  // Methods

  ... etc ..
}
```

## Type Conversion for Enumerations {#objects-type-conversion-enums}

The default type converter for enumerations is the `System.ComponentModel.EnumConverter` class. To specify the value for an enumerated property, simply use the name of the property. For example the `TestObject` class has a property of the enumerated type `FileMode`. One of the values for this enumeration is named `Create`. The following XML fragment shows how to configure this property

```xml
<object id="rod" type="Spring.Objects.TestObject, Spring.Core.Tests">
  <property name="name" value="Rod"/>
  <property name="FileMode" value="Create"/>
</object>
```

## Built-in TypeConverters {#objects-type-conversion-builtin}

Spring.NET pre-registers a number of custom `TypeConverter` instances (for example, to convert a type expressed as a string into a real `System.Type` object). Each of those is listed below and they are all located in the `Spring.Objects.TypeConverters` namespace of the `Spring.Core` library.

**Built-in `TypeConverters`**

| Type | Explanation |
| --- | --- |
| `RuntimeTypeConverter` | Parses strings representing `System.Types` to actual `System.Types` and the other way around. |
| `FileInfoConverter` | Capable of resolving strings to a `System.IO.FileInfo` object. |
| `StringArrayConverter` | Capable of resolving a comma-delimited list of strings to a string-array and vice versa. |
| `UriConverter` | Capable of resolving a string representation of a Uri to an actual `Uri`-object. |
| `CredentialConverter` | Capable of resolving a string representation of a credential for Web client authentication into an instance of `System.Net.ICredentials` |
| `StreamConverter` | Capable of resolving Spring IResource Uri (string) to its corresponding `InputStream`-object. |
| `ResourceConverter` | Capable of resolving Spring IResource Uri (string) to an `IResource` object. |
| `ResourceManagerConverter` | Capable of resolving a two part string (resource name, assembly name) to a `System.Resources.ResourceManager` object. |
| `RgbColorConverter` | Capable of resolving a comma separated list of Red, Green, Blue integer values to a `System.Drawing.Color` structure. |
| `ExpressionConverter` | Capable of resolving a string into an instance of an object that implements the `IExpression` interface. |
| `NameValueConverter` | Capable of resolving an XML formatted string to a `Specialized.NameValueCollection` |
| `RegexConverter` | Capable of resolving a string into an instance of `Regex` |
| `RegistryKeyConverter` | Capable of resolving a string into a `Microsoft.Win32.RegistryKey` object. |

Spring.NET uses the standard .NET mechanisms for the resolution of `System.Types`, including, but not limited to checking any configuration files associated with your application, checking the Global Assembly Cache (GAC), and assembly probing.

## Custom Type Conversion {#objects-type-conversion-custom-overview}

There are a few ways to register custom type converters. The fundamental storage area in Spring for custom type converters is the `TypeConverterRegistry` class. The *most convenient way* if using an XML based implementation of `IObjectFactory` or `IApplicationContext` is to use the custom configuration section handler `TypeConverterSectionHandler` This is demonstrated in section [Configuration of IApplicationContext](application-context-configuration.md)

An alternate approach, present for legacy reasons in the port of Spring.NET from the Java code base, is to use the object factory post-processor `Spring.Objects.Factory.Config.CustomConverterConfigurer`. This is described in the next section.

If you are constructing your IoC container Programatically then you should use the `RegisterCustomConverter(Type requiredType, TypeConverter converter)` method of the `ConfigurableObjectFactory` interface.

### Using CustomConverterConfigurer {#objects-type-conversion-customconverter}

This section shows in detail how to define a custom type converter that does not use the .NET `TypeConverter` attribute. The type converter class is standalone and inherits from the `TypeConverter` class. It uses the legacy factory post-processor approach.

Consider a user class *ExoticType*, and another class *DependsOnExoticType* which needs ExoticType set as a property:

```csharp
public class ExoticType
{
    private string name;

    public ExoticType(string name)
    {
        this.name = name;
    }

    public string Name
    {
        get { return this.name; }
    }
}
```

and

```csharp
public class DependsOnExoticType
{
    public DependsOnExoticType() {}

    private ExoticType exoticType;

    public ExoticType ExoticType
    {
        get { return this.exoticType; }
        set { this.exoticType = value; }
    }

    public override string ToString()
    {
        return exoticType.Name;
    }
}
```

When things are properly set up, we want to be able to assign the type property as a string, which a TypeConverter will convert into a real ExoticType object behind the scenes:

```xml
<object name="sample" type="SimpleApp.DependsOnExoticType, SimpleApp">
  <property name="exoticType" value="aNameForExoticType"/>
</object>
```

The TypeConverter looks like this:

```csharp
public class ExoticTypeConverter : TypeConverter
{
    public ExoticTypeConverter()
    {
    }

    public override bool CanConvertFrom (
        ITypeDescriptorContext context,
        Type sourceType)
    {
        if (sourceType == typeof (string))
        {
            return true;
        }
        return base.CanConvertFrom (context, sourceType);
    }

    public override object ConvertFrom (
        ITypeDescriptorContext context,
        CultureInfo culture, object value)
    {
        string s = value as string;
        if (s != null)
        {
            return new ExoticType(s.ToUpper());
        }
        return base.ConvertFrom (context, culture, value);
    }
}
```

Finally, we use the `CustomConverterConfigurer` to register the new `TypeConverter` with the `IApplicationContext`, which will then be able to use it as needed:

```xml
<object id="customConverterConfigurer"
    type="Spring.Objects.Factory.Config.CustomConverterConfigurer, Spring.Core">
  <property name="CustomConverters">
    <dictionary>
      <entry key="SimpleApp.ExoticType">
        <object type="SimpleApp.ExoticTypeConverter"/>
      </entry>
    </dictionary>
  </property>
</object>
```

[^1]: More information about creating custom `TypeConverter` implementations can be found online at Microsoft's MSDN website, by searching for *Implementing a Type Converter*.
