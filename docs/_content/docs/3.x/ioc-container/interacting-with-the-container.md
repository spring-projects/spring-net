---
title: "Interacting with the container"
description: "Get objects from an IObjectFactory, and tell a factory object from its product."
---

<div id="objects-factory-extension"></div>

The Spring container is essentially nothing more than an advanced factory capable of maintaining a registry of different objects and their dependencies. The `IObjectFactory` enables you to read object definitions and access them using the object factory. When using just the `IObjectFactory` you would create an instance of one and then read in some object definitions in the XML format as follows:

```csharp
[C#]
IResource input = new FileSystemResource ("objects.xml");
XmlObjectFactory factory = new XmlObjectFactory(input);
```

That is pretty much it. Using `GetObject(string)` (or the more concise indexer method `factory ["string"]`) you can retrieve instances of your objects...

```csharp
[C#]
object foo = factory.GetObject ("foo"); // gets the object defined as 'foo'
object bar = factory ["bar"];           // same thing, just using the indexer
```

You'll get a reference to the same object if you defined it as a singleton (the default) or you'll get a new instance each time if you set the `singleton` property of your object definition to *false*.

```xml
<object id="exampleObject" type="Examples.ExampleObject, ExamplesLibrary"/>
<object id="anotherObject" type="Examples.ExampleObject, ExamplesLibrary" singleton="false"/>
```

```csharp
[C#]
object one = factory ["exampleObject"];   // gets the object defined as 'exampleObject'
object two = factory ["exampleObject"];
Console.WriteLine (one == two)            // prints 'true'
object three = factory ["anotherObject"]; // gets the object defined as 'anotherObject'
object four = factory ["anotherObject"];
Console.WriteLine (three == four);        // prints 'false'
```

The client-side view of the `IObjectFactory` is surprisingly simple. The `IObjectFactory` interface has only seven methods (and the aforementioned indexer) for clients to call:

- `bool ContainsObject(string)`: returns true if the `IObjectFactory` contains an object definition that matches the given name.
- `object GetObject(string)`: returns an instance of the object registered under the given name. Depending on how the object was configured by the `IObjectFactory` configuration, either a singleton (and thus shared) instance or a newly created object will be returned. An `ObjectsException` will be thrown when either the object could not be found (in which case it'll be a `NoSuchObjectDefinitionException`), or an exception occurred while instantiated and preparing the object.
- `Object this [string]`: this is the indexer for the `IObjectFactory` interface. It functions in all other respects in exactly the same way as the `GetObject(string)` method. The rest of this documentation will always refer to the `GetObject(string)` method, but be aware that you can use the indexer anywhere that you can use the `GetObject(string)` method.
- `Object GetObject(string, Type)`: returns an object, registered under the given name. The object returned will be cast to the given `Type`. If the object could not be cast, corresponding exceptions will be thrown (`ObjectNotOfRequiredTypeException`). Furthermore, all rules of the `GetObject(string)` method apply (see above).
- `bool IsSingleton(string)`: determines whether or not the object definition registered under the given name is a singleton or a prototype. If the object definition corresponding to the given name could not be found, an exception will be thrown (`NoSuchObjectDefinitionException`)
- `string[] GetAliases(string)`: returns the aliases for the given object name, if any were defined in the `IObjectDefinition`.
- `void ConfigureObject(object target, string name):` Injects dependencies into the supplied target instance assigning the supplied name to the abstract object definition. This method is typically used when objects are instantiated outside the control of a developer, for example when ASP.NET instantiates web controls and when a WinForms application creates UserControls.

A sub-interface of `IObjectFactory`, `IConfigurableObjectFactory` adds some convenient methods such as

- `void RegisterSingleton(string name, object objectInstance)` : Register the given existing object as singleton in the object factory under the given object name.
- `void RegisterAlias(string name, string theAlias)`; Given an object name, create an alias.

Check the SDK docs for additional details on IConfigurableObjectFactory methods and properties and the full `IObjectFactory` class hierarchy.

## Obtaining an `IFactoryObject`, not its product

Sometimes there is a need to ask an `IObjectFactory` for an actual `IFactoryObject` instance itself, not the object it produces. This may be done by prepending the object id with `&` when calling the `GetObject` method of the `IObjectFactory` and `IApplicationContext` interfaces. So for a given `IFactoryObject` with an id `myObject`, invoking `GetObject("myObject")` on the `IObjectFactory` will return the product of the `IFactoryObject`, but invoking `GetObject("&myObject")` will return the `IFactoryObject` instance itself.
